using Microsoft.EntityFrameworkCore;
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
        await _dbContext.SaveChangesAsync(cancellationToken);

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
