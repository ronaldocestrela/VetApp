using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Vacinacao.Services;

/// <summary>
/// Serviço de aplicação responsável pelo cartão de vacinação e vermifugação dos animais.
/// </summary>
public interface IVacinacaoService
{
    /// <summary>
    /// Registra uma nova aplicação de vacina ou vermífugo para um animal autorizado.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="request">Dados da aplicação sanitária.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> criado.</returns>
    Task<Result<RegistroVacinaDto>> RegistrarAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista o histórico de vacinação e vermifugação de um animal ordenado por <c>DataAplicacao</c> decrescente.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="RegistroVacinaDto"/>.</returns>
    Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza um registro de vacina ou vermífugo existente (permitido ao proprietário dono do animal ou ao autor do lançamento).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="request">Novos dados do registro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> atualizado.</returns>
    Task<Result<RegistroVacinaDto>> AtualizarAsync(
        Guid animalId,
        Guid registroId,
        Guid usuarioId,
        string role,
        AtualizarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclui um registro de vacina ou vermífugo existente (permitido ao proprietário dono do animal ou ao autor do lançamento).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha tipada.</returns>
    Task<Result> ExcluirAsync(
        Guid animalId,
        Guid registroId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);
}
