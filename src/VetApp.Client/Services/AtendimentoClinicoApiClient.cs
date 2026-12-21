using System.Net.Http.Json;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>AtendimentoClinico</c> (<c>/api/v1/atendimentos</c>).
/// </summary>
public sealed class AtendimentoClinicoApiClient : IAtendimentoClinicoApiClient
{
    /// <summary>
    /// Código de erro padronizado quando uma chamada falha por indisponibilidade de rede (modo offline).
    /// </summary>
    public const string CodigoErroRedeOffline = "Rede.Offline";

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AtendimentoClinicoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public AtendimentoClinicoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<Result<AtendimentoClinicoDetalheDto>> CriarAsync(
        CriarAtendimentoClinicoRequest request,
        CancellationToken cancellationToken = default)
    {
        try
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
        catch (HttpRequestException)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(Error.Failure(
                CodigoErroRedeOffline,
                "Sem conexão com o servidor. O atendimento pode ser mantido na fila offline para envio posterior."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AtendimentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"api/v1/atendimentos/animal/{animalId}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<AtendimentoClinicoResumoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var lista = await response.Content.ReadFromJsonAsync<List<AtendimentoClinicoResumoDto>>(cancellationToken: cancellationToken) ?? [];
            return Result.Success<IReadOnlyList<AtendimentoClinicoResumoDto>>(lista);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<AtendimentoClinicoResumoDto>>(Error.Failure(
                CodigoErroRedeOffline,
                "Sem conexão com o servidor para consultar o histórico clínico."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<AtendimentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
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
        catch (HttpRequestException)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(Error.Failure(
                CodigoErroRedeOffline,
                "Sem conexão com o servidor para carregar os detalhes do atendimento."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<(byte[] Conteudo, string NomeArquivo)>> BaixarPdfAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"api/v1/atendimentos/{id}/pdf", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<(byte[], string)>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0)
            {
                return Result.Failure<(byte[], string)>(Error.Failure(
                    "AtendimentoClinico.PdfVazio",
                    "O servidor retornou um documento PDF vazio."));
            }

            var nomeArquivo = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                ?? $"atendimento-{id:N}.pdf";

            return Result.Success((bytes, nomeArquivo));
        }
        catch (HttpRequestException)
        {
            return Result.Failure<(byte[], string)>(Error.Failure(
                CodigoErroRedeOffline,
                "Sem conexão com o servidor para gerar o PDF do atendimento."));
        }
    }
}
