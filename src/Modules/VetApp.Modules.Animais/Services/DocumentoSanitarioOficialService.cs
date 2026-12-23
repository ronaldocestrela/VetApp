using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Modules.Animais.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Implementação do serviço de documentação sanitária oficial (Mormo, AIE, certificados e GTA) integrado ao MinIO e ao módulo <c>Vacinacao</c>.
/// </summary>
public sealed class DocumentoSanitarioOficialService : IDocumentoSanitarioOficialService
{
    private static readonly string[] TiposMimePermitidos =
    [
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/webp"
    ];

    private const long TamanhoMaximoDocumentoBytes = 10 * 1024 * 1024; // 10 MB

    static DocumentoSanitarioOficialService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private readonly AnimaisDbContext _dbContext;
    private readonly RastreabilidadeService _rastreabilidadeService;
    private readonly IFileStorageService _fileStorageService;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly IVacinacaoModuleApi _vacinacaoModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DocumentoSanitarioOficialService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Animais.</param>
    /// <param name="rastreabilidadeService">Serviço interno auxiliar de validação de acesso do módulo de Animais.</param>
    /// <param name="fileStorageService">Abstração de armazenamento de arquivos S3/MinIO.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo de Identidade.</param>
    /// <param name="vacinacaoModuleApi">Contrato público do módulo de Vacinação.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public DocumentoSanitarioOficialService(
        AnimaisDbContext dbContext,
        RastreabilidadeService rastreabilidadeService,
        IFileStorageService fileStorageService,
        IIdentidadeModuleApi identidadeModuleApi,
        IVacinacaoModuleApi vacinacaoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _rastreabilidadeService = rastreabilidadeService;
        _fileStorageService = fileStorageService;
        _identidadeModuleApi = identidadeModuleApi;
        _vacinacaoModuleApi = vacinacaoModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<DocumentoSanitarioOficialDto>> AnexarDocumentoAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarDocumentoSanitarioOficialRequest request,
        byte[] conteudoArquivo,
        string nomeArquivoOriginal,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarDocumentoOficial(request);
        if (validacao.IsFailure)
        {
            return Result.Failure<DocumentoSanitarioOficialDto>(validacao.Error);
        }

        if (conteudoArquivo is null || conteudoArquivo.Length == 0)
        {
            return Result.Failure<DocumentoSanitarioOficialDto>(Error.Validation(
                "Animais.DocumentoArquivoObrigatorio",
                "Envie um arquivo PDF ou imagem (PNG, JPEG ou WebP) do documento oficial."));
        }

        var animalResult = await _rastreabilidadeService.ObterAnimalComValidacaoAcessoAsync(
            animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<DocumentoSanitarioOficialDto>(animalResult.Error);
        }

        var docId = Guid.NewGuid();
        var extensao = ObterExtensao(contentType, nomeArquivoOriginal);
        var storageKey = $"documentos-oficiais/animais/{animalId:N}/{docId:N}{extensao}";

        var uploadResult = await _fileStorageService.UploadAsync(
            new FileUploadRequest(
                StorageKey: storageKey,
                Conteudo: conteudoArquivo,
                ContentType: contentType,
                TiposMimePermitidos: TiposMimePermitidos,
                TamanhoMaximoBytes: TamanhoMaximoDocumentoBytes),
            cancellationToken);

        if (uploadResult.IsFailure)
        {
            return Result.Failure<DocumentoSanitarioOficialDto>(uploadResult.Error);
        }

        var nomeSeguro = string.IsNullOrWhiteSpace(nomeArquivoOriginal)
            ? $"documento-{docId:N}{extensao}"
            : Path.GetFileName(nomeArquivoOriginal.Trim());
        if (nomeSeguro.Length > 255)
        {
            nomeSeguro = nomeSeguro[..255];
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var entidade = new DocumentoSanitarioOficial
        {
            Id = docId,
            AnimalId = animalId,
            Tipo = request.Tipo,
            NumeroDocumento = request.NumeroDocumento.Trim(),
            LaboratorioOrgaoEmissor = request.LaboratorioOrgaoEmissor.Trim(),
            DataEmissao = request.DataEmissao,
            DataValidade = request.DataValidade,
            Resultado = request.Resultado,
            ArquivoStorageKey = uploadResult.Value.StorageKey,
            NomeArquivoOriginal = nomeSeguro,
            ContentType = uploadResult.Value.ContentType,
            RegistradoPorUserId = usuarioId,
            DataCriacaoUtc = agoraUtc
        };

        _dbContext.DocumentosSanitariosOficiais.Add(entidade);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Compensação: evita arquivo órfão no MinIO caso a persistência no banco falhe.
            await _fileStorageService.DeleteAsync(uploadResult.Value.StorageKey, CancellationToken.None);
            throw;
        }

