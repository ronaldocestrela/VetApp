using System.Net.Http.Json;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Financeiro</c> (<c>/api/v1/financeiro</c>).
/// </summary>
public sealed class FinanceiroApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="FinanceiroApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP configurado com o endereço base da API e autenticação JWT.</param>
    public FinanceiroApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Registra um novo lançamento de custo operacional da propriedade.
    /// </summary>
    /// <param name="request">Dados do lançamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o lançamento criado.</returns>
    public async Task<Result<LancamentoCustoDto>> CriarLancamentoAsync(
        CriarLancamentoCustoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/financeiro/lancamentos", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<LancamentoCustoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<LancamentoCustoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<LancamentoCustoDto>(Error.Failure("Financeiro.RespostaVazia", "Não foi possível ler o lançamento criado."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Atualiza um lançamento de custo existente.
    /// </summary>
    /// <param name="id">Identificador do lançamento.</param>
    /// <param name="request">Novos dados do lançamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o lançamento atualizado.</returns>
    public async Task<Result<LancamentoCustoDto>> AtualizarLancamentoAsync(
        Guid id,
        AtualizarLancamentoCustoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/financeiro/lancamentos/{id}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<LancamentoCustoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<LancamentoCustoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<LancamentoCustoDto>(Error.Failure("Financeiro.RespostaVazia", "Não foi possível ler o lançamento atualizado."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Exclui um lançamento de custo da propriedade.
    /// </summary>
    /// <param name="id">Identificador do lançamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    public async Task<Result> ExcluirLancamentoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/financeiro/lancamentos/{id}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <summary>
    /// Obtém o resumo financeiro consolidado da propriedade em um intervalo opcional de datas.
    /// </summary>
    /// <param name="inicio">Data inicial opcional.</param>
    /// <param name="fim">Data final opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ResumoPropriedadeFinanceiroDto"/>.</returns>
    public async Task<Result<ResumoPropriedadeFinanceiroDto>> ObterResumoPropriedadeAsync(
        DateOnly? inicio = null,
        DateOnly? fim = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (inicio.HasValue)
        {
            query.Add($"inicio={inicio.Value:yyyy-MM-dd}");
        }

        if (fim.HasValue)
        {
            query.Add($"fim={fim.Value:yyyy-MM-dd}");
        }

        var url = query.Count > 0
            ? $"api/v1/financeiro/resumo-propriedade?{string.Join('&', query)}"
            : "api/v1/financeiro/resumo-propriedade";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ResumoPropriedadeFinanceiroDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ResumoPropriedadeFinanceiroDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ResumoPropriedadeFinanceiroDto>(Error.Failure("Financeiro.RespostaVazia", "Não foi possível ler o resumo financeiro."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Obtém o custo consolidado de um animal (diretos + rateados por lote).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="CustoAnimalResumoDto"/>.</returns>
    public async Task<Result<CustoAnimalResumoDto>> ObterCustoAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/financeiro/custo-animal/{animalId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<CustoAnimalResumoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<CustoAnimalResumoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<CustoAnimalResumoDto>(Error.Failure("Financeiro.RespostaVazia", "Não foi possível ler o custo do animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Salva ou atualiza o resumo financeiro de uma visita clínica (para exibição e inclusão com Pix no PDF).
    /// </summary>
    /// <param name="atendimentoId">Identificador do atendimento clínico.</param>
    /// <param name="request">Valores e opções do resumo financeiro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o resumo salvo.</returns>
    public async Task<Result<ResumoFinanceiroVisitaDto>> SalvarResumoVisitaAsync(
        Guid atendimentoId,
        SalvarResumoFinanceiroVisitaRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/financeiro/visitas/{atendimentoId}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ResumoFinanceiroVisitaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ResumoFinanceiroVisitaDto>(Error.Failure("Financeiro.RespostaVazia", "Não foi possível ler o resumo financeiro da visita."))
            : Result.Success(dto);
    }
}
