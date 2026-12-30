using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Reproducao.Services;

/// <summary>
/// Serviço de aplicação responsável pelo gerenciamento do ciclo reprodutivo e agenda de partos previstos.
/// </summary>
public interface IReproducaoService
{
    /// <summary>
    /// Registra um novo evento no ciclo reprodutivo da fêmea, calculando automaticamente a previsão de parto
    /// conforme a espécie em coberturas/IA e vinculando filiação quando informado um <c>AnimalCriaId</c> em partos.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="request">Dados do evento reprodutivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="EventoReprodutivoDto"/> criado.</returns>
    Task<Result<EventoReprodutivoDto>> RegistrarEventoAsync(
        Guid usuarioId,
        string role,
        CriarEventoReprodutivoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista a linha do tempo de eventos reprodutivos de uma fêmea autorizada.
    /// </summary>
    /// <param name="animalId">Identificador único da fêmea.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de eventos reprodutivos.</returns>
    Task<Result<IReadOnlyList<EventoReprodutivoDto>>> ListarEventosPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclui um evento reprodutivo após validar permissão de escrita sobre a fêmea.
    /// </summary>
    /// <param name="eventoId">Identificador único do evento.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro tipado.</returns>
    Task<Result> ExcluirEventoAsync(
        Guid eventoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os partos previstos ativos para os animais do proprietário autenticado ou animais autorizados do veterinário.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="diasHorizonte">Horizonte opcional em dias futuros (quando nulo, retorna todas as gestações ativas).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada por data prevista de parto.</returns>
    Task<Result<IReadOnlyList<PartoPrevistoDto>>> ListarPartosPrevistosAsync(
        Guid usuarioId,
        string role,
        int? diasHorizonte = null,
        CancellationToken cancellationToken = default);
}
