using System.Text;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Modules.Animais.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.QrCode;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Implementação do serviço de rastreabilidade física (brincos, RFID, marcas) e QR Code individual do módulo <c>Animais</c>.
/// </summary>
public sealed class RastreabilidadeService : IRastreabilidadeService
{
    private readonly AnimaisDbContext _dbContext;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly TimeProvider _timeProvider;

    static RastreabilidadeService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>
    /// Inicializa uma nova instância de <see cref="RastreabilidadeService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público de validação de permissões veterinárias.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public RastreabilidadeService(
        AnimaisDbContext dbContext,
        IAcessoModuleApi acessoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _acessoModuleApi = acessoModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<IdentificadorAnimalDto>> AdicionarIdentificadorAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarIdentificadorAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarIdentificador(request.Tipo, request.Codigo);
        if (validacao.IsFailure)
        {
            return Result.Failure<IdentificadorAnimalDto>(validacao.Error);
        }

        var animalResult = await ObterAnimalComValidacaoAcessoAsync(animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<IdentificadorAnimalDto>(animalResult.Error);
        }

        var animal = animalResult.Value;
        var codigoLimpo = request.Codigo.Trim();
        var codigoNormalizado = AnimaisValidacoes.NormalizarCodigoIdentificador(codigoLimpo);

        var jaExiste = await _dbContext.IdentificadoresAnimais
            .AnyAsync(
                i => i.ProprietarioId == animal.ProprietarioId
                     && i.Tipo == request.Tipo
                     && i.CodigoNormalizado == codigoNormalizado
                     && i.Ativo,
                cancellationToken);

        if (jaExiste)
        {
            return Result.Failure<IdentificadorAnimalDto>(Error.Conflict(
                "Animais.IdentificadorDuplicado",
                "Já existe um identificador físico ativo com este tipo e código nesta propriedade."));
        }

        var entidade = new IdentificadorAnimal
        {
            Id = Guid.NewGuid(),
            AnimalId = animal.Id,
            ProprietarioId = animal.ProprietarioId,
            Tipo = request.Tipo,
            Codigo = codigoLimpo,
            CodigoNormalizado = codigoNormalizado,
            Ativo = true,
            DataVinculoUtc = _timeProvider.GetUtcNow().UtcDateTime
        };

        _dbContext.IdentificadoresAnimais.Add(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(entidade));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<IdentificadorAnimalDto>>> ListarIdentificadoresAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await ObterAnimalComValidacaoAcessoAsync(animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<IdentificadorAnimalDto>>(animalResult.Error);
        }

        IReadOnlyList<IdentificadorAnimalDto> lista = await _dbContext.IdentificadoresAnimais
            .AsNoTracking()
            .Where(i => i.AnimalId == animalId && i.Ativo)
            .OrderBy(i => i.Tipo)
            .ThenBy(i => i.Codigo)
            .Select(i => new IdentificadorAnimalDto(
                i.Id,
                i.AnimalId,
                i.Tipo,
                i.Codigo,
                i.Ativo,
                i.DataVinculoUtc))
            .ToListAsync(cancellationToken);

