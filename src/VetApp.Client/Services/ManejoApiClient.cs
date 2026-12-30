using System.Globalization;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Manejo</c> (<c>/api/v1/lotes</c> e <c>/api/v1/animais/{id}/pesagens</c>),
/// implementando também <see cref="IPesagemOfflineSyncClient"/> para sincronização idempotente da fila SQLite WASM.
/// </summary>
public sealed class ManejoApiClient : IManejoApiClient, IPesagemOfflineSyncClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ManejoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public ManejoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<LoteDto>>> ListarLotesAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/lotes", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<LoteDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<LoteDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<LoteDto>>(lista);
    }

    /// <inheritdoc />
    public async Task<Result<LoteDetalheDto>> ObterDetalheLoteAsync(Guid loteId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/lotes/{loteId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<LoteDetalheDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<LoteDetalheDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<LoteDetalheDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao carregar detalhe do lote."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<LoteDto>> CriarLoteAsync(CriarLoteRequest request, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/lotes", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<LoteDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<LoteDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<LoteDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao criar lote."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<LoteDto>> AtualizarLoteAsync(Guid loteId, AtualizarLoteRequest request, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/lotes/{loteId}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<LoteDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<LoteDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<LoteDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao atualizar lote."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> InativarLoteAsync(Guid loteId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/lotes/{loteId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<ResultadoMovimentacaoLoteDto>> AdicionarAnimaisAsync(
        Guid loteId,
        GerenciarAnimaisLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync($"api/v1/lotes/{loteId}/animais", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ResultadoMovimentacaoLoteDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao adicionar animais."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> RemoverAnimalAsync(Guid loteId, Guid animalId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/lotes/{loteId}/animais/{animalId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<ResultadoMovimentacaoLoteDto>> TransferirAnimaisAsync(
        Guid loteOrigemId,
        TransferirAnimaisLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync($"api/v1/lotes/{loteOrigemId}/transferir", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ResultadoMovimentacaoLoteDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao transferir animais."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<OperacaoManejoLoteDto>> AplicarSanitarioLoteAsync(
        Guid loteId,
        AplicarSanitarioLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync($"api/v1/lotes/{loteId}/aplicar-sanitario", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<OperacaoManejoLoteDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<OperacaoManejoLoteDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<OperacaoManejoLoteDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao aplicar manejo sanitário."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<OperacaoManejoLoteDto>> RegistrarPesagensLoteAsync(
        Guid loteId,
        RegistrarPesagensLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/v1/lotes/{loteId}/registrar-pesagens", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<OperacaoManejoLoteDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var dto = await response.Content.ReadFromJsonAsync<OperacaoManejoLoteDto>(cancellationToken: cancellationToken);
            return dto is null
                ? Result.Failure<OperacaoManejoLoteDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao registrar pesagens em lote."))
                : Result.Success(dto);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<OperacaoManejoLoteDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com o servidor. Salve as pesagens localmente no modo offline."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<RegistroPesagemDto>> RegistrarPesagemAsync(
        Guid animalId,
        RegistrarPesagemRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/v1/animais/{animalId}/pesagens", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<RegistroPesagemDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var dto = await response.Content.ReadFromJsonAsync<RegistroPesagemDto>(cancellationToken: cancellationToken);
            return dto is null
                ? Result.Failure<RegistroPesagemDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao registrar pesagem."))
                : Result.Success(dto);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<RegistroPesagemDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com o servidor. A pesagem permanecerá salva localmente para sincronização posterior."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<RegistroPesagemDto>> AtualizarPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        AtualizarPesagemRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/animais/{animalId}/pesagens/{pesagemId}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<RegistroPesagemDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<RegistroPesagemDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<RegistroPesagemDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao atualizar pesagem."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirPesagemAsync(Guid animalId, Guid pesagemId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{animalId}/pesagens/{pesagemId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<CurvaGmdResponseDto>> ObterCurvaGmdAsync(
        Guid animalId,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        decimal? limiarPerdaPercentual = null,
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>();
        if (inicio.HasValue)
        {
            queryParams.Add($"inicio={inicio.Value:yyyy-MM-dd}");
        }

        if (fim.HasValue)
        {
            queryParams.Add($"fim={fim.Value:yyyy-MM-dd}");
        }

        if (limiarPerdaPercentual.HasValue)
        {
            queryParams.Add($"limiarPerdaPercentual={limiarPerdaPercentual.Value.ToString(CultureInfo.InvariantCulture)}");
        }

        var url = queryParams.Count > 0
            ? $"api/v1/animais/{animalId}/gmd?{string.Join('&', queryParams)}"
            : $"api/v1/animais/{animalId}/gmd";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<CurvaGmdResponseDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<CurvaGmdResponseDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<CurvaGmdResponseDto>(Error.Failure("Manejo.RespostaVazia", "Resposta inválida ao carregar curva GMD."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<Guid>> SincronizarPesagemAsync(
        PesagemPendenteOfflineDto pesagem,
        CancellationToken cancellationToken = default)
    {
        var request = new RegistrarPesagemRequest(
            PesoKg: pesagem.PesoKg,
            DataPesagem: pesagem.DataPesagem,
            Observacoes: pesagem.Observacoes,
            LoteId: null,
            ClientRequestId: pesagem.ClientRequestId);

        var result = await RegistrarPesagemAsync(pesagem.AnimalId, request, cancellationToken);
        return result.IsSuccess
            ? Result.Success(result.Value.Id)
            : Result.Failure<Guid>(result.Error);
    }
}