        var hoje = DateOnly.FromDateTime(agoraUtc);
        return Result.Success(MapearDto(entidade, hoje));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<DocumentoSanitarioOficialDto>>> ListarDocumentosAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await _rastreabilidadeService.ObterAnimalComValidacaoAcessoAsync(
            animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DocumentoSanitarioOficialDto>>(animalResult.Error);
        }

        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var documentos = await _dbContext.DocumentosSanitariosOficiais
            .AsNoTracking()
            .Where(d => d.AnimalId == animalId)
            .OrderByDescending(d => d.DataEmissao)
            .ThenByDescending(d => d.DataCriacaoUtc)
            .ToListAsync(cancellationToken);

        IReadOnlyList<DocumentoSanitarioOficialDto> dtos = documentos
            .Select(d => MapearDto(d, hoje))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<(DownloadedFileResult Arquivo, string NomeArquivoOriginal)>> BaixarDocumentoAsync(
        Guid animalId,
        Guid documentoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await _rastreabilidadeService.ObterAnimalComValidacaoAcessoAsync(
            animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<(DownloadedFileResult, string)>(animalResult.Error);
        }

        var doc = await _dbContext.DocumentosSanitariosOficiais
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentoId && d.AnimalId == animalId, cancellationToken);

        if (doc is null)
        {
            return Result.Failure<(DownloadedFileResult, string)>(Error.NotFound(
                "Animais.DocumentoNaoEncontrado",
                "Documento sanitário oficial não encontrado."));
        }

        var downloadResult = await _fileStorageService.DownloadAsync(doc.ArquivoStorageKey, cancellationToken);
        if (downloadResult.IsFailure)
        {
            return Result.Failure<(DownloadedFileResult, string)>(downloadResult.Error);
        }

