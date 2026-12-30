using VetApp.Modules.Reproducao.Data;
using VetApp.Modules.Reproducao.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Reproducao.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IReproducaoModuleApi"/> exposto via DI para consumo por outros módulos.
/// </summary>
public sealed class ReproducaoModuleApi : IReproducaoModuleApi
{
    private readonly ReproducaoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ReproducaoModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Reprodução.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo de Animais.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public ReproducaoModuleApi(
        ReproducaoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PartoPrevistoDto>>> ObterPartosPrevistosPorAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        int? diasHorizonte = null,
        CancellationToken cancellationToken = default)
    {
        if (animalIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<PartoPrevistoDto>>([]);
        }

        var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(animalIds, cancellationToken);
        if (animaisResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(animaisResult.Error);
        }

        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var partos = await ReproducaoService.BuscarPartosPrevistosInternoAsync(
            _dbContext,
            _animaisModuleApi,
            animaisResult.Value,
            hoje,
            diasHorizonte,
            cancellationToken);

        return Result.Success(partos);
    }
}
