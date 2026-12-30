using VetApp.Modules.Agenda.Services;
using VetApp.Shared.Results;

namespace VetApp.Tests.Integration.Infrastructure;

/// <summary>
/// Implementação em memória e determinística de <see cref="IGoogleCalendarClient"/> para testes de integração
/// sem acesso à rede externa.
/// </summary>
public sealed class InMemoryGoogleCalendarClient : IGoogleCalendarClient
{
    private int _seq;

    /// <inheritdoc />
    public Result<string> ConstruirUrlAutorizacao(string state) =>
        Result.Success($"https://accounts.google.com/o/oauth2/v2/auth?state={Uri.EscapeDataString(state)}");

    /// <inheritdoc />
    public Task<Result<GoogleOAuthTokens>> TrocarCodigoPorTokensAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success(new GoogleOAuthTokens(
            AccessToken: $"access-token-{code}",
            RefreshToken: $"refresh-token-{code}",
            ExpiraEmUtc: DateTimeOffset.UtcNow.AddHours(1))));

    /// <inheritdoc />
    public Task<Result<GoogleOAuthTokens>> RenovarAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success(new GoogleOAuthTokens(
            AccessToken: $"renewed-{refreshToken}",
            RefreshToken: refreshToken,
            ExpiraEmUtc: DateTimeOffset.UtcNow.AddHours(1))));

    /// <inheritdoc />
    public Task<Result<string>> CriarOuAtualizarEventoAsync(
        string accessToken,
        string calendarId,
        string? googleEventIdExistente,
        GoogleCalendarEventPayload evento,
        CancellationToken cancellationToken = default)
    {
        var id = string.IsNullOrWhiteSpace(googleEventIdExistente)
            ? $"gcal-evt-{Interlocked.Increment(ref _seq)}"
            : googleEventIdExistente;
        return Task.FromResult(Result.Success(id));
    }

    /// <inheritdoc />
    public Task<Result> ExcluirEventoAsync(
        string accessToken,
        string calendarId,
        string googleEventId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success());
}
