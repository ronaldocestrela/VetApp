using System.Net.Http.Json;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Vacinacao</c> (<c>/api/v1/animais/{animalId}/vacinas</c>).
/// </summary>
public sealed class VacinacaoApiClient : IVacinacaoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="VacinacaoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public VacinacaoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Lista o cartão de vacinação e vermifugação do animal ordenado por data de aplicação decrescente.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="RegistroVacinaDto"/>.</returns>
    public async Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/vacinas", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<RegistroVacinaDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<RegistroVacinaDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<RegistroVacinaDto>>(lista);
    }

    /// <summary>
    /// Registra uma nova aplicação de vacina ou vermífugo para o animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="request">Dados do registro sanitário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> criado.</returns>
    public async Task<Result<RegistroVacinaDto>> RegistrarAsync(
        Guid animalId,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/v1/animais/{animalId}/vacinas", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<RegistroVacinaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var dto = await response.Content.ReadFromJsonAsync<RegistroVacinaDto>(cancellationToken: cancellationToken);
            return dto is null
                ? Result.Failure<RegistroVacinaDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao registrar aplicação."))
                : Result.Success(dto);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<RegistroVacinaDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com o servidor. O registro sanitário permanecerá salvo localmente para sincronização posterior."));
        }
    }

    /// <summary>
    /// Atualiza um registro existente de vacina ou vermífugo.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="request">Novos dados do registro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> atualizado.</returns>
    public async Task<Result<RegistroVacinaDto>> AtualizarAsync(
        Guid animalId,
        Guid registroId,
        AtualizarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/animais/{animalId}/vacinas/{registroId}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<RegistroVacinaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<RegistroVacinaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<RegistroVacinaDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao atualizar aplicação."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Remove um registro de vacina ou vermífugo do cartão sanitário do animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> ExcluirAsync(
        Guid animalId,
        Guid registroId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{animalId}/vacinas/{registroId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }
}
