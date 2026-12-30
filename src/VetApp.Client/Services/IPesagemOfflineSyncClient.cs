using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato extensível para sincronização idempotente de registros de pesagem offline (<see cref="PesagemPendenteOfflineDto"/>)
/// com a API de pesagens (módulo <c>Manejo</c>).
/// </summary>
public interface IPesagemOfflineSyncClient
{
    /// <summary>
    /// Envia uma pesagem pendente da fila offline para a API utilizando <see cref="PesagemPendenteOfflineDto.ClientRequestId"/> para idempotência.
    /// </summary>
    /// <param name="pesagem">Registro de pesagem salvo localmente no SQLite WASM.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o identificador remoto da pesagem registrada.</returns>
    Task<Result<Guid>> SincronizarPesagemAsync(
        PesagemPendenteOfflineDto pesagem,
        CancellationToken cancellationToken = default);
}
