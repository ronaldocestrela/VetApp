using System.Net.Http.Json;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Acesso</c> (<c>/api/v1/acessos</c>).
/// </summary>
public sealed class AcessoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AcessoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public AcessoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Gera um novo código de acesso temporário (24h) para um animal do proprietário autenticado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="ConviteAcessoDto"/> gerado.</returns>
    public async Task<Result<ConviteAcessoDto>> GerarConviteAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/v1/acessos/convites",
            new GerarConviteAcessoRequest(animalId),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ConviteAcessoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ConviteAcessoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ConviteAcessoDto>(Error.Failure("Acesso.RespostaVazia", "Não foi possível ler o convite gerado."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Resgata um código de acesso para vincular o animal ao médico veterinário autenticado.
    /// </summary>
    /// <param name="codigoAcesso">Código alfanumérico de 8 caracteres.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> criado.</returns>
    public async Task<Result<AcessoVeterinarioDto>> ResgatarConviteAsync(
        string codigoAcesso,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/v1/acessos/resgatar",
            new ResgatarConviteAcessoRequest(codigoAcesso),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AcessoVeterinarioDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AcessoVeterinarioDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AcessoVeterinarioDto>(Error.Failure("Acesso.RespostaVazia", "Resposta inválida ao resgatar código."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Revoga imediatamente a permissão de acesso de um médico veterinário.
    /// </summary>
    /// <param name="acessoId">Identificador único da permissão de acesso.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> RevogarAcessoAsync(
        Guid acessoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/acessos/{acessoId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <summary>
    /// Lista os médicos veterinários com acesso ativo ou revogado para um animal do proprietário.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AcessoVeterinarioDto"/>.</returns>
    public async Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> ListarAcessosPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/acessos/animal/{animalId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AcessoVeterinarioDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<AcessoVeterinarioDto>>(lista);
    }

    /// <summary>
    /// Lista todos os animais ativos para os quais o médico veterinário autenticado possui acesso vigente.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="PacienteAutorizadoDto"/>.</returns>
    public async Task<Result<IReadOnlyList<PacienteAutorizadoDto>>> ListarMeusPacientesAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/acessos/meus-pacientes", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<PacienteAutorizadoDto>>(
                await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<PacienteAutorizadoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<PacienteAutorizadoDto>>(lista);
    }
}
