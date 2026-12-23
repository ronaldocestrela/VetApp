using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Contrato de serviços de aplicação do módulo <c>Agenda</c> (visitas/retornos, exportação <c>.ics</c> e Google Calendar OAuth 2.0).
/// </summary>
public interface IAgendaService
{
    /// <summary>
    /// Cria um novo agendamento de visita ou retorno para o médico veterinário autenticado e sincroniza com o Google Calendar se conectado.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="request">Dados do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento criado (incluindo aviso não bloqueante caso a sync externa falhe).</returns>
    Task<Result<AgendamentoVisitaDto>> CriarVisitaAsync(
        Guid veterinarioId,
        CriarAgendamentoVisitaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os agendamentos do usuário autenticado (veterinário ou proprietário) no intervalo especificado.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="isVeterinario">Indica se o usuário possui perfil veterinário.</param>
    /// <param name="inicioUtc">Início opcional do filtro de janela temporal (UTC).</param>
    /// <param name="fimUtc">Fim opcional do filtro de janela temporal (UTC).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de visitas.</returns>
    Task<Result<IReadOnlyList<AgendamentoVisitaDto>>> ListarVisitasAsync(
        Guid userId,
        bool isVeterinario,
        DateTime? inicioUtc = null,
        DateTime? fimUtc = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes de um agendamento específico respeitando o isolamento entre veterinário e proprietário.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="isVeterinario">Indica se o usuário possui perfil veterinário.</param>
    /// <param name="visitaId">Identificador único do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento ou erro de autorização/não encontrado.</returns>
    Task<Result<AgendamentoVisitaDto>> ObterVisitaPorIdAsync(
        Guid userId,
        bool isVeterinario,
        Guid visitaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza dados e horário de uma visita agendada pelo médico veterinário titular.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="visitaId">Identificador único do agendamento.</param>
    /// <param name="request">Novos dados do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento atualizado.</returns>
    Task<Result<AgendamentoVisitaDto>> AtualizarVisitaAsync(
        Guid veterinarioId,
        Guid visitaId,
        AtualizarAgendamentoVisitaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Altera o status de uma visita (veterinário pode aplicar qualquer status; proprietário pode confirmar ou cancelar).
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="isVeterinario">Indica se o usuário possui perfil veterinário.</param>
    /// <param name="visitaId">Identificador único do agendamento.</param>
    /// <param name="novoStatus">Novo status desejado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento atualizado.</returns>
    Task<Result<AgendamentoVisitaDto>> AtualizarStatusVisitaAsync(
        Guid userId,
        bool isVeterinario,
        Guid visitaId,
        StatusVisita novoStatus,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove uma visita agendada pelo médico veterinário titular e exclui o evento no Google Calendar se sincronizado.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="visitaId">Identificador único do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    Task<Result> ExcluirVisitaAsync(
        Guid veterinarioId,
        Guid visitaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera o arquivo iCalendar (<c>.ics</c>, RFC 5545) para a visita especificada.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="isVeterinario">Indica se o usuário possui perfil veterinário.</param>
    /// <param name="visitaId">Identificador único do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o conteúdo textual <c>.ics</c> e nome de arquivo sugerido.</returns>
    Task<Result<(string ConteudoIcs, string NomeArquivo)>> ExportarIcsAsync(
        Guid userId,
        bool isVeterinario,
        Guid visitaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tenta sincronizar novamente (manualmente) uma visita com o Google Calendar do médico veterinário.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="visitaId">Identificador único do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento atualizado.</returns>
    Task<Result<AgendamentoVisitaDto>> SincronizarVisitaGoogleAsync(
        Guid veterinarioId,
        Guid visitaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consulta o estado atual da integração com o Google Calendar para o usuário autenticado.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="StatusIntegracaoGoogleDto"/>.</returns>
    Task<Result<StatusIntegracaoGoogleDto>> ObterStatusGoogleAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera a URL de autorização OAuth 2.0 do Google Calendar com parâmetro <c>state</c> assinado via HMAC.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="GoogleConectarResponseDto"/>.</returns>
    Result<GoogleConectarResponseDto> GerarUrlConexaoGoogle(Guid userId);

    /// <summary>
    /// Processa o callback OAuth 2.0 do Google, valida o <c>state</c> assinado e persiste os tokens criptografados.
    /// </summary>
    /// <param name="code">Código de autorização retornado pelo Google.</param>
    /// <param name="state">Estado assinado retornado pelo Google.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o status atualizado da integração.</returns>
    Task<Result<StatusIntegracaoGoogleDto>> ProcessarCallbackGoogleAsync(
        string code,
        string state,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Desconecta a conta do Google Calendar removendo os tokens armazenados do usuário.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso.</returns>
    Task<Result> DesconectarGoogleAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