        return Result.Success(lista);
    }

    /// <inheritdoc />
    public async Task<Result> InativarIdentificadorAsync(
        Guid animalId,
        Guid identificadorId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await ObterAnimalComValidacaoAcessoAsync(animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure(animalResult.Error);
        }

        var identificador = await _dbContext.IdentificadoresAnimais
            .FirstOrDefaultAsync(i => i.Id == identificadorId && i.AnimalId == animalId && i.Ativo, cancellationToken);

        if (identificador is null)
        {
            return Result.Failure(Error.NotFound(
                "Animais.IdentificadorNaoEncontrado",
                "Identificador físico não encontrado para este animal."));
        }

        identificador.Ativo = false;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>> BuscarPorIdentificadorAsync(
        string codigo,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return Result.Failure<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>(Error.Validation(
                "Animais.BuscaCodigoObrigatorio",
                "Informe ao menos um caractere do código do brinco ou chip RFID para buscar."));
        }

        var termo = AnimaisValidacoes.NormalizarCodigoIdentificador(codigo);
        var query = _dbContext.IdentificadoresAnimais
            .AsNoTracking()
            .Where(i => i.Ativo && i.Animal != null && i.Animal.Ativo && i.CodigoNormalizado.Contains(termo));

        if (role == VetAppRoles.Proprietario)
        {
            query = query.Where(i => i.ProprietarioId == usuarioId);
        }
        else if (role == VetAppRoles.Veterinario)
        {
            var autorizadosResult = await _acessoModuleApi.ListarAnimaisAutorizadosAsync(usuarioId, cancellationToken);
            if (autorizadosResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>(autorizadosResult.Error);
            }

            var idsAutorizados = autorizadosResult.Value;
            if (idsAutorizados.Count == 0)
            {
                return Result.Success<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>([]);
            }

            query = query.Where(i => idsAutorizados.Contains(i.AnimalId));
        }
        else
        {
            return Result.Failure<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>(Error.Forbidden(
                "Animais.PerfilNaoAutorizado",
                "Perfil sem permissão para buscar animais por identificador."));
        }

        IReadOnlyList<BuscaAnimalPorIdentificadorDto> resultados = await query
            .OrderBy(i => i.Animal!.Nome)
            .ThenBy(i => i.Tipo)
            .Select(i => new BuscaAnimalPorIdentificadorDto(
                i.AnimalId,
                i.Animal!.Nome,
                i.Animal.Especie,
                i.Animal.Raca,
                i.Tipo,
                i.Codigo))
            .ToListAsync(cancellationToken);

        return Result.Success(resultados);
    }

    /// <inheritdoc />
    public async Task<Result<QrCodeAcessoAnimalDto>> VerificarAcessoQrCodeAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animal = await _dbContext.Animais
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure<QrCodeAcessoAnimalDto>(Error.NotFound(
                "Animais.NaoEncontrado",
                "Animal não encontrado."));
        }

        if (role == VetAppRoles.Proprietario)
        {
            if (animal.ProprietarioId == usuarioId)
            {
                return Result.Success(new QrCodeAcessoAnimalDto(
                    animal.Id,
                    StatusAcessoQrAnimal.AcessoPermitido,
                    animal.Nome,
                    "Acesso liberado ao proprietário do animal."));
            }

            // Outro proprietário sem vínculo recebe 403 Forbidden sem exposição de dados.
            return Result.Failure<QrCodeAcessoAnimalDto>(Error.Forbidden(
                "Animais.QrAcessoNegado",
                "Você não possui permissão para acessar a ficha deste animal."));
        }

        if (role == VetAppRoles.Veterinario)
        {
            var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(usuarioId, animalId, cancellationToken);
            if (acessoResult.IsFailure)
            {
                return Result.Failure<QrCodeAcessoAnimalDto>(acessoResult.Error);
            }

            if (acessoResult.Value)
            {
                return Result.Success(new QrCodeAcessoAnimalDto(
                    animal.Id,
                    StatusAcessoQrAnimal.AcessoPermitido,
                    animal.Nome,
                    "Acesso clínico autorizado para este animal."));
            }

            // Veterinário autenticado sem acesso: não vaza nome/dados do animal, apenas permite solicitar acesso.
            return Result.Success(new QrCodeAcessoAnimalDto(
                animal.Id,
                StatusAcessoQrAnimal.PodeSolicitarAcesso,
                NomeAnimal: null,
                "Você ainda não possui autorização para este animal. Solicite acesso rápido ao proprietário."));
        }

        return Result.Failure<QrCodeAcessoAnimalDto>(Error.Forbidden(
            "Animais.QrAcessoNegado",
            "Perfil sem permissão para acessar este recurso."));
    }

    /// <inheritdoc />
    public async Task<Result<EtiquetaQrCodeArquivoDto>> GerarEtiquetaQrCodeAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        string baseUrl,
        string? formato = "pdf",
        CancellationToken cancellationToken = default)
    {
        var animalResult = await ObterAnimalComValidacaoAcessoAsync(animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<EtiquetaQrCodeArquivoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;
        var origemNormalizada = string.IsNullOrWhiteSpace(baseUrl)
            ? "https://vetporte.app"
            : baseUrl.Trim().TrimEnd('/');

        var urlQr = $"{origemNormalizada}/a/{animal.Id:D}";
        var svgResult = QrCodeSvgGenerator.GerarSvg(urlQr);
        if (svgResult.IsFailure)
        {
            return Result.Failure<EtiquetaQrCodeArquivoDto>(svgResult.Error);
        }

        var formatoNormalizado = string.IsNullOrWhiteSpace(formato)
            ? "pdf"
            : formato.Trim().ToLowerInvariant();

        if (formatoNormalizado == "svg")
        {
            var svgBytes = Encoding.UTF8.GetBytes(svgResult.Value);
            return Result.Success(new EtiquetaQrCodeArquivoDto(
                svgBytes,
                "image/svg+xml",
                $"qrcode-{animal.Id:N}.svg"));
        }

        if (formatoNormalizado != "pdf")
        {
            return Result.Failure<EtiquetaQrCodeArquivoDto>(Error.Validation(
                "Animais.QrFormatoInvalido",
                "Formato inválido para etiqueta QR Code. Utilize 'pdf' ou 'svg'."));
        }

        var identificadorPrincipal = await _dbContext.IdentificadoresAnimais
            .AsNoTracking()
            .Where(i => i.AnimalId == animal.Id && i.Ativo)
            .OrderBy(i => i.Tipo)
            .ThenBy(i => i.DataVinculoUtc)
            .Select(i => new { i.Tipo, i.Codigo })
            .FirstOrDefaultAsync(cancellationToken);

        var textoIdentificador = identificadorPrincipal is null
            ? "Sem brinco/chip cadastrado"
            : $"{FormatarTipoIdentificador(identificadorPrincipal.Tipo)}: {identificadorPrincipal.Codigo}";

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                // Etiqueta compacta para baia / identificação individual (A6 paisagem).
                page.Size(PageSizes.A6.Landscape());
                page.Margin(14);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor("#111827"));

                page.Content().Border(1.5f).BorderColor("#1B4332").Padding(12).Row(row =>
                {
                    row.ConstantItem(135).AlignMiddle().AlignCenter().Svg(svgResult.Value);
                    row.ConstantItem(12);
                    row.RelativeItem().AlignMiddle().Column(col =>
                    {
                        col.Spacing(4);
                        col.Item().Text("VETPORTE — IDENTIFICAÇÃO INDIVIDUAL")
                            .FontSize(8).SemiBold().FontColor("#1B4332");
                        col.Item().Text(animal.Nome)
                            .FontSize(16).Bold().FontColor("#111827");
                        col.Item().Text($"{animal.Especie}{(string.IsNullOrWhiteSpace(animal.Raca) ? string.Empty : $" • {animal.Raca}")}")
                            .FontSize(10).FontColor("#374151");
                        col.Item().PaddingTop(4).Background("#ECFDF5").Padding(6)
                            .Text(textoIdentificador)
                            .FontSize(10).SemiBold().FontColor("#065F46");
                        col.Item().PaddingTop(6).Text("Escaneie o QR Code para acessar a ficha clínica e sanitária (acesso autenticado).")
                            .FontSize(7.5f).FontColor("#6B7280");
                    });
                });
            });
        }).GeneratePdf();

        return Result.Success(new EtiquetaQrCodeArquivoDto(
            pdfBytes,
            "application/pdf",
            $"etiqueta-qrcode-{animal.Id:N}.pdf"));
    }

    internal async Task<Result<Animal>> ObterAnimalComValidacaoAcessoAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        bool requerEdicao,
        CancellationToken cancellationToken)
    {
        var animal = await _dbContext.Animais
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure<Animal>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        if (role == VetAppRoles.Proprietario)
        {
            if (animal.ProprietarioId != usuarioId)
            {
                return Result.Failure<Animal>(Error.Forbidden(
                    "Animais.AcessoNegado",
                    "Você não possui permissão para acessar este animal."));
            }

            return Result.Success(animal);
        }

        if (role == VetAppRoles.Veterinario)
        {
            var acessoResult = requerEdicao
                ? await _acessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync(usuarioId, animalId, cancellationToken)
                : await _acessoModuleApi.VeterinarioPossuiAcessoAsync(usuarioId, animalId, cancellationToken);

            if (acessoResult.IsFailure)
            {
                return Result.Failure<Animal>(acessoResult.Error);
            }

            if (!acessoResult.Value)
            {
                return Result.Failure<Animal>(Error.Forbidden(
                    requerEdicao ? "Animais.PermissaoEdicaoNegada" : "Animais.AcessoNegado",
                    requerEdicao
                        ? "Seu nível de permissão atual é somente leitura ou não há autorização ativa para alterar este animal."
                        : "Você não possui autorização ativa para acessar este animal."));
            }

            return Result.Success(animal);
        }

        return Result.Failure<Animal>(Error.Forbidden("Animais.PerfilNaoAutorizado", "Perfil sem permissão para acessar este animal."));
    }

    private static IdentificadorAnimalDto MapearDto(IdentificadorAnimal entity) =>
        new(
            entity.Id,
            entity.AnimalId,
            entity.Tipo,
            entity.Codigo,
            entity.Ativo,
            entity.DataVinculoUtc);

    private static string FormatarTipoIdentificador(TipoIdentificadorFisico tipo) => tipo switch
    {
        TipoIdentificadorFisico.BrincoVisual => "Brinco",
        TipoIdentificadorFisico.ChipRfid => "Chip RFID",
        TipoIdentificadorFisico.MarcaFerro => "Marca a Ferro",
        TipoIdentificadorFisico.Tatuagem => "Tatuagem",
        TipoIdentificadorFisico.RegistroGenealogico => "Registro",
        _ => "ID"
    };
}
