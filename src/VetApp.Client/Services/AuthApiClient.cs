using System.Net.Http.Json;
using System.Text.Json;
using VetApp.Client.Auth;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints de autenticação e perfil (<c>/api/v1/auth</c>) da <c>VetApp.Api</c>.
/// </summary>
public sealed class AuthApiClient
{
    private readonly HttpClient _httpClient;
    private readonly JwtAuthenticationStateProvider _authStateProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AuthApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP configurado com o endereço base da API e <see cref="AuthorizationMessageHandler"/>.</param>
    /// <param name="authStateProvider">Provedor de estado de autenticação JWT no Blazor.</param>
    public AuthApiClient(HttpClient httpClient, JwtAuthenticationStateProvider authStateProvider)
    {
        _httpClient = httpClient;
        _authStateProvider = authStateProvider;
    }

    /// <summary>
    /// Envia o cadastro de um novo proprietário e, em caso de sucesso, autentica automaticamente a sessão local.
    /// </summary>
    /// <param name="request">Dados de cadastro do proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os dados da autenticação.</returns>
    public async Task<Result<AuthResponseDto>> RegistrarProprietarioAsync(
        RegistrarProprietarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/auth/registrar-proprietario", request, cancellationToken);
        return await ProcessarAuthResponseAsync(response, cancellationToken);
    }

    /// <summary>
    /// Envia o cadastro de um novo médico veterinário e, em caso de sucesso, autentica automaticamente a sessão local.
    /// </summary>
    /// <param name="request">Dados de cadastro do veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os dados da autenticação.</returns>
    public async Task<Result<AuthResponseDto>> RegistrarVeterinarioAsync(
        RegistrarVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/auth/registrar-veterinario", request, cancellationToken);
        return await ProcessarAuthResponseAsync(response, cancellationToken);
    }

    /// <summary>
    /// Realiza login com e-mail e senha e persiste o token JWT no <c>LocalStorage</c>.
    /// </summary>
    /// <param name="request">Credenciais do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os dados da autenticação.</returns>
    public async Task<Result<AuthResponseDto>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/auth/login", request, cancellationToken);
        return await ProcessarAuthResponseAsync(response, cancellationToken);
    }

    /// <summary>
    /// Consulta o perfil completo do usuário autenticado via <c>GET /api/v1/auth/me</c>.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> contendo <see cref="UsuarioMeDto"/>.</returns>
    public async Task<Result<UsuarioMeDto>> ObterPerfilAtualAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/auth/me", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<UsuarioMeDto>(await LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<UsuarioMeDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<UsuarioMeDto>(Error.Failure("Auth.RespostaVazia", "Não foi possível ler os dados do perfil."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Encerra a sessão local removendo o token JWT do <c>LocalStorage</c>.
    /// </summary>
    public Task LogoutAsync() => _authStateProvider.MarcarUsuarioDesconectadoAsync();

    private async Task<Result<AuthResponseDto>> ProcessarAuthResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AuthResponseDto>(await LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AuthResponseDto>(cancellationToken: cancellationToken);
        if (dto is null || string.IsNullOrWhiteSpace(dto.AccessToken))
        {
            return Result.Failure<AuthResponseDto>(Error.Failure("Auth.RespostaInvalida", "Resposta de autenticação inválida."));
        }

        await _authStateProvider.MarcarUsuarioAutenticadoAsync(dto.AccessToken);
        return Result.Success(dto);
    }

    private static async Task<Error> LerErroHttpAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(json))
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var detail = root.TryGetProperty("detail", out var detailProp) ? detailProp.GetString() : null;
                var code = root.TryGetProperty("errorCode", out var codeProp) ? codeProp.GetString() : null;
                var typeStr = root.TryGetProperty("errorType", out var typeProp) ? typeProp.GetString() : null;

                var errorType = Enum.TryParse<ErrorType>(typeStr, out var parsed)
                    ? parsed
                    : ErrorType.Failure;

                return new Error(
                    code ?? $"Http.{(int)response.StatusCode}",
                    detail ?? "Não foi possível concluir a solicitação.",
                    errorType);
            }
        }
        catch (JsonException)
        {
            // Fallback para erro HTTP genérico quando o corpo não é ProblemDetails JSON.
        }

        return Error.Failure($"Http.{(int)response.StatusCode}", "Erro ao comunicar com a API do VetApp.");
    }
}
