using System.Net.Http.Json;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>AtendimentoClinico</c> (<c>/api/v1/atendimentos</c>).
/// </summary>
public sealed class AtendimentoClinicoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AtendimentoClinicoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public AtendimentoClinicoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Envia uma nova Ficha de Atendimento Clínico de Grandes Animais para a API.
    /// </summary>
    /// <param name="request">Dados completos da ficha clínica.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AtendimentoClinicoDetalheDto"/> criado.</returns>
    public async Task<Result<AtendimentoClinicoDetalheDto>> CriarAsync(
        CriarAtendimentoClinicoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/atendimentos", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AtendimentoClinicoDetalheDto>(Error.Failure("AtendimentoClinico.RespostaVazia", "Resposta inválida ao salvar atendimento clínico."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Lista o histórico cronológico de atendimentos clínicos de um animal (mais recente primeiro).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AtendimentoClinicoResumoDto"/>.</returns>
    public async Task<Result<IReadOnlyList<AtendimentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/atendimentos/animal/{animalId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AtendimentoClinicoResumoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AtendimentoClinicoResumoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<AtendimentoClinicoResumoDto>>(lista);
    }

    /// <summary>
    /// Obtém os detalhes completos de uma ficha de atendimento clínico pelo seu identificador.
    /// </summary>
    /// <param name="id">Identificador único do atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AtendimentoClinicoDetalheDto"/>.</returns>
    public async Task<Result<AtendimentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/atendimentos/{id}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AtendimentoClinicoDetalheDto>(Error.Failure("AtendimentoClinico.RespostaVazia", "Resposta inválida ao carregar detalhes do atendimento."))
            : Result.Success(dto);
    }
}
