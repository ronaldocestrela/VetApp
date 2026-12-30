using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Modules.AtendimentoClinico.Data.Entities;
using VetApp.Modules.AtendimentoClinico.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Implementação de <see cref="IDocumentoClinicoService"/> responsável por receitas, laudos e atestados clínicos.
/// </summary>
public sealed class DocumentoClinicoService : IDocumentoClinicoService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AtendimentoClinicoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly IDocumentoClinicoPdfGenerator _pdfGenerator;
    private readonly IFileStorageService _fileStorageService;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DocumentoClinicoService"/>.
    /// </summary>
    public DocumentoClinicoService(
        AtendimentoClinicoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        IDocumentoClinicoPdfGenerator pdfGenerator,
        IFileStorageService fileStorageService,
        TimeProvider? timeProvider = null)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _pdfGenerator = pdfGenerator;
        _fileStorageService = fileStorageService;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<Result<DocumentoClinicoDetalheDto>> EmitirAsync(
        Guid veterinarioId,
        EmitirDocumentoClinicoRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = DocumentoClinicoValidacoes.ValidarEmissao(request);
        if (validacao.IsFailure)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(validacao.Error);
        }

        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(animalResult.Error);
        }

        // Emissão de documentos oficiais exige permissão de EdicaoTotal do veterinário sobre o animal.
        var permissaoEdicaoResult = await _acessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync(
            veterinarioId,
            request.AnimalId,
            cancellationToken);

        if (permissaoEdicaoResult.IsFailure)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(permissaoEdicaoResult.Error);
        }

        if (!permissaoEdicaoResult.Value)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(
                Error.Forbidden(
                    "DocumentoClinico.EdicaoNaoAutorizada",
                    "Você não possui permissão de edição total para emitir documentos clínicos para este animal."));
        }

        if (request.AtendimentoId.HasValue)
        {
            var atendimentoValido = await _dbContext.AtendimentosClinicos
                .AsNoTracking()
                .AnyAsync(
                    a => a.Id == request.AtendimentoId.Value && a.AnimalId == request.AnimalId,
                    cancellationToken);

            if (!atendimentoValido)
            {
                return Result.Failure<DocumentoClinicoDetalheDto>(
                    Error.NotFound(
                        "DocumentoClinico.AtendimentoNaoEncontrado",
                        "O atendimento clínico informado não foi encontrado para este animal."));
            }
        }

        var codigoVerificacao = await GerarCodigoUnicoAsync(cancellationToken);
        var conteudoJson = SerializarConteudo(request);

        var entidade = new DocumentoClinico
        {
            Id = Guid.NewGuid(),
            AtendimentoId = request.AtendimentoId,
            AnimalId = request.AnimalId,
            VeterinarioId = veterinarioId,
            Tipo = request.Tipo,
            ConteudoEstruturadoJson = conteudoJson,
            CodigoVerificacao = codigoVerificacao,
            DataEmissaoUtc = _timeProvider.GetUtcNow()
        };

        _dbContext.DocumentosClinicos.Add(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(
            [animalResult.Value.ProprietarioId, veterinarioId],
            cancellationToken);

        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        return Result.Success(MapearDetalheDto(entidade, animalResult.Value, usuarios));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<DocumentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarLeituraAnimalAsync(animalId, usuarioId, role, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DocumentoClinicoResumoDto>>(autorizacao.Error);
        }

        var documentos = await _dbContext.DocumentosClinicos
            .AsNoTracking()
            .Where(d => d.AnimalId == animalId)
            .ToListAsync(cancellationToken);

        documentos = documentos
            .OrderByDescending(d => d.DataEmissaoUtc)
            .ToList();

        if (documentos.Count == 0)
        {
            return Result.Success<IReadOnlyList<DocumentoClinicoResumoDto>>([]);
        }

        var vetIds = documentos.Select(d => d.VeterinarioId).Distinct().ToArray();
        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(vetIds, cancellationToken);
        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        IReadOnlyList<DocumentoClinicoResumoDto> lista = documentos
            .Select(d =>
            {
                usuarios.TryGetValue(d.VeterinarioId, out var vet);
                return new DocumentoClinicoResumoDto(
                    Id: d.Id,
                    AnimalId: d.AnimalId,
                    AtendimentoId: d.AtendimentoId,
                    Tipo: d.Tipo,
                    TituloResumo: ExtrairTituloResumo(d),
                    CodigoVerificacao: d.CodigoVerificacao,
                    DataEmissaoUtc: d.DataEmissaoUtc,
                    NomeVeterinario: vet?.NomeCompleto ?? "Médico Veterinário",
                    CrmvVeterinario: vet?.Crmv,
                    UfCrmvVeterinario: vet?.UfCrmv);
            })
            .ToList();

        return Result.Success(lista);
    }

    /// <inheritdoc />
    public async Task<Result<DocumentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.DocumentosClinicos
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(
                Error.NotFound("DocumentoClinico.NaoEncontrado", "Documento clínico não encontrado."));
        }

        var autorizacao = await ValidarLeituraAnimalAsync(entidade.AnimalId, usuarioId, role, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(autorizacao.Error);
        }

        var animal = autorizacao.Value;
        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(
            [animal.ProprietarioId, entidade.VeterinarioId],
            cancellationToken);

        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        return Result.Success(MapearDetalheDto(entidade, animal, usuarios));
    }

    /// <inheritdoc />
    public async Task<Result<DocumentoPdfResult>> GerarPdfAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var detalheResult = await ObterPorIdAsync(id, usuarioId, role, cancellationToken);
        if (detalheResult.IsFailure)
        {
            return Result.Failure<DocumentoPdfResult>(detalheResult.Error);
        }

        var detalhe = detalheResult.Value;
        var rubricaBytes = await CarregarRubricaBestEffortAsync(detalhe.VeterinarioId, cancellationToken);

        var pdfBytes = _pdfGenerator.GerarPdf(detalhe, rubricaBytes);
        var nomeArquivo = DocumentoClinicoValidacoes.GerarNomeArquivoPdf(
            detalhe.Tipo,
            detalhe.NomeAnimal,
            detalhe.DataEmissaoUtc);

        return Result.Success(new DocumentoPdfResult(pdfBytes, nomeArquivo));
    }

    /// <inheritdoc />
    public async Task<Result<VerificacaoDocumentoPublicoDto>> VerificarPorCodigoAsync(
        string codigoVerificacao,
        CancellationToken cancellationToken = default)
    {
        var codigoNormalizado = DocumentoClinicoValidacoes.NormalizarCodigoVerificacao(codigoVerificacao);
        if (string.IsNullOrWhiteSpace(codigoNormalizado))
        {
            return Result.Failure<VerificacaoDocumentoPublicoDto>(
                Error.Validation("DocumentoClinico.CodigoObrigatorio", "Informe o código de verificação do documento."));
        }

        var entidade = await _dbContext.DocumentosClinicos
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.CodigoVerificacao == codigoNormalizado, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<VerificacaoDocumentoPublicoDto>(
                Error.NotFound(
                    "DocumentoClinico.CodigoNaoEncontrado",
                    "Nenhum documento clínico autêntico foi encontrado com o código informado."));
        }

        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(entidade.AnimalId, cancellationToken);
        var vetResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(entidade.VeterinarioId, cancellationToken);

        return Result.Success(new VerificacaoDocumentoPublicoDto(
            Valido: true,
            CodigoVerificacao: entidade.CodigoVerificacao,
            Tipo: entidade.Tipo,
            DataEmissaoUtc: entidade.DataEmissaoUtc,
            NomeVeterinario: vetResult.IsSuccess ? vetResult.Value.NomeCompleto : "Médico Veterinário",
            CrmvVeterinario: vetResult.IsSuccess ? vetResult.Value.Crmv : null,
            UfCrmvVeterinario: vetResult.IsSuccess ? vetResult.Value.UfCrmv : null,
            NomeAnimal: animalResult.IsSuccess ? animalResult.Value.Nome : "Animal",
            EspecieAnimal: animalResult.IsSuccess ? animalResult.Value.Especie : EspecieAnimal.Outro));
    }

    private async Task<byte[]?> CarregarRubricaBestEffortAsync(Guid veterinarioId, CancellationToken cancellationToken)
    {
        var keyResult = await _identidadeModuleApi.ObterAssinaturaStorageKeyAsync(veterinarioId, cancellationToken);
        if (keyResult.IsFailure || string.IsNullOrWhiteSpace(keyResult.Value))
        {
            return null;
        }

        var downloadResult = await _fileStorageService.DownloadAsync(keyResult.Value, cancellationToken);
        return downloadResult.IsSuccess ? downloadResult.Value.Conteudo : null;
    }

    private async Task<string> GerarCodigoUnicoAsync(CancellationToken cancellationToken)
    {
        for (var tentativa = 0; tentativa < 10; tentativa++)
        {
            var candidato = DocumentoClinicoValidacoes.GerarCodigoVerificacao();
            var existe = await _dbContext.DocumentosClinicos
                .AsNoTracking()
                .AnyAsync(d => d.CodigoVerificacao == candidato, cancellationToken);

            if (!existe)
            {
                return candidato;
            }
        }

        return DocumentoClinicoValidacoes.GerarCodigoVerificacao();
    }

    private async Task<Result<AnimalResumoDto>> ValidarLeituraAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken)
    {
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AnimalResumoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            return animal.ProprietarioId == usuarioId
                ? Result.Success(animal)
                : Result.Failure<AnimalResumoDto>(Error.Forbidden(
                    "DocumentoClinico.AcessoNegado",
                    "Você não tem permissão para acessar documentos clínicos de um animal de outro proprietário."));
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(
                usuarioId,
                animalId,
                cancellationToken);

            if (acessoResult.IsFailure)
            {
                return Result.Failure<AnimalResumoDto>(acessoResult.Error);
            }

            return acessoResult.Value
                ? Result.Success(animal)
                : Result.Failure<AnimalResumoDto>(Error.Forbidden(
                    "DocumentoClinico.AcessoNegado",
                    "Você não possui autorização ativa do proprietário para consultar os documentos deste animal."));
        }

        return Result.Failure<AnimalResumoDto>(Error.Forbidden(
            "DocumentoClinico.PerfilNaoAutorizado",
            "Perfil sem permissão para acessar documentos clínicos."));
    }

    private static string SerializarConteudo(EmitirDocumentoClinicoRequest request) => request.Tipo switch
    {
        TipoDocumentoClinico.Receita => JsonSerializer.Serialize(request.Receita, JsonOptions),
        TipoDocumentoClinico.Laudo => JsonSerializer.Serialize(request.Laudo, JsonOptions),
        TipoDocumentoClinico.Atestado => JsonSerializer.Serialize(request.Atestado, JsonOptions),
        _ => "{}"
    };

    private static DocumentoClinicoDetalheDto MapearDetalheDto(
        DocumentoClinico entidade,
        AnimalResumoDto animal,
        IReadOnlyDictionary<Guid, UsuarioResumoDto> usuarios)
    {
        usuarios.TryGetValue(animal.ProprietarioId, out var proprietario);
        usuarios.TryGetValue(entidade.VeterinarioId, out var veterinario);

        ConteudoReceitaDto? receita = null;
        ConteudoLaudoDto? laudo = null;
        ConteudoAtestadoDto? atestado = null;

        switch (entidade.Tipo)
        {
            case TipoDocumentoClinico.Receita:
                receita = JsonSerializer.Deserialize<ConteudoReceitaDto>(entidade.ConteudoEstruturadoJson, JsonOptions);
                break;
            case TipoDocumentoClinico.Laudo:
                laudo = JsonSerializer.Deserialize<ConteudoLaudoDto>(entidade.ConteudoEstruturadoJson, JsonOptions);
                break;
            case TipoDocumentoClinico.Atestado:
                atestado = JsonSerializer.Deserialize<ConteudoAtestadoDto>(entidade.ConteudoEstruturadoJson, JsonOptions);
                break;
        }

        return new DocumentoClinicoDetalheDto(
            Id: entidade.Id,
            AnimalId: entidade.AnimalId,
            NomeAnimal: animal.Nome,
            EspecieAnimal: animal.Especie,
            RacaAnimal: animal.Raca,
            NomeProprietario: proprietario?.NomeCompleto ?? "Proprietário",
            AtendimentoId: entidade.AtendimentoId,
            VeterinarioId: entidade.VeterinarioId,
            NomeVeterinario: veterinario?.NomeCompleto ?? "Médico Veterinário",
            CrmvVeterinario: veterinario?.Crmv,
            UfCrmvVeterinario: veterinario?.UfCrmv,
            Tipo: entidade.Tipo,
            CodigoVerificacao: entidade.CodigoVerificacao,
            DataEmissaoUtc: entidade.DataEmissaoUtc,
            Receita: receita,
            Laudo: laudo,
            Atestado: atestado);
    }

    private static string ExtrairTituloResumo(DocumentoClinico entidade)
    {
        try
        {
            switch (entidade.Tipo)
            {
                case TipoDocumentoClinico.Receita:
                    var receita = JsonSerializer.Deserialize<ConteudoReceitaDto>(entidade.ConteudoEstruturadoJson, JsonOptions);
                    if (receita?.Itens is { Count: > 0 })
                    {
                        var primeiro = receita.Itens[0].Medicamento;
                        return receita.Itens.Count == 1
                            ? primeiro
                            : $"{primeiro} (+{receita.Itens.Count - 1})";
                    }

                    return "Receituário Veterinário";

                case TipoDocumentoClinico.Laudo:
                    var laudo = JsonSerializer.Deserialize<ConteudoLaudoDto>(entidade.ConteudoEstruturadoJson, JsonOptions);
                    return string.IsNullOrWhiteSpace(laudo?.Titulo) ? "Laudo Clínico" : laudo.Titulo;

                case TipoDocumentoClinico.Atestado:
                    var atestado = JsonSerializer.Deserialize<ConteudoAtestadoDto>(entidade.ConteudoEstruturadoJson, JsonOptions);
                    return string.IsNullOrWhiteSpace(atestado?.Finalidade) ? "Atestado Veterinário" : atestado.Finalidade;
            }
        }
        catch (JsonException)
        {
            // Fallback seguro caso algum JSON antigo esteja malformado.
        }

        return entidade.Tipo.ToString();
    }
}
