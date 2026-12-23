namespace VetApp.Modules.Agenda.Data.Entities;

/// <summary>
/// Armazena de forma criptografada (AES-256-GCM) as credenciais OAuth 2.0 do usuário para sincronização com o Google Calendar.
/// </summary>
public sealed class IntegracaoGoogleCalendar
{
    /// <summary>
    /// Identificador do usuário titular da integração (chave primária 1:1).
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Access token OAuth 2.0 criptografado em Base64.
    /// </summary>
    public string AccessTokenCriptografado { get; set; } = string.Empty;

    /// <summary>
    /// Refresh token OAuth 2.0 criptografado em Base64.
    /// </summary>
    public string RefreshTokenCriptografado { get; set; } = string.Empty;

    /// <summary>
    /// Data e hora UTC de expiração do access token atual.
    /// </summary>
    public DateTimeOffset ExpiraEmUtc { get; set; }

    /// <summary>
    /// Identificador do calendário alvo no Google Calendar (padrão <c>primary</c>).
    /// </summary>
    public string CalendarId { get; set; } = "primary";

    /// <summary>
    /// Indica se a sincronização automática de agendamentos está ativa.
    /// </summary>
    public bool SincronizacaoAtiva { get; set; } = true;

    /// <summary>
    /// Data e hora UTC da última atualização dos tokens.
    /// </summary>
    public DateTimeOffset DataAtualizacaoUtc { get; set; }
}
