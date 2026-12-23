using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>Reproducao</c> exposto via DI padrão do .NET para consulta por outros módulos
/// sem expor entidades internas ou o <c>ReproducaoDbContext</c>.
/// </summary>
public interface IReproducaoModuleApi
{
    /// <summary>
    /// Lista os partos previstos ativos (ainda não encerrados por parto ou aborto) para a coleção de animais informada.
    /// </summary>
    /// <param name="animalIds">Identificadores das fêmeas a consultar.</param>
    /// <param name="diasHorizonte">Janela futura máxima em dias (opcional; quando nulo, retorna todos os partos previstos ativos).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="PartoPrevistoDto"/>.</returns>
    Task<Result<IReadOnlyList<PartoPrevistoDto>>> ObterPartosPrevistosPorAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        int? diasHorizonte = null,
        CancellationToken cancellationToken = default);
}