        return Result.Success((downloadResult.Value, doc.NomeArquivoOriginal));
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirDocumentoAsync(
        Guid animalId,
        Guid documentoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await _rastreabilidadeService.ObterAnimalComValidacaoAcessoAsync(
            animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure(animalResult.Error);
        }

        var doc = await _dbContext.DocumentosSanitariosOficiais
            .FirstOrDefaultAsync(d => d.Id == documentoId && d.AnimalId == animalId, cancellationToken);

        if (doc is null)
        {
            return Result.Failure(Error.NotFound(
                "Animais.DocumentoNaoEncontrado",
                "Documento sanitário oficial não encontrado."));
        }

        var storageKey = doc.ArquivoStorageKey;
        _dbContext.DocumentosSanitariosOficiais.Remove(doc);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _fileStorageService.DeleteAsync(storageKey, cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<ResumoGtaAnimalDto>> ObterResumoGtaAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await _rastreabilidadeService.ObterAnimalComValidacaoAcessoAsync(
            animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<ResumoGtaAnimalDto>(animalResult.Error);
        }

        var animal = animalResult.Value;
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        var proprietarioResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(animal.ProprietarioId, cancellationToken);
        var proprietario = proprietarioResult.IsSuccess ? proprietarioResult.Value : null;

        IReadOnlyList<IdentificadorAnimalDto> identificadores = await _dbContext.IdentificadoresAnimais
            .AsNoTracking()
            .Where(i => i.AnimalId == animal.Id && i.Ativo)
            .OrderBy(i => i.Tipo)
            .ThenBy(i => i.Codigo)
            .Select(i => new IdentificadorAnimalDto(i.Id, i.AnimalId, i.Tipo, i.Codigo, i.Ativo, i.DataVinculoUtc))
            .ToListAsync(cancellationToken);

        var docsEntidades = await _dbContext.DocumentosSanitariosOficiais
            .AsNoTracking()
            .Where(d => d.AnimalId == animal.Id)
            .OrderByDescending(d => d.DataEmissao)
            .ToListAsync(cancellationToken);

        IReadOnlyList<DocumentoSanitarioOficialDto> documentos = docsEntidades
            .Select(d => MapearDto(d, hoje))
            .ToList();

        var vacinasResult = await _vacinacaoModuleApi.ListarVacinasVigentesAsync(animal.Id, cancellationToken);
        var vacinasVigentes = vacinasResult.IsSuccess ? vacinasResult.Value : [];

        var carenciasResult = await _vacinacaoModuleApi.ObterCarenciasAtivasAsync(animal.Id, cancellationToken);
        var carenciasAtivas = carenciasResult.IsSuccess ? carenciasResult.Value : [];

        var pendencias = new List<PendenciaGtaDto>();

        if (identificadores.Count == 0)
        {
            pendencias.Add(new PendenciaGtaDto(
                "GTA.SemIdentificadorFisico",
                "Nenhum identificador físico (brinco, chip RFID ou marca) cadastrado para o animal.",
                Impeditiva: false));
        }

        // Regra sanitária oficial: equinos exigem exames negativos e válidos de AIE e Mormo para trânsito.
        if (animal.Especie == EspecieAnimal.Equino)
        {
            var temAieValido = documentos.Any(d =>
                d.Tipo == TipoDocumentoSanitarioOficial.ExameAie
                && d.Resultado == ResultadoExameOficial.Negativo
                && d.StatusValidade is StatusValidadeDocumentoOficial.Valido or StatusValidadeDocumentoOficial.Vencendo);

            if (!temAieValido)
            {
                pendencias.Add(new PendenciaGtaDto(
                    "GTA.AieAusenteOuVencido",
                    "Exame de Anemia Infecciosa Equina (AIE) negativo e dentro da validade é obrigatório para trânsito de equinos.",
                    Impeditiva: true));
            }

            var temMormoValido = documentos.Any(d =>
                d.Tipo == TipoDocumentoSanitarioOficial.ExameMormo
                && d.Resultado == ResultadoExameOficial.Negativo
                && d.StatusValidade is StatusValidadeDocumentoOficial.Valido or StatusValidadeDocumentoOficial.Vencendo);

            if (!temMormoValido)
            {
                pendencias.Add(new PendenciaGtaDto(
                    "GTA.MormoAusenteOuVencido",
                    "Exame de Mormo negativo e dentro da validade é obrigatório para trânsito de equinos.",
                    Impeditiva: true));
            }
        }

        if (documentos.Any(d => d.Resultado == ResultadoExameOficial.Positivo))
        {
            pendencias.Add(new PendenciaGtaDto(
                "GTA.ExamePositivoRegistrado",
                "Há exame sanitário oficial com resultado POSITIVO registrado para este animal.",
                Impeditiva: true));
        }

        if (carenciasAtivas.Count > 0)
        {
            pendencias.Add(new PendenciaGtaDto(
                "GTA.CarenciaMedicamentosaAtiva",
                $"Existem {carenciasAtivas.Count} período(s) de carência medicamentosa vigente(s) (verifique finalidade de abate/ordenha).",
                Impeditiva: false));
        }

        var aptoParaTransito = !pendencias.Any(p => p.Impeditiva);

        return Result.Success(new ResumoGtaAnimalDto(
            AnimalId: animal.Id,
            NomeAnimal: animal.Nome,
            Especie: animal.Especie,
            Raca: animal.Raca,
            NomeProprietario: proprietario?.NomeCompleto ?? "Proprietário",
            NomePropriedade: proprietario?.NomePropriedade,
            Cidade: proprietario?.Cidade,
            Estado: proprietario?.Estado,
            AptoParaTransito: aptoParaTransito,
            IdentificadoresAtivos: identificadores,
            DocumentosOficiais: documentos,
            VacinasVigentes: vacinasVigentes,
            CarenciasAtivas: carenciasAtivas,
            Pendencias: pendencias));
    }

    /// <inheritdoc />
    public async Task<Result<ResumoGtaPdfDto>> GerarResumoGtaPdfAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var resumoResult = await ObterResumoGtaAsync(animalId, usuarioId, role, cancellationToken);
        if (resumoResult.IsFailure)
        {
            return Result.Failure<ResumoGtaPdfDto>(resumoResult.Error);
        }

        var resumo = resumoResult.Value;
        var geradoEmUtc = _timeProvider.GetUtcNow().UtcDateTime;

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("RESUMO CONSOLIDADO PARA EMISSÃO DE GTA").Bold().FontSize(14).FontColor(Colors.Green.Darken3);
                            c.Item().Text($"VetPorte — Dossiê Sanitário e Documental • Gerado em {geradoEmUtc:dd/MM/yyyy HH:mm} UTC")
                                .FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                        });
                        row.ConstantItem(150).AlignRight().Element(e =>
                        {
                            var bg = resumo.AptoParaTransito ? Colors.Green.Lighten4 : Colors.Orange.Lighten4;
                            var fg = resumo.AptoParaTransito ? Colors.Green.Darken3 : Colors.Orange.Darken4;
                            var texto = resumo.AptoParaTransito ? "APTO PARA TRÂNSITO" : "COM PENDÊNCIAS";
                            e.Background(bg).Padding(6).AlignCenter().Text(texto).Bold().FontSize(9).FontColor(fg);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // 1. Dados do Animal e Propriedade
                    col.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(c =>
                    {
                        c.Spacing(3);
                        c.Item().Text("1. Identificação do Animal e Propriedade").Bold().FontSize(11).FontColor(Colors.Green.Darken3);
                        c.Item().Text($"Animal: {resumo.NomeAnimal} • Espécie: {resumo.Especie}" +
                            (string.IsNullOrWhiteSpace(resumo.Raca) ? string.Empty : $" • Raça: {resumo.Raca}"));
                        c.Item().Text($"Proprietário: {resumo.NomeProprietario}");
                        var local = string.Join(" — ", new[]
                        {
                            resumo.NomePropriedade,
                            string.Join("/", new[] { resumo.Cidade, resumo.Estado }.Where(s => !string.IsNullOrWhiteSpace(s)))
                        }.Where(s => !string.IsNullOrWhiteSpace(s)));
                        c.Item().Text($"Propriedade / Origem: {(string.IsNullOrWhiteSpace(local) ? "Não informada" : local)}");
                    });

                    // 2. Identificadores Físicos Ativos
                    col.Item().Column(c =>
                    {
                        c.Spacing(3);
                        c.Item().Text("2. Identificadores Físicos Ativos").Bold().FontSize(11).FontColor(Colors.Green.Darken3);
                        if (resumo.IdentificadoresAtivos.Count == 0)
                        {
                            c.Item().Text("Nenhum identificador físico ativo cadastrado.").Italic().FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            foreach (var idItem in resumo.IdentificadoresAtivos)
                            {
                                c.Item().Text($"• {idItem.Tipo}: {idItem.Codigo}");
                            }
                        }
                    });

                    // 3. Documentos Sanitários Oficiais
                    col.Item().Column(c =>
                    {
                        c.Spacing(4);
                        c.Item().Text("3. Documentos Sanitários Oficiais (Mormo, AIE, Certificados, GTA)").Bold().FontSize(11).FontColor(Colors.Green.Darken3);
                        if (resumo.DocumentosOficiais.Count == 0)
                        {
                            c.Item().Text("Nenhum documento oficial anexado.").Italic().FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            c.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(3);
                                    columns.RelativeColumn(1.5f);
                                    columns.RelativeColumn(2);
                                });
                                table.Header(header =>
                                {
                                    header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Tipo").Bold().FontSize(9);
                                    header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Número").Bold().FontSize(9);
                                    header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Emissor").Bold().FontSize(9);
                                    header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Resultado").Bold().FontSize(9);
                                    header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Validade").Bold().FontSize(9);
                                });
                                foreach (var d in resumo.DocumentosOficiais)
                                {
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(FormatarTipoDocumento(d.Tipo)).FontSize(9);
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(d.NumeroDocumento).FontSize(9);
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(d.LaboratorioOrgaoEmissor).FontSize(9);
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(FormatarResultado(d.Resultado)).FontSize(9);
                                    var valTexto = d.DataValidade.HasValue
                                        ? $"{d.DataValidade.Value:dd/MM/yyyy} ({FormatarStatusValidade(d.StatusValidade)})"
                                        : "Sem validade";
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(valTexto).FontSize(9);
                                }
                            });
                        }
                    });

                    // 4. Vacinas Vigentes
                    col.Item().Column(c =>
                    {
                        c.Spacing(3);
                        c.Item().Text("4. Vacinas Vigentes").Bold().FontSize(11).FontColor(Colors.Green.Darken3);
                        if (resumo.VacinasVigentes.Count == 0)
                        {
                            c.Item().Text("Nenhuma vacina vigente registrada.").Italic().FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            foreach (var v in resumo.VacinasVigentes)
                            {
                                var reforco = v.ProximaDose.HasValue ? $" • Próx. dose: {v.ProximaDose.Value:dd/MM/yyyy}" : string.Empty;
                                c.Item().Text($"• {v.NomeProduto} — Aplicada em {v.DataAplicacao:dd/MM/yyyy}{reforco}");
                            }
                        }
                    });

                    // 5. Carências Medicamentosas Ativas
                    if (resumo.CarenciasAtivas.Count > 0)
                    {
                        col.Item().Column(c =>
                        {
                            c.Spacing(3);
                            c.Item().Text("5. Carências Medicamentosas Ativas").Bold().FontSize(11).FontColor(Colors.Orange.Darken4);
                            foreach (var car in resumo.CarenciasAtivas)
                            {
                                var detalhes = new List<string>();
                                if (car.DataLiberacaoCarne.HasValue) detalhes.Add($"Carne: até {car.DataLiberacaoCarne.Value:dd/MM/yyyy}");
                                if (car.DataLiberacaoLeite.HasValue) detalhes.Add($"Leite: até {car.DataLiberacaoLeite.Value:dd/MM/yyyy}");
                                c.Item().Text($"• {car.NomeProduto} ({string.Join(" | ", detalhes)})");
                            }
                        });
                    }

                    // 6. Checklist de Pendências GTA
                    col.Item().Column(c =>
                    {
                        c.Spacing(3);
                        c.Item().Text("Checklist de Pendências para GTA").Bold().FontSize(11).FontColor(Colors.Green.Darken3);
                        if (resumo.Pendencias.Count == 0)
                        {
                            c.Item().Text("Nenhuma pendência identificada.").FontColor(Colors.Green.Darken3);
                        }
                        else
                        {
                            foreach (var p in resumo.Pendencias)
                            {
                                var tag = p.Impeditiva ? "[IMPEDITIVA] " : "[AVISO] ";
                                var cor = p.Impeditiva ? Colors.Red.Darken2 : Colors.Orange.Darken3;
                                c.Item().Text($"{tag}{p.Descricao}").FontColor(cor);
                            }
                        }
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Documento auxiliar gerado pelo VetPorte para conferência e preenchimento da Guia de Trânsito Animal (GTA). Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();

        var nomeSeguro = string.Concat(resumo.NomeAnimal
            .Trim()
            .ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-'))
            .Trim('-');
        if (string.IsNullOrWhiteSpace(nomeSeguro))
        {
            nomeSeguro = animalId.ToString("N")[..8];
        }

        return Result.Success(new ResumoGtaPdfDto(
            Conteudo: pdfBytes,
            ContentType: "application/pdf",
            NomeArquivo: $"resumo-gta-{nomeSeguro}.pdf"));
    }

    private static string FormatarTipoDocumento(TipoDocumentoSanitarioOficial tipo) => tipo switch
    {
        TipoDocumentoSanitarioOficial.ExameMormo => "Exame de Mormo",
        TipoDocumentoSanitarioOficial.ExameAie => "Exame de AIE",
        TipoDocumentoSanitarioOficial.CertificadoVacinacao => "Certificado de Vacinação",
        TipoDocumentoSanitarioOficial.Gta => "GTA",
        _ => "Outro"
    };

    private static string FormatarResultado(ResultadoExameOficial resultado) => resultado switch
    {
        ResultadoExameOficial.Negativo => "Negativo",
        ResultadoExameOficial.Positivo => "Positivo",
        _ => "Não aplicável"
    };

    private static string FormatarStatusValidade(StatusValidadeDocumentoOficial status) => status switch
    {
        StatusValidadeDocumentoOficial.Valido => "Válido",
        StatusValidadeDocumentoOficial.Vencendo => "Vencendo",
        StatusValidadeDocumentoOficial.Vencido => "Vencido",
        _ => "Sem validade"
    };

    private static DocumentoSanitarioOficialDto MapearDto(DocumentoSanitarioOficial entity, DateOnly hoje)
    {
        var (status, dias) = AnimaisValidacoes.CalcularStatusValidadeDocumento(entity.DataValidade, hoje);
        return new DocumentoSanitarioOficialDto(
            entity.Id,
            entity.AnimalId,
            entity.Tipo,
            entity.NumeroDocumento,
            entity.LaboratorioOrgaoEmissor,
            entity.DataEmissao,
            entity.DataValidade,
            entity.Resultado,
            entity.NomeArquivoOriginal,
            entity.ContentType,
            status,
            dias,
            entity.RegistradoPorUserId,
            entity.DataCriacaoUtc);
    }

    private static string ObterExtensao(string contentType, string? nomeOriginal)
    {
        var mime = contentType.Trim().ToLowerInvariant();
        if (mime == "application/pdf") return ".pdf";
        if (mime == "image/png") return ".png";
        if (mime == "image/jpeg") return ".jpg";
        if (mime == "image/webp") return ".webp";

        var ext = Path.GetExtension(nomeOriginal ?? string.Empty);
        return string.IsNullOrWhiteSpace(ext) ? ".bin" : ext.ToLowerInvariant();
    }
}
