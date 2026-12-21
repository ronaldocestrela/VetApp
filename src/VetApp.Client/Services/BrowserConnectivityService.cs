using Microsoft.JSInterop;

namespace VetApp.Client.Services;

/// <summary>
/// Implementação de <see cref="IConnectivityService"/> baseada nos eventos <c>online</c>/<c>offline</c> do navegador.
/// </summary>
public sealed class BrowserConnectivityService : IConnectivityService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly string _listenerId = Guid.NewGuid().ToString("N");
    private DotNetObjectReference<BrowserConnectivityService>? _dotNetRef;
    private bool _inicializado;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="BrowserConnectivityService"/>.
    /// </summary>
    /// <param name="jsRuntime">Runtime JS Interop do Blazor.</param>
    public BrowserConnectivityService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <inheritdoc />
    public bool IsOnline { get; private set; } = true;

    /// <inheritdoc />
    public event Func<bool, Task>? ConnectivityChanged;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        if (_inicializado)
        {
            return;
        }

        _dotNetRef = DotNetObjectReference.Create(this);
        IsOnline = await _jsRuntime.InvokeAsync<bool>(
            "vetAppOffline.registerConnectivityListener",
            _listenerId,
            _dotNetRef);
        _inicializado = true;
    }

    /// <summary>
    /// Callback invocado pelo JavaScript sempre que o estado de conectividade do navegador muda.
    /// </summary>
    /// <param name="isOnline"><c>true</c> quando a rede retorna; <c>false</c> quando fica offline.</param>
    [JSInvokable]
    public async Task OnConnectivityChanged(bool isOnline)
    {
        if (IsOnline == isOnline)
        {
            return;
        }

        IsOnline = isOnline;
        var handler = ConnectivityChanged;
        if (handler is not null)
        {
            foreach (var callback in handler.GetInvocationList().Cast<Func<bool, Task>>())
            {
                await callback(isOnline);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_inicializado)
        {
            try
            {
                await _jsRuntime.InvokeVoidAsync("vetAppOffline.unregisterConnectivityListener", _listenerId);
            }
            catch (JSDisconnectedException)
            {
                // Ignora desconexão durante encerramento da aba.
            }
        }

        _dotNetRef?.Dispose();
    }
}
