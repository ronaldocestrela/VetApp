using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato de serviço para ditado por voz no navegador via <em>Web Speech API</em> (<c>pt-BR</c>).
/// </summary>
public interface ISpeechRecognitionService : IAsyncDisposable
{
    /// <summary>
    /// Verifica se o navegador atual oferece suporte à <em>Web Speech API</em>.
    /// </summary>
    /// <returns><c>true</c> se suportado; caso contrário, <c>false</c>.</returns>
    Task<bool> IsSupportedAsync();

    /// <summary>
    /// Inicia a captura de voz no idioma especificado e encaminha transcrições e eventos via callbacks.
    /// </summary>
    /// <param name="onTranscript">Callback invocado quando há texto transcrito (texto e indicador se é resultado final).</param>
    /// <param name="onError">Callback invocado em caso de erro de captura/permissão.</param>
    /// <param name="onEnded">Callback invocado quando a sessão de reconhecimento é encerrada.</param>
    /// <param name="lang">Código de idioma BCP-47 (padrão <c>pt-BR</c>).</param>
    /// <returns><see cref="Result.Success()"/> quando iniciado com sucesso; caso contrário, erro descritivo.</returns>
    Task<Result> StartListeningAsync(
        Func<string, bool, Task> onTranscript,
        Func<string, Task> onError,
        Func<Task> onEnded,
        string lang = "pt-BR");

    /// <summary>
    /// Encerra imediatamente qualquer sessão ativa de reconhecimento de voz.
    /// </summary>
    Task StopListeningAsync();
}
