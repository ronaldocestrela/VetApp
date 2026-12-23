using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Tokens retornados pelo endpoint OAuth 2.0 do Google após troca de código ou renovação.
/// </summary>
/// <param name="AccessToken">Token de acesso Bearer para a Google Calendar API.</param>
/// <param name="RefreshToken">Token de renovação opcional (retornado no consentimento inicial).</param>
/// <param name="ExpiraEmUtc">Instante UTC de expiração do access token.</param>
public sealed record GoogleOAuthTokens(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset ExpiraEmUtc);

/// <summary>
/// Payload de evento enviado à Google Calendar API v3.
/// </summary>
/// <param name="Titulo">Título (<c>summary</c>) do evento.</param>
/// <param name="Descricao">Descrição detalhada do evento.</param>
/// <param name="Local">Endereço/local da propriedade.</param>
/// <param name="InicioUtc">Data/hora UTC de início.</param>
/// <param name="FimUtc">Data/hora UTC de término.</param>
public sealed record GoogleCalendarEventPayload(
    string Titulo,
    string? Descricao,
    string? Local,
    DateTime InicioUtc,
    DateTime FimUtc);

/// <summary>
/// Contrato de comunicação HTTP com os endpoints OAuth 2.0 e Google Calendar API v3.
/// </summary>
public interface IGoogleCalendarClient
{
    /// <summary>
    /// Gera a URL de autorização OAuth 2.0 do Google com o <paramref name="state"/> assinado.
    /// </summary>
    /// <param name="state">Parâmetro <c>state</c> anti-CSRF contendo o contexto do usuário.</param>
    /// <returns><see cref="Result{T}"/> com a URL completa de consentimento ou erro caso não configurado.</returns>
    Result<string> ConstruirUrlAutorizacao(string state);

    /// <summary>
    /// Troca o código OAuth recebido no callback por tokens de acesso e renovação.
    /// </summary>
    /// <param name="code">Código de autorização devolvido pelo Google.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com os tokens obtidos.</returns>
    Task<Result<GoogleOAuthTokens>> TrocarCodigoPorTokensAsync(
        string code,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renova o access token expirado utilizando o refresh token armazenado.
    /// </summary>
    /// <param name="refreshToken">Refresh token OAuth 2.0.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o novo access token.</returns>
    Task<Result<GoogleOAuthTokens>> RenovarAccessTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria ou atualiza um evento no Google Calendar do usuário.
    /// </summary>
    /// <param name="accessToken">Access token válido.</param>
    /// <param name="calendarId">Identificador do calendário (ex.: <c>primary</c>).</param>
    /// <param name="googleEventIdExistente">ID de evento existente para atualização, ou <see langword="null"/> para criação.</param>
    /// <param name="evento">Dados do evento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o identificador do evento no Google Calendar.</returns>
    Task<Result<string>> CriarOuAtualizarEventoAsync(
        string accessToken,
        string calendarId,
        string? googleEventIdExistente,
        GoogleCalendarEventPayload evento,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um evento previamente sincronizado no Google Calendar.
    /// </summary>
    /// <param name="accessToken">Access token válido.</param>
    /// <param name="calendarId">Identificador do calendário.</param>
    /// <param name="googleEventId">Identificador do evento no Google Calendar.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    Task<Result> ExcluirEventoAsync(
        string accessToken,
        string calendarId,
        string googleEventId,
        CancellationToken cancellationToken = default);
}
