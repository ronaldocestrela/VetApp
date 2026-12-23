using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Resumo consolidado das pendências sanitárias (vacinas e vermífugos) de um animal.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="TotalVencidas">Quantidade de aplicações cuja próxima dose já venceu.</param>
/// <param name="TotalProximasDoVencimento">Quantidade de aplicações cuja próxima dose vence dentro da janela de alerta (30 dias).</param>
public sealed record ResumoSanitarioAnimalDto(
    Guid AnimalId,
    int TotalVencidas,
    int TotalProximasDoVencimento)
{
    /// <summary>
    /// Quantidade total de pendências sanitárias (vencidas somadas às próximas do vencimento).
    /// </summary>
    public int TotalPendencias => TotalVencidas + TotalProximasDoVencimento;
}

/// <summary>
/// Contrato público do módulo <c>Vacinacao</c> exposto via DI padrão do .NET para consultas em lote por outros módulos
/// sem expor entidades internas ou o <c>VacinacaoDbContext</c>.
/// </summary>
public interface IVacinacaoModuleApi
{
    /// <summary>
    /// Obtém em lote o resumo de pendências sanitárias (doses vencidas e próximas do vencimento) dos animais informados.
    /// </summary>
    /// <param name="animalIds">Coleção de identificadores únicos de animais.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo dicionário indexado por <c>AnimalId</c> com o resumo sanitário de cada animal que possua registros pendentes.</returns>
    Task<Result<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>> ObterResumosSanitariosAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os períodos de carência (abate/carne e ordenha/leite) atualmente vigentes para o animal informado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="CarenciaAtivaDto"/> vigentes ordenadas pela maior data de liberação.</returns>
    Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém em lote o resumo de carências vigentes dos animais informados.
    /// </summary>
    /// <param name="animalIds">Coleção de identificadores únicos de animais.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo dicionário indexado por <c>AnimalId</c> apenas para animais com carência ativa.</returns>
    Task<Result<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>> ObterResumosCarenciasAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra atomicamente uma aplicação sanitária (vacina, vermífugo ou carrapaticida) para múltiplos animais
    /// em uma única transação, calculando carências e datas de liberação para cada animal.
    /// </summary>
    /// <param name="animalIds">Coleção de identificadores de animais previamente autorizados pelo módulo chamador.</param>
    /// <param name="registradoPorUserId">Identificador do usuário (proprietário ou veterinário) que executou a aplicação.</param>
    /// <param name="request">Dados da aplicação sanitária a replicar para cada animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo os registros criados ou erro de validação.</returns>
    Task<Result<IReadOnlyList<RegistroVacinaDto>>> RegistrarEmLoteAsync(
        IReadOnlyCollection<Guid> animalIds,
        Guid registradoPorUserId,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista as vacinas vigentes (não vencidas) registradas para o animal informado, para composição do resumo de GTA.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de vacinas vigentes ordenadas por data de aplicação decrescente.</returns>
    Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarVacinasVigentesAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);
}
