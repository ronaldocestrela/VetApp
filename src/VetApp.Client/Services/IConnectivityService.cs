namespace VetApp.Client.Services;

/// <summary>
/// Contrato de monitoramento do estado de conectividade de rede do navegador (<c>navigator.onLine</c>).
/// </summary>
public interface IConnectivityService : IAsyncDisposable
{
    /// <summary>
    /// Indica se o navegador reporta conectividade de rede ativa no momento.
    /// </summary>
    bool IsOnline { get; }

    /// <summary>
    /// Evento disparado sempre que o estado de conectividade alterna entre online e offline.
    /// </summary>
    event Func<bool, Task>? ConnectivityChanged;

    /// <summary>
    /// Inicializa o monitoramento dos eventos <c>online</c> e <c>offline</c> no navegador.
    /// </summary>
    Task InitializeAsync();
}
