namespace VetApp.Client.Services;

/// <summary>
/// Abstração leve para leitura e gravação no <c>localStorage</c> do navegador via JS Interop.
/// </summary>
public interface ILocalStorageService
{
    /// <summary>
    /// Recupera o valor armazenado sob a chave informada, ou <c>null</c> se não existir.
    /// </summary>
    /// <param name="key">Chave no <c>localStorage</c>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Valor armazenado ou <c>null</c>.</returns>
    ValueTask<string?> GetItemAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Armazena um valor textual sob a chave informada no <c>localStorage</c>.
    /// </summary>
    /// <param name="key">Chave no <c>localStorage</c>.</param>
    /// <param name="value">Valor a ser persistido.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    ValueTask SetItemAsync(string key, string value, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove uma chave do <c>localStorage</c>.
    /// </summary>
    /// <param name="key">Chave a ser removida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default);
}
