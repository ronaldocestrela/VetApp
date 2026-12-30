using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato do cliente HTTP do módulo <c>Reproducao</c> (<c>/api/v1/reproducao</c>).
/// </summary>
public interface IReproducaoApiClient
{
    /// <summary>
    /// Registra um novo evento reprodutivo (Cobertura, IA, Diagnóstico, Parto ou Aborto).
    /// </summary>
    /// <param name="request">Dados do evento reprodutivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="EventoReprodutivoDto"/> criado.</returns>
    Task<Result<EventoReprodutivoDto>> RegistrarEventoAsync(
        CriarEventoReprodutivoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista a linha do tempo reprodutiva de uma fêmea.
    /// </summary>
    /// <param name="animalId">Identificador único da fêmea.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os eventos reprodutivos.</returns>
    Task<Result<IReadOnlyList<EventoReprodutivoDto>>> ListarEventosPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclui um evento reprodutivo.
    /// </summary>
    /// <param name="eventoId">Identificador único do evento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    Task<Result> ExcluirEventoAsync(
        Guid eventoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os partos previstos ativos do rebanho ou pacientes autorizados.
    /// </summary>
    /// <param name="diasHorizonte">Horizonte opcional em dias futuros.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a agenda de partos previstos.</returns>
    Task<Result<IReadOnlyList<PartoPrevistoDto>>> ListarPartosPrevistosAsync(
        int? diasHorizonte = null,
        CancellationToken cancellationToken = default);
}
