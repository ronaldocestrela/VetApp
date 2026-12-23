namespace VetApp.Modules.Agenda.Configuration;

/// <summary>
/// Configurações opcionais para integração OAuth 2.0 com o Google Calendar, carregadas exclusivamente do <c>.env</c>.
/// </summary>
/// <param name="ClientId">Client ID OAuth 2.0 do Google Cloud Console.</param>
/// <param name="ClientSecret">Client Secret OAuth 2.0 do Google Cloud Console.</param>
/// <param name="RedirectUri">URI de callback registrada para receber o código OAuth.</param>
/// <param name="TokenEncryptionKey">Chave secreta (mínimo 32 bytes UTF-8) usada na criptografia AES-256-GCM dos tokens em repouso.</param>
public sealed record GoogleCalendarSettings(
    string? ClientId,
    string? ClientSecret,
    string? RedirectUri,
    string? TokenEncryptionKey)
{
    /// <summary>
    /// Indica se todas as credenciais necessárias para o fluxo OAuth 2.0 com o Google Calendar estão configuradas.
    /// </summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientSecret)
        && !string.IsNullOrWhiteSpace(RedirectUri)
        && !string.IsNullOrWhiteSpace(TokenEncryptionKey);
}
