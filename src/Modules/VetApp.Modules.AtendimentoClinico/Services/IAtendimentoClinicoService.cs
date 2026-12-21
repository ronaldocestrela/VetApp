using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Contrato do serviço de aplicação do módulo <c>AtendimentoClinico</c> para criação e consulta
/// da Ficha de Atendimento Clínico de Grandes Animais.
/// </summary>
public interface IAtendimentoClinicoService
{
    /// <summary>
    /// Registra uma nova ficha de atendimento clínico para um animal previamente autorizado ao veterinário.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário autenticado.</param>
    /// <param name="request">Dados completos da ficha de atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AtendimentoClinicoDetalheDto"/> criado ou erro tipado.</returns>
    Task<Result<AtendimentoClinicoDetalheDto>> CriarAsync(
        Guid veterinarioId,
        CriarAtendimentoClinicoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista o histórico cronológico de atendimentos clínicos de um animal (do mais recente ao mais antigo).
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador único do usuário autenticado (proprietário ou veterinário).</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="AtendimentoClinicoResumoDto"/>.</returns>
    Task<Result<IReadOnlyList<AtendimentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes completos de uma ficha de atendimento clínico pelo seu identificador.
    /// </summary>
    /// <param name="id">Identificador único da ficha de atendimento.</param>
    /// <param name="usuarioId">Identificador único do usuário autenticado (proprietário ou veterinário).</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AtendimentoClinicoDetalheDto"/> ou erro tipado.</returns>
    Task<Result<AtendimentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera o documento PDF formatado de uma ficha de atendimento clínico respeitando as regras de autorização.
    /// </summary>
    /// <param name="id">Identificador único da ficha de atendimento.</param>
    /// <param name="usuarioId">Identificador único do usuário autenticado (proprietário ou veterinário).</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="DocumentoPdfResult"/> ou erro tipado.</returns>
    Task<Result<DocumentoPdfResult>> GerarPdfAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);
}
