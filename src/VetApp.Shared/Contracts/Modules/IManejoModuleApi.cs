using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>Manejo</c> exposto via DI padrão do .NET para consulta por outros módulos
/// (como <c>Financeiro</c>) sem expor o <c>ManejoDbContext</c> ou entidades internas.
/// </summary>
public interface IManejoModuleApi
{
    /// <summary>
    /// Lista os identificadores de todos os animais atualmente ativos (<c>DataSaidaUtc == null</c>) no lote informado.
    /// </summary>
    /// <param name="loteId">Identificador único do lote.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de identificadores de animais ativos ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAtivosDoLoteAsync(
        Guid loteId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta quantos animais estão atualmente ativos (<c>DataSaidaUtc == null</c>) no lote informado.
    /// </summary>
    /// <param name="loteId">Identificador único do lote.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o total de cabeças ativas ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<int>> ContarAnimaisAtivosDoLoteAsync(
        Guid loteId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os identificadores dos lotes ativos em que o animal informado está atualmente alocado (<c>DataSaidaUtc == null</c>).
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo a lista de identificadores de lotes ativos.</returns>
    Task<Result<IReadOnlyList<Guid>>> ListarLotesAtivosDoAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);
}
