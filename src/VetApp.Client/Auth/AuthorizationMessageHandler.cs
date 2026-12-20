using System.Net.Http.Headers;
using VetApp.Client.Services;
using VetApp.Shared.Auth;

namespace VetApp.Client.Auth;

/// <summary>
/// Interceptor HTTP (<see cref="DelegatingHandler"/>) que anexa automaticamente o cabeçalho
/// <c>Authorization: Bearer {token}</c> em todas as requisições enviadas para a <c>VetApp.Api</c>.
/// </summary>
public sealed class AuthorizationMessageHandler : DelegatingHandler
{
    private readonly ILocalStorageService _localStorage;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AuthorizationMessageHandler"/>.
    /// </summary>
    /// <param name="localStorage">Serviço de leitura do token JWT no <c>LocalStorage</c>.</param>
    public AuthorizationMessageHandler(ILocalStorageService localStorage)
    {
        _localStorage = localStorage;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await _localStorage.GetItemAsync(JwtAuthenticationStateProvider.TokenStorageKey, cancellationToken);
        if (!string.IsNullOrWhiteSpace(token) &&
            JwtPayloadParser.TryParseClaims(token, DateTimeOffset.UtcNow, out _))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
