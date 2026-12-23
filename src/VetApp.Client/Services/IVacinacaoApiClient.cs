using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato do cliente HTTP de vacinação e vermifugação consumido pela UI e pela fila de sincronização offline.
/// </summary>
public interface IVacinacaoApiClient
{
    /// <summary>
    /// Lista o cartão de vacinação e vermifugação do animal ordenado por data de aplicação decrescente.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="RegistroVacinaDto"/>.</returns>
    Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra uma nova aplicação de vacina ou vermífugo para o animal, suportando idempotência via <c>ClientRequestId</c>.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="request">Dados do registro sanitário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> criado ou existente.</returns>
    Task<Result<RegistroVacinaDto>> RegistrarAsync(
        Guid animalId,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza um registro existente de vacina ou vermífugo.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="request">Novos dados do registro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> atualizado.</returns>
    Task<Result<RegistroVacinaDto>> AtualizarAsync(
        Guid animalId,
        Guid registroId,
        AtualizarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um registro de vacina ou vermífugo do cartão sanitário do animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    Task<Result> ExcluirAsync(
        Guid animalId,
        Guid registroId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os princípios ativos antiparasitários do catálogo com fallback automático para o catálogo padrão offline.
    /// </summary>
    /// <param name="termo">Termo opcional para busca parcial.</param>
    /// <param name="grupoQuimico">Filtro opcional por grupo químico.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="PrincipioAtivoCatalogoDto"/>.</returns>
    Task<Result<IReadOnlyList<PrincipioAtivoCatalogoDto>>> ListarPrincipiosAtivosAsync(
        string? termo = null,
        GrupoQuimicoAntiparasitario? grupoQuimico = null,
        CancellationToken cancellationToken = default);
}
