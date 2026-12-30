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

    /// <summary>
    /// Obtém o resumo de um lote ativo (incluindo proprietário titular, nome e contagem de cabeças ativas)
    /// para validação de posse e consolidação financeira inter-módulos.
    /// </summary>
    /// <param name="loteId">Identificador único do lote.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="LoteResumoModuloDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<LoteResumoModuloDto>> ObterResumoLoteAsync(
        Guid loteId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Projeção enxuta de um lote exposta pelo módulo <c>Manejo</c> para consumo por outros módulos via DI.
/// </summary>
/// <param name="Id">Identificador único do lote.</param>
/// <param name="ProprietarioId">Identificador do proprietário titular do lote.</param>
/// <param name="Nome">Nome do lote.</param>
/// <param name="Ativo">Indica se o lote está ativo.</param>
/// <param name="TotalAnimaisAtivos">Quantidade atual de animais ativos no lote.</param>
public sealed record LoteResumoModuloDto(
    Guid Id,
    Guid ProprietarioId,
    string Nome,
    bool Ativo,
    int TotalAnimaisAtivos);
