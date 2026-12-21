using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato do serviço responsável por sincronizar rascunhos <see cref="StatusSincronizacao.PendenteEnvio"/>
/// armazenados no SQLite WASM com a API do VetApp.
/// </summary>
public interface IOfflineSyncService
{
    /// <summary>
    /// Evento disparado quando a contagem de rascunhos pendentes muda ou um ciclo de sincronização termina.
    /// </summary>
    event Func<Task>? SyncStateChanged;

    /// <summary>
    /// Indica se há uma sincronização em andamento no momento.
    /// </summary>
    bool Sincronizando { get; }

    /// <summary>
    /// Executa a sincronização de todos os rascunhos com status <see cref="StatusSincronizacao.PendenteEnvio"/>
    /// pertencentes ao veterinário informado.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o resumo consolidado da sincronização.</returns>
    Task<Result<ResultadoSincronizacaoDto>> SincronizarPendentesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Notifica assinantes da interface de que houve alteração local em rascunhos (ex.: salvar/remover).
    /// </summary>
    Task NotificarAlteracaoAsync();
}
