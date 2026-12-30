using System.Net.Http.Json;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Reproducao</c> (<c>/api/v1/reproducao</c>).
/// </summary>
public sealed class ReproducaoApiClient : IReproducaoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ReproducaoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public ReproducaoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<Result<EventoReprodutivoDto>> RegistrarEventoAsync(
        CriarEventoReprodutivoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/reproducao/eventos", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<EventoReprodutivoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<EventoReprodutivoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<EventoReprodutivoDto>(Error.Failure("Reproducao.RespostaVazia", "Resposta inválida ao registrar evento reprodutivo."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<EventoReprodutivoDto>>> ListarEventosPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/reproducao/animal/{animalId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<EventoReprodutivoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<EventoReprodutivoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<EventoReprodutivoDto>>(lista);
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirEventoAsync(
        Guid eventoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/reproducao/eventos/{eventoId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PartoPrevistoDto>>> ListarPartosPrevistosAsync(
        int? diasHorizonte = null,
        CancellationToken cancellationToken = default)
    {
        var url = diasHorizonte.HasValue
            ? $"api/v1/reproducao/partos-previstos?dias={diasHorizonte.Value}"
            : "api/v1/reproducao/partos-previstos";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<PartoPrevistoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<PartoPrevistoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<PartoPrevistoDto>>(lista);
    }
}
