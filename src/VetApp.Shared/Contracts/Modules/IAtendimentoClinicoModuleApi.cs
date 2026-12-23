using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>AtendimentoClinico</c> exposto via DI padrão do .NET para consultas em lote por outros módulos
/// sem expor entidades internas ou o <c>AtendimentoClinicoDbContext</c>.
/// </summary>
public interface IAtendimentoClinicoModuleApi
{
    /// <summary>
    /// Obtém em lote a data e hora UTC do último atendimento clínico registrado para cada animal informado.
    /// </summary>
    /// <param name="animalIds">Coleção de identificadores únicos de animais.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo dicionário indexado por <c>AnimalId</c> com a data UTC do último atendimento.</returns>
    Task<Result<IReadOnlyDictionary<Guid, DateTime>>> ObterUltimosAtendimentosPorAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default);
}
