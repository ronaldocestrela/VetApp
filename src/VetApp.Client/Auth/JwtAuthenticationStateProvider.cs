using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using VetApp.Client.Services;
using VetApp.Shared.Auth;

namespace VetApp.Client.Auth;

/// <summary>
/// Provedor de estado de autenticação do Blazor WebAssembly baseado em token JWT persistido no <c>LocalStorage</c>.
/// </summary>
public sealed class JwtAuthenticationStateProvider : AuthenticationStateProvider
{
    /// <summary>
    /// Chave utilizada para persistir o token JWT no <c>localStorage</c> do navegador.
    /// </summary>
    public const string TokenStorageKey = "vetapp.auth.jwt";

    private static readonly AuthenticationState AnonymousState =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly ILocalStorageService _localStorage;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="JwtAuthenticationStateProvider"/>.
    /// </summary>
    /// <param name="localStorage">Serviço de acesso ao <c>localStorage</c>.</param>
    public JwtAuthenticationStateProvider(ILocalStorageService localStorage)
    {
        _localStorage = localStorage;
    }

    /// <inheritdoc />
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await _localStorage.GetItemAsync(TokenStorageKey);
        if (!JwtPayloadParser.TryParseClaims(token, DateTimeOffset.UtcNow, out var claims))
        {
            // Limpa tokens expirados ou corrompidos para evitar requisições com credencial inválida.
            if (!string.IsNullOrWhiteSpace(token))
            {
                await _localStorage.RemoveItemAsync(TokenStorageKey);
            }

            return AnonymousState;
        }

        var identity = new ClaimsIdentity(claims, authenticationType: "jwt", nameType: ClaimTypes.Name, roleType: ClaimTypes.Role);
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    /// <summary>
    /// Persiste o token JWT no <c>LocalStorage</c> e notifica todos os componentes Blazor sobre o novo usuário autenticado.
    /// </summary>
    /// <param name="jwtToken">Token JWT retornado pela API.</param>
    public async Task MarcarUsuarioAutenticadoAsync(string jwtToken)
    {
        await _localStorage.SetItemAsync(TokenStorageKey, jwtToken);

        if (JwtPayloadParser.TryParseClaims(jwtToken, DateTimeOffset.UtcNow, out var claims))
        {
            var identity = new ClaimsIdentity(claims, authenticationType: "jwt", nameType: ClaimTypes.Name, roleType: ClaimTypes.Role);
            NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity))));
            return;
        }

        NotifyAuthenticationStateChanged(Task.FromResult(AnonymousState));
    }

    /// <summary>
    /// Remove o token JWT do <c>LocalStorage</c> e notifica o Blazor que a sessão foi encerrada.
    /// </summary>
    public async Task MarcarUsuarioDesconectadoAsync()
    {
        await _localStorage.RemoveItemAsync(TokenStorageKey);
        NotifyAuthenticationStateChanged(Task.FromResult(AnonymousState));
    }
}
