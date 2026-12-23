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

    /// <summary>
    /// Obtém os metadados essenciais de um atendimento clínico para validação de existência e posse por outros módulos.
    /// </summary>
    /// <param name="atendimentoId">Identificador único do atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AtendimentoResumoModuloDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<AtendimentoResumoModuloDto>> ObterResumoAtendimentoAsync(
        Guid atendimentoId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Projeção enxuta de um atendimento clínico exposta pelo módulo <c>AtendimentoClinico</c> para consumo por outros módulos via DI.
/// </summary>
/// <param name="Id">Identificador único do atendimento clínico.</param>
/// <param name="AnimalId">Identificador do animal atendido.</param>
/// <param name="VeterinarioId">Identificador do médico veterinário responsável pelo atendimento.</param>
public sealed record AtendimentoResumoModuloDto(
    Guid Id,
    Guid AnimalId,
    Guid VeterinarioId);
