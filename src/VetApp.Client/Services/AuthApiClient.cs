using System.Net.Http.Headers;
using System.Net.Http.Json;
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
            return Result.Failure<UsuarioMeDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<UsuarioMeDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<UsuarioMeDto>(Error.Failure("Auth.RespostaVazia", "Não foi possível ler os dados do perfil."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Envia (ou substitui) a assinatura visual PNG do médico veterinário autenticado.
    /// </summary>
    /// <param name="pngBytes">Bytes da imagem PNG.</param>
    /// <param name="nomeArquivo">Nome sugerido do arquivo (padrão: <c>assinatura.png</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o estado atualizado da assinatura.</returns>
    public async Task<Result<VeterinarioAssinaturaStatusDto>> SalvarAssinaturaVeterinarioAsync(
        byte[] pngBytes,
        string nomeArquivo = "assinatura.png",
        CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(pngBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(fileContent, "arquivo", nomeArquivo);

        var response = await _httpClient.PutAsync("api/v1/auth/veterinario/assinatura", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<VeterinarioAssinaturaStatusDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<VeterinarioAssinaturaStatusDto>(Error.Failure("Auth.RespostaVazia", "Não foi possível ler a confirmação da assinatura."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Baixa os bytes PNG da assinatura visual do médico veterinário para pré-visualização autenticada.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os bytes PNG ou <see cref="ErrorType.NotFound"/>.</returns>
    public async Task<Result<byte[]>> ObterAssinaturaVeterinarioAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/auth/veterinario/assinatura", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<byte[]>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return Result.Success(bytes);
    }

    /// <summary>
    /// Remove a assinatura visual cadastrada do médico veterinário autenticado.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> RemoverAssinaturaVeterinarioAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync("api/v1/auth/veterinario/assinatura", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <summary>
    /// Cadastra ou atualiza os dados de recebimento via Pix do médico veterinário autenticado.
    /// </summary>
    /// <param name="request">Chave Pix, beneficiário e cidade opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o perfil veterinário atualizado.</returns>
    public async Task<Result<VeterinarioPerfilDto>> AtualizarDadosPixVeterinarioAsync(
        AtualizarDadosPixVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync("api/v1/auth/veterinario/pix", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<VeterinarioPerfilDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<VeterinarioPerfilDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<VeterinarioPerfilDto>(Error.Failure("Auth.RespostaVazia", "Não foi possível ler os dados Pix atualizados."))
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
            return Result.Failure<AuthResponseDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AuthResponseDto>(cancellationToken: cancellationToken);
        if (dto is null || string.IsNullOrWhiteSpace(dto.AccessToken))
        {
            return Result.Failure<AuthResponseDto>(Error.Failure("Auth.RespostaInvalida", "Resposta de autenticação inválida."));
        }

        await _authStateProvider.MarcarUsuarioAutenticadoAsync(dto.AccessToken);
        return Result.Success(dto);
    }
}
