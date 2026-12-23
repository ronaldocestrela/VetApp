using System.Net.Http.Json;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints de documentos clínicos (<c>/api/v1/documentos-clinicos</c>).
/// </summary>
public sealed class DocumentoClinicoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="DocumentoClinicoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP configurado para a API VetApp.</param>
    public DocumentoClinicoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Emite um novo documento clínico (Receita, Laudo ou Atestado).
    /// </summary>
    public async Task<Result<DocumentoClinicoDetalheDto>> EmitirAsync(
        EmitirDocumentoClinicoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/documentos-clinicos", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<DocumentoClinicoDetalheDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<DocumentoClinicoDetalheDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<DocumentoClinicoDetalheDto>(Error.Failure("DocumentoClinico.RespostaVazia", "Não foi possível ler os dados do documento emitido."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Lista os documentos clínicos emitidos para um animal.
    /// </summary>
    public async Task<Result<IReadOnlyList<DocumentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/documentos-clinicos/animal/{animalId:D}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<DocumentoClinicoResumoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<DocumentoClinicoResumoDto>>(cancellationToken: cancellationToken);
        return Result.Success<IReadOnlyList<DocumentoClinicoResumoDto>>(lista ?? []);
    }

    /// <summary>
    /// Baixa o arquivo PDF de um documento clínico pelo seu identificador.
    /// </summary>
    public async Task<Result<(byte[] Conteudo, string NomeArquivo)>> BaixarPdfAsync(
        Guid documentoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/documentos-clinicos/{documentoId:D}/pdf", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<(byte[], string)>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var nomeArquivo = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"documento-clinico-{documentoId:N}.pdf";

        return Result.Success((bytes, nomeArquivo));
    }

    /// <summary>
    /// Consulta publicamente a autenticidade de um documento clínico a partir do seu código de verificação.
    /// </summary>
    public async Task<Result<VerificacaoDocumentoPublicoDto>> VerificarPorCodigoAsync(
        string codigoVerificacao,
        CancellationToken cancellationToken = default)
    {
        var codigoSeguro = Uri.EscapeDataString(codigoVerificacao?.Trim() ?? string.Empty);
        var response = await _httpClient.GetAsync($"api/v1/documentos-clinicos/verificar/{codigoSeguro}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<VerificacaoDocumentoPublicoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<VerificacaoDocumentoPublicoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<VerificacaoDocumentoPublicoDto>(Error.Failure("DocumentoClinico.RespostaVazia", "Não foi possível ler o resultado da verificação."))
            : Result.Success(dto);
    }
}
