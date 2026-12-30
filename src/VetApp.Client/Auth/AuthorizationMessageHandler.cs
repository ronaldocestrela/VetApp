using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components;
using VetApp.Client.Services;
using VetApp.Shared.Auth;

namespace VetApp.Client.Auth;

/// <summary>
/// Interceptor HTTP (<see cref="DelegatingHandler"/>) que anexa automaticamente o cabeçalho
/// <c>Authorization: Bearer {token}</c> em todas as requisições enviadas para a <c>VetApp.Api</c>
/// e redireciona graciosamente para <c>/plano-expirado</c> quando a API retorna HTTP <c>402 Payment Required</c>.
/// </summary>
public sealed class AuthorizationMessageHandler : DelegatingHandler
{
    private readonly ILocalStorageService _localStorage;
    private readonly NavigationManager? _navigationManager;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AuthorizationMessageHandler"/>.
    /// </summary>
    /// <param name="localStorage">Serviço de leitura do token JWT no <c>LocalStorage</c>.</param>
    /// <param name="navigationManager">Navegador opcional do Blazor para redirecionamento em caso de trial expirado.</param>
    public AuthorizationMessageHandler(
        ILocalStorageService localStorage,
        NavigationManager? navigationManager = null)
    {
        _localStorage = localStorage;
        _navigationManager = navigationManager;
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

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.PaymentRequired && _navigationManager is not null)
        {
            var currentUri = _navigationManager.Uri;
            if (!currentUri.Contains("/plano-expirado", StringComparison.OrdinalIgnoreCase))
            {
                _navigationManager.NavigateTo("/plano-expirado");
            }
        }

        return response;
    }
}
