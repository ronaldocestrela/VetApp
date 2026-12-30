using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Reproducao.Data;
using VetApp.Modules.Reproducao.Data.Entities;
using VetApp.Modules.Reproducao.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Reproducao.Services;

/// <summary>
/// Implementação do serviço de ciclo reprodutivo do módulo <c>Reproducao</c>.
/// </summary>
public sealed class ReproducaoService : IReproducaoService
{
    private readonly ReproducaoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ReproducaoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Reprodução.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo de Acesso.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public ReproducaoService(
        ReproducaoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<EventoReprodutivoDto>> RegistrarEventoAsync(
        Guid usuarioId,
        string role,
        CriarEventoReprodutivoRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = ReproducaoValidacoes.ValidarCriacaoEvento(request);
        if (validacao.IsFailure)
        {
            return Result.Failure<EventoReprodutivoDto>(validacao.Error);
        }

        var femeaResult = await ValidarAcessoAnimalAsync(request.AnimalFemeaId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (femeaResult.IsFailure)
        {
            return Result.Failure<EventoReprodutivoDto>(femeaResult.Error);
        }

        var femea = femeaResult.Value;

        string? nomeReprodutorCadastrado = null;
        if (request.AnimalReprodutorId.HasValue)
        {
            var reprodutorResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalReprodutorId.Value, cancellationToken);
            if (reprodutorResult.IsFailure)
            {
                return Result.Failure<EventoReprodutivoDto>(Error.NotFound(
                    "Reproducao.ReprodutorNaoEncontrado",
                    "O reprodutor selecionado não foi encontrado."));
            }

            nomeReprodutorCadastrado = reprodutorResult.Value.Nome;
        }

        // Calcula automaticamente a data prevista de parto em coberturas/IA quando não informada manualmente.
        var dataPrevistaParto = request.DataPrevistaParto;
        if (!dataPrevistaParto.HasValue && request.Tipo is TipoEventoReprodutivo.CoberturaNatural or TipoEventoReprodutivo.InseminacaoArtificial)
        {
            dataPrevistaParto = ReproducaoValidacoes.CalcularDataPrevistaParto(femea.Especie, request.DataEvento);
        }
        else if (!dataPrevistaParto.HasValue
                 && request.Tipo == TipoEventoReprodutivo.DiagnosticoGestacao
                 && request.ResultadoGestacao == ResultadoGestacao.Positivo)
        {
            // Se o diagnóstico for positivo sem data informada, herda a previsão da última cobertura/IA anterior.
            var ultimaCobertura = await _dbContext.EventosReprodutivos
                .AsNoTracking()
                .Where(e => e.AnimalFemeaId == femea.Id
                            && e.DataEvento <= request.DataEvento
                            && (e.Tipo == TipoEventoReprodutivo.CoberturaNatural || e.Tipo == TipoEventoReprodutivo.InseminacaoArtificial)
                            && e.DataPrevistaParto != null)
                .OrderByDescending(e => e.DataEvento)
                .FirstOrDefaultAsync(cancellationToken);

            dataPrevistaParto = ultimaCobertura?.DataPrevistaParto;
        }

        // Se for parto com cria vinculada, atualiza a filiação no módulo Animais via contrato DI.
        if (request.Tipo == TipoEventoReprodutivo.Parto && request.AnimalCriaId.HasValue)
        {
            var vinculoResult = await _animaisModuleApi.VincularFiliacaoCriaAsync(
                request.AnimalCriaId.Value,
                femea.Id,
                request.AnimalReprodutorId,
                cancellationToken);

            if (vinculoResult.IsFailure)
            {
                return Result.Failure<EventoReprodutivoDto>(vinculoResult.Error);
            }
        }

        var entidade = new EventoReprodutivo
        {
            Id = Guid.NewGuid(),
            AnimalFemeaId = femea.Id,
            AnimalReprodutorId = request.AnimalReprodutorId,
            NomeSemenOuReprodutorExterno = NormalizarOpcional(request.NomeSemenOuReprodutorExterno),
            Tipo = request.Tipo,
            DataEvento = request.DataEvento,
            MetodoDiagnostico = NormalizarOpcional(request.MetodoDiagnostico),
            ResultadoGestacao = request.ResultadoGestacao,
            DataPrevistaParto = dataPrevistaParto,
            AnimalCriaId = request.Tipo == TipoEventoReprodutivo.Parto ? request.AnimalCriaId : null,
            Observacoes = NormalizarOpcional(request.Observacoes),
            RegistradoPorUserId = usuarioId,
            DataCriacaoUtc = _timeProvider.GetUtcNow().UtcDateTime
        };

        _dbContext.EventosReprodutivos.Add(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(entidade, nomeReprodutorCadastrado));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<EventoReprodutivoDto>>> ListarEventosPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var femeaResult = await ValidarAcessoAnimalAsync(animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (femeaResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<EventoReprodutivoDto>>(femeaResult.Error);
        }

        var eventos = await _dbContext.EventosReprodutivos
            .AsNoTracking()
            .Where(e => e.AnimalFemeaId == animalId)
            .OrderByDescending(e => e.DataEvento)
            .ThenByDescending(e => e.DataCriacaoUtc)
            .ToListAsync(cancellationToken);

        var reprodutorIds = eventos
            .Where(e => e.AnimalReprodutorId.HasValue)
            .Select(e => e.AnimalReprodutorId!.Value)
            .Distinct()
            .ToArray();

        Dictionary<Guid, string> nomesReprodutores = [];
        if (reprodutorIds.Length > 0)
        {
            var reprodutoresResult = await _animaisModuleApi.ListarResumosAnimaisAsync(reprodutorIds, cancellationToken);
            if (reprodutoresResult.IsSuccess)
            {
                nomesReprodutores = reprodutoresResult.Value.ToDictionary(a => a.Id, a => a.Nome);
            }
        }

        IReadOnlyList<EventoReprodutivoDto> dtos = eventos
            .Select(e => MapearDto(
                e,
                e.AnimalReprodutorId.HasValue ? nomesReprodutores.GetValueOrDefault(e.AnimalReprodutorId.Value) : null))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirEventoAsync(
        Guid eventoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var evento = await _dbContext.EventosReprodutivos
            .FirstOrDefaultAsync(e => e.Id == eventoId, cancellationToken);

        if (evento is null)
        {
            return Result.Failure(Error.NotFound("Reproducao.EventoNaoEncontrado", "Evento reprodutivo não encontrado."));
        }

        var acessoResult = await ValidarAcessoAnimalAsync(evento.AnimalFemeaId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (acessoResult.IsFailure)
        {
            return Result.Failure(acessoResult.Error);
        }

        _dbContext.EventosReprodutivos.Remove(evento);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PartoPrevistoDto>>> ListarPartosPrevistosAsync(
        Guid usuarioId,
        string role,
        int? diasHorizonte = null,
        CancellationToken cancellationToken = default)
    {
        if (diasHorizonte.HasValue && diasHorizonte.Value < 0)
        {
            return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(Error.Validation(
                "Reproducao.HorizonteInvalido",
                "O horizonte em dias deve ser maior ou igual a zero."));
        }

        IReadOnlyList<AnimalResumoDto> animais;
        if (role == VetAppRoles.Proprietario)
        {
            var animaisResult = await _animaisModuleApi.ListarResumosAnimaisPorProprietarioAsync(usuarioId, cancellationToken);
            if (animaisResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(animaisResult.Error);
            }

            animais = animaisResult.Value;
        }
        else if (role == VetAppRoles.Veterinario)
        {
            var idsResult = await _acessoModuleApi.ListarAnimaisAutorizadosAsync(usuarioId, cancellationToken);
            if (idsResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(idsResult.Error);
            }

            if (idsResult.Value.Count == 0)
            {
                return Result.Success<IReadOnlyList<PartoPrevistoDto>>([]);
            }

            var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(idsResult.Value, cancellationToken);
            if (animaisResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(animaisResult.Error);
            }

            animais = animaisResult.Value;
        }
        else
        {
            return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(Error.Forbidden(
                "Reproducao.PerfilNaoAutorizado",
                "Perfil sem permissão para consultar partos previstos."));
        }

        if (animais.Count == 0)
        {
            return Result.Success<IReadOnlyList<PartoPrevistoDto>>([]);
        }

        var partos = await BuscarPartosPrevistosInternoAsync(
            _dbContext,
            _animaisModuleApi,
            animais,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime),
            diasHorizonte,
            cancellationToken);

        return Result.Success(partos);
    }

    internal static async Task<IReadOnlyList<PartoPrevistoDto>> BuscarPartosPrevistosInternoAsync(
        ReproducaoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IReadOnlyList<AnimalResumoDto> animais,
        DateOnly hoje,
        int? diasHorizonte,
        CancellationToken cancellationToken)
    {
        var animalIds = animais.Select(a => a.Id).Distinct().ToArray();
        var animaisPorId = animais.ToDictionary(a => a.Id);

        var eventos = await dbContext.EventosReprodutivos
            .AsNoTracking()
            .Where(e => animalIds.Contains(e.AnimalFemeaId))
            .OrderByDescending(e => e.DataEvento)
            .ThenByDescending(e => e.DataCriacaoUtc)
            .ToListAsync(cancellationToken);

        if (eventos.Count == 0)
        {
            return [];
        }

        var candidatos = new List<EventoReprodutivo>();

        foreach (var grupo in eventos.GroupBy(e => e.AnimalFemeaId))
        {
            var ordenados = grupo.ToList();
            // Localiza o evento mais recente com previsão de parto (cobertura, IA ou diagnóstico positivo).
            var ultimoComPrevisao = ordenados.FirstOrDefault(e =>
                e.DataPrevistaParto.HasValue
                && (e.Tipo is TipoEventoReprodutivo.CoberturaNatural or TipoEventoReprodutivo.InseminacaoArtificial
                    || (e.Tipo == TipoEventoReprodutivo.DiagnosticoGestacao && e.ResultadoGestacao == ResultadoGestacao.Positivo)));

            if (ultimoComPrevisao is null)
            {
                continue;
            }

            // Verifica se houve parto, aborto ou diagnóstico negativo posterior que encerrou a gestação.
            var gestacaoEncerrada = ordenados.Any(e =>
                e.DataEvento >= ultimoComPrevisao.DataEvento
                && e.Id != ultimoComPrevisao.Id
                && (e.Tipo is TipoEventoReprodutivo.Parto or TipoEventoReprodutivo.Aborto
                    || (e.Tipo == TipoEventoReprodutivo.DiagnosticoGestacao && e.ResultadoGestacao == ResultadoGestacao.Negativo)));

            if (gestacaoEncerrada)
            {
                continue;
            }

            var diasRestantes = ultimoComPrevisao.DataPrevistaParto!.Value.DayNumber - hoje.DayNumber;
            if (diasHorizonte.HasValue && diasRestantes > diasHorizonte.Value)
            {
                continue;
            }

            candidatos.Add(ultimoComPrevisao);
        }

        if (candidatos.Count == 0)
        {
            return [];
        }

        var reprodutorIds = candidatos
            .Where(c => c.AnimalReprodutorId.HasValue)
            .Select(c => c.AnimalReprodutorId!.Value)
            .Distinct()
            .ToArray();

        Dictionary<Guid, string> nomesReprodutores = [];
        if (reprodutorIds.Length > 0)
        {
            var reprodutoresResult = await animaisModuleApi.ListarResumosAnimaisAsync(reprodutorIds, cancellationToken);
            if (reprodutoresResult.IsSuccess)
            {
                nomesReprodutores = reprodutoresResult.Value.ToDictionary(a => a.Id, a => a.Nome);
            }
        }

        return candidatos
            .Select(e =>
            {
                var femea = animaisPorId[e.AnimalFemeaId];
                var dataPrevista = e.DataPrevistaParto!.Value;
                var nomeReprodutor = e.AnimalReprodutorId.HasValue
                    ? nomesReprodutores.GetValueOrDefault(e.AnimalReprodutorId.Value) ?? e.NomeSemenOuReprodutorExterno
                    : e.NomeSemenOuReprodutorExterno;

                return new PartoPrevistoDto(
                    EventoId: e.Id,
                    AnimalFemeaId: femea.Id,
                    NomeFemea: femea.Nome,
                    Especie: femea.Especie,
                    Raca: femea.Raca,
                    TipoEventoOrigem: e.Tipo,
                    DataEventoOrigem: e.DataEvento,
                    DataPrevistaParto: dataPrevista,
                    DiasParaParto: dataPrevista.DayNumber - hoje.DayNumber,
                    NomeReprodutor: nomeReprodutor);
            })
            .OrderBy(p => p.DataPrevistaParto)
            .ThenBy(p => p.NomeFemea, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<Result<AnimalResumoDto>> ValidarAcessoAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        bool requerEdicao,
        CancellationToken cancellationToken)
    {
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AnimalResumoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;

        if (role == VetAppRoles.Proprietario)
        {
            if (animal.ProprietarioId != usuarioId)
            {
                return Result.Failure<AnimalResumoDto>(Error.Forbidden(
                    "Reproducao.AcessoNegado",
                    "Você não possui permissão para acessar os registros reprodutivos deste animal."));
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
                return Result.Failure<AnimalResumoDto>(acessoResult.Error);
            }

            if (!acessoResult.Value)
            {
                return Result.Failure<AnimalResumoDto>(Error.Forbidden(
                    requerEdicao ? "Reproducao.PermissaoEdicaoNegada" : "Reproducao.AcessoNegado",
                    requerEdicao
                        ? "Somente o proprietário ou um veterinário com permissão de edição total pode registrar eventos reprodutivos."
                        : "Você não possui autorização ativa para consultar este animal."));
            }

            return Result.Success(animal);
        }

        return Result.Failure<AnimalResumoDto>(Error.Forbidden(
            "Reproducao.PerfilNaoAutorizado",
            "Perfil sem permissão para acessar o módulo de Reprodução."));
    }

    private static EventoReprodutivoDto MapearDto(EventoReprodutivo entity, string? nomeReprodutorCadastrado) =>
        new(
            entity.Id,
            entity.AnimalFemeaId,
            entity.AnimalReprodutorId,
            nomeReprodutorCadastrado ?? entity.NomeSemenOuReprodutorExterno,
            entity.NomeSemenOuReprodutorExterno,
            entity.Tipo,
            entity.DataEvento,
            entity.MetodoDiagnostico,
            entity.ResultadoGestacao,
            entity.DataPrevistaParto,
            entity.AnimalCriaId,
            entity.Observacoes,
            entity.RegistradoPorUserId,
            entity.DataCriacaoUtc);

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
