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
    private readonly DocumentoClinicoApiClient _documentoApiClient;
    private readonly IJSRuntime _jsRuntime;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="PdfDownloadService"/>.
    /// </summary>
    /// <param name="apiClient">Cliente HTTP do módulo de Atendimento Clínico.</param>
    /// <param name="documentoApiClient">Cliente HTTP de documentos clínicos (receitas, laudos e atestados).</param>
    /// <param name="jsRuntime">Runtime JS Interop do Blazor.</param>
    public PdfDownloadService(
        IAtendimentoClinicoApiClient apiClient,
        DocumentoClinicoApiClient documentoApiClient,
        IJSRuntime jsRuntime)
    {
        _apiClient = apiClient;
        _documentoApiClient = documentoApiClient;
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

    /// <summary>
    /// Baixa ou compartilha o PDF de um documento clínico (Receita, Laudo ou Atestado).
    /// </summary>
    /// <param name="documentoId">Identificador único do documento clínico.</param>
    /// <param name="tituloCompartilhamento">Título amigável do documento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o modo executado.</returns>
    public async Task<Result<string>> BaixarDocumentoClinicoAsync(
        Guid documentoId,
        string? tituloCompartilhamento = null,
        CancellationToken cancellationToken = default)
    {
        var pdfResult = await _documentoApiClient.BaixarPdfAsync(documentoId, cancellationToken);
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
            tituloCompartilhamento ?? $"Documento Clínico — {nomeArquivo}");

        return Result.Success(modo);
    }

    /// <summary>
    /// Compartilha o PDF de um documento clínico via WhatsApp usando Web Share API (mobile) ou fallback download + <c>wa.me</c>.
    /// </summary>
    /// <param name="documentoId">Identificador único do documento clínico.</param>
    /// <param name="tituloCompartilhamento">Título do documento.</param>
    /// <param name="textoWhatsapp">Mensagem acompanhando o compartilhamento (incluindo código de verificação).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o modo executado (<c>"shared"</c>, <c>"whatsapp-fallback"</c> ou <c>"cancelled"</c>).</returns>
    public async Task<Result<string>> CompartilharDocumentoWhatsAppAsync(
        Guid documentoId,
        string tituloCompartilhamento,
        string textoWhatsapp,
        CancellationToken cancellationToken = default)
    {
        var pdfResult = await _documentoApiClient.BaixarPdfAsync(documentoId, cancellationToken);
        if (pdfResult.IsFailure)
        {
            return Result.Failure<string>(pdfResult.Error);
        }

        var (conteudo, nomeArquivo) = pdfResult.Value;
        var modo = await _jsRuntime.InvokeAsync<string>(
            "vetAppOffline.compartilharPdfWhatsApp",
            cancellationToken,
            conteudo,
            nomeArquivo,
            tituloCompartilhamento,
            textoWhatsapp);

        return Result.Success(modo);
    }

    /// <summary>
    /// Inicia o download local de um arquivo arbitrário (ex.: calendário <c>.ics</c>) no navegador via JS Interop.
    /// </summary>
    /// <param name="conteudo">Bytes do arquivo.</param>
    /// <param name="nomeArquivo">Nome sugerido para download.</param>
    /// <param name="contentType">Tipo MIME do arquivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    public async Task BaixarArquivoAsync(
        byte[] conteudo,
        string nomeArquivo,
        string contentType = "application/octet-stream",
        CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.baixarOuCompartilharPdf",
            cancellationToken,
            conteudo,
            nomeArquivo,
            nomeArquivo);
    }
}
