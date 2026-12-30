using Microsoft.JSInterop;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Implementação de <see cref="ISpeechRecognitionService"/> usando JS interop sobre <c>wwwroot/js/speechInterop.js</c>.
/// </summary>
public sealed class BrowserSpeechRecognitionService : ISpeechRecognitionService
{
    private readonly IJSRuntime _jsRuntime;
    private DotNetObjectReference<BrowserSpeechRecognitionService>? _dotNetRef;
    private Func<string, bool, Task>? _onTranscript;
    private Func<string, Task>? _onError;
    private Func<Task>? _onEnded;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="BrowserSpeechRecognitionService"/>.
    /// </summary>
    /// <param name="jsRuntime">Runtime JS do Blazor WebAssembly.</param>
    public BrowserSpeechRecognitionService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <inheritdoc />
    public async Task<bool> IsSupportedAsync()
    {
        try
        {
            return await _jsRuntime.InvokeAsync<bool>("vetAppSpeech.isSupported");
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<Result> StartListeningAsync(
        Func<string, bool, Task> onTranscript,
        Func<string, Task> onError,
        Func<Task> onEnded,
        string lang = "pt-BR")
    {
        await StopListeningAsync();

        _onTranscript = onTranscript;
        _onError = onError;
        _onEnded = onEnded;
        _dotNetRef = DotNetObjectReference.Create(this);

        try
        {
            var response = await _jsRuntime.InvokeAsync<SpeechStartResponse>("vetAppSpeech.start", _dotNetRef, lang);
            if (response is null || !response.Ok)
            {
                LimparEstadoLocal();
                return Result.Failure(Error.Validation(
                    "Speech.Indisponivel",
                    response?.Message ?? "Ditado por voz indisponível neste navegador."));
            }

            return Result.Success();
        }
        catch
        {
            LimparEstadoLocal();
            return Result.Failure(Error.Failure(
                "Speech.ErroInicializacao",
                "Não foi possível iniciar o ditado por voz no navegador."));
        }
    }

    /// <inheritdoc />
    public async Task StopListeningAsync()
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("vetAppSpeech.stop");
        }
        catch
        {
            // Ignora falhas de JS interop caso o circuito/página já esteja sendo descartado.
        }

        LimparEstadoLocal();
    }

    /// <summary>
    /// Callback invocado pelo módulo JS quando um trecho de fala é transcrito.
    /// </summary>
    /// <param name="transcript">Texto reconhecido.</param>
    /// <param name="isFinal">Indica se o trecho é definitivo (<c>true</c>) ou parcial (<c>false</c>).</param>
    [JSInvokable]
    public async Task OnSpeechResult(string transcript, bool isFinal)
    {
        if (_onTranscript is not null)
        {
            await _onTranscript(transcript, isFinal);
        }
    }

    /// <summary>
    /// Callback invocado pelo módulo JS quando ocorre um erro no reconhecimento de voz.
    /// </summary>
    /// <param name="errorCode">Código de erro reportado pela Web Speech API.</param>
    [JSInvokable]
    public async Task OnSpeechError(string errorCode)
    {
        var handler = _onError;
        LimparEstadoLocal();

        if (handler is not null)
        {
            await handler(TraduzirErro(errorCode));
        }
    }

    /// <summary>
    /// Callback invocado pelo módulo JS quando a captura de voz é encerrada.
    /// </summary>
    [JSInvokable]
    public async Task OnSpeechEnded()
    {
        var handler = _onEnded;
        LimparEstadoLocal();

        if (handler is not null)
        {
            await handler();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopListeningAsync();
    }

    private void LimparEstadoLocal()
    {
        _onTranscript = null;
        _onError = null;
        _onEnded = null;
        _dotNetRef?.Dispose();
        _dotNetRef = null;
    }

    private static string TraduzirErro(string errorCode) => errorCode switch
    {
        "not-allowed" or "service-not-allowed" => "Permissão do microfone negada pelo navegador.",
        "no-speech" => "Nenhuma fala foi detectada. Tente novamente mais próximo do microfone.",
        "audio-capture" => "Nenhum microfone disponível foi encontrado neste dispositivo.",
        "network" => "Falha de rede no serviço de reconhecimento de voz do navegador.",
        "aborted" => "Ditado por voz interrompido.",
        _ => "Não foi possível concluir o ditado por voz."
    };

    private sealed record SpeechStartResponse(bool Ok, string? Message);
}
