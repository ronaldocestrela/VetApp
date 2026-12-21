using Microsoft.JSInterop;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Serviço responsável por baixar o PDF da ficha clínica pela API e disparar o compartilhamento nativo
/// (Web Share API) ou download direto no navegador.
/// </summary>
public sealed class PdfDownloadService
{
    private readonly IAtendimentoClinicoApiClient _apiClient;
    private readonly IJSRuntime _jsRuntime;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="PdfDownloadService"/>.
    /// </summary>
    /// <param name="apiClient">Cliente HTTP do módulo de Atendimento Clínico.</param>
    /// <param name="jsRuntime">Runtime JS Interop do Blazor.</param>
    public PdfDownloadService(IAtendimentoClinicoApiClient apiClient, IJSRuntime jsRuntime)
    {
        _apiClient = apiClient;
        _jsRuntime = jsRuntime;
    }

    /// <summary>
    /// Solicita o PDF ao backend e aciona compartilhamento nativo ou download local.
    /// </summary>
    /// <param name="atendimentoId">Identificador único do atendimento clínico.</param>
    /// <param name="tituloCompartilhamento">Título amigável exibido na folha de compartilhamento mobile.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o modo executado (<c>"shared"</c>, <c>"downloaded"</c> ou <c>"cancelled"</c>).</returns>
    public async Task<Result<string>> BaixarOuCompartilharAsync(
        Guid atendimentoId,
        string? tituloCompartilhamento = null,
        CancellationToken cancellationToken = default)
    {
        var pdfResult = await _apiClient.BaixarPdfAsync(atendimentoId, cancellationToken);
        if (pdfResult.IsFailure)
        {
            return Result.Failure<string>(pdfResult.Error);
        }

        var (conteudo, nomeArquivo) = pdfResult.Value;
        var modo = await _jsRuntime.InvokeAsync<string>(
            "vetAppOffline.baixarOuCompartilharPdf",
            cancellationToken,
            conteudo,
            nomeArquivo,
            tituloCompartilhamento ?? $"Ficha Clínica — {nomeArquivo}");

        return Result.Success(modo);
    }
}
