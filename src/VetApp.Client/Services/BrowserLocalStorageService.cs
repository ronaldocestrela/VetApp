using Microsoft.JSInterop;

namespace VetApp.Client.Services;

/// <summary>
/// Implementação de <see cref="ILocalStorageService"/> utilizando <c>window.localStorage</c> no Blazor WebAssembly.
/// </summary>
public sealed class BrowserLocalStorageService : ILocalStorageService
{
    private readonly IJSRuntime _jsRuntime;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="BrowserLocalStorageService"/>.
    /// </summary>
    /// <param name="jsRuntime">Runtime de interoperabilidade JavaScript do Blazor.</param>
    public BrowserLocalStorageService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <inheritdoc />
    public ValueTask<string?> GetItemAsync(string key, CancellationToken cancellationToken = default) =>
        _jsRuntime.InvokeAsync<string?>("localStorage.getItem", cancellationToken, key);

    /// <inheritdoc />
    public ValueTask SetItemAsync(string key, string value, CancellationToken cancellationToken = default) =>
        _jsRuntime.InvokeVoidAsync("localStorage.setItem", cancellationToken, key, value);

    /// <inheritdoc />
    public ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default) =>
        _jsRuntime.InvokeVoidAsync("localStorage.removeItem", cancellationToken, key);
}
