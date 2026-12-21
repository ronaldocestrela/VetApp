using System.Net.Http.Json;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Animais</c> (<c>/api/v1/animais</c>).
/// </summary>
public sealed class AnimaisApiClient : IAnimaisApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AnimaisApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public AnimaisApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Lista os animais ativos do proprietário autenticado com filtros opcionais de espécie e busca por nome.
    /// </summary>
    /// <param name="especie">Filtro opcional por espécie.</param>
    /// <param name="busca">Filtro opcional por nome.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AnimalDto"/>.</returns>
    public async Task<Result<IReadOnlyList<AnimalDto>>> ListarAsync(
        EspecieAnimal? especie = null,
        string? busca = null,
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>();
        if (especie.HasValue)
        {
            queryParams.Add($"especie={especie.Value}");
        }

        if (!string.IsNullOrWhiteSpace(busca))
        {
            queryParams.Add($"busca={Uri.EscapeDataString(busca.Trim())}");
        }

        var url = queryParams.Count > 0
            ? $"api/v1/animais?{string.Join('&', queryParams)}"
            : "api/v1/animais";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AnimalDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AnimalDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<AnimalDto>>(lista);
    }

    /// <summary>
    /// Obtém os detalhes de um animal pelo seu identificador.
    /// </summary>
    /// <param name="id">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> contendo <see cref="AnimalDto"/>.</returns>
    public async Task<Result<AnimalDto>> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{id}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Não foi possível ler os dados do animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Cadastra um novo animal para o proprietário autenticado.
    /// </summary>
    /// <param name="request">Dados do novo animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> criado.</returns>
    public async Task<Result<AnimalDto>> CriarAsync(
        CriarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/animais", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao cadastrar animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Atualiza os dados cadastrais de um animal existente.
    /// </summary>
    /// <param name="id">Identificador do animal.</param>
    /// <param name="request">Novos dados do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> atualizado.</returns>
    public async Task<Result<AnimalDto>> AtualizarAsync(
        Guid id,
        AtualizarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/animais/{id}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao atualizar animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Inativa logicamente (soft delete) um animal do proprietário ou do veterinário autor enquanto pendente.
    /// </summary>
    /// <param name="id">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> InativarAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{id}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> CriarPeloVeterinarioAsync(
        CriarAnimalPeloVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/v1/animais/veterinario", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
            return dto is null
                ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao cadastrar animal."))
                : Result.Success(dto);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<AnimalDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com a internet no momento."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("api/v1/animais/proprietarios-pendentes", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<ProprietarioPendenteDto>>(
                    await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var lista = await response.Content.ReadFromJsonAsync<List<ProprietarioPendenteDto>>(cancellationToken: cancellationToken) ?? [];
            return Result.Success<IReadOnlyList<ProprietarioPendenteDto>>(lista);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<ProprietarioPendenteDto>>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com a internet no momento."));
        }
    }
}
