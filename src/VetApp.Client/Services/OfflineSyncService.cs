using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Orquestra o envio ordenado da fila de fichas clínicas pendentes (<see cref="StatusSincronizacao.PendenteEnvio"/>)
/// do SQLite WASM para <c>POST /api/v1/atendimentos</c>, preservando rascunhos em caso de rede offline ou HTTP 401.
/// </summary>
public sealed class OfflineSyncService : IOfflineSyncService
{
    private readonly IOfflineDatabaseService _offlineDb;
    private readonly IAtendimentoClinicoApiClient _apiClient;
    private readonly IConnectivityService _connectivityService;
    private readonly PreferenciasLocalStorageService _preferenciasService;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    /// <summary>
    /// Inicializa uma nova instância de <see cref="OfflineSyncService"/>.
    /// </summary>
    /// <param name="offlineDb">Camada de persistência SQLite WASM.</param>
    /// <param name="apiClient">Cliente HTTP do módulo de Atendimento Clínico.</param>
    /// <param name="connectivityService">Serviço de monitoramento de conectividade.</param>
    /// <param name="preferenciasService">Serviço de preferências em LocalStorage.</param>
    public OfflineSyncService(
        IOfflineDatabaseService offlineDb,
        IAtendimentoClinicoApiClient apiClient,
        IConnectivityService connectivityService,
        PreferenciasLocalStorageService preferenciasService)
    {
        _offlineDb = offlineDb;
        _apiClient = apiClient;
        _connectivityService = connectivityService;
        _preferenciasService = preferenciasService;
    }

    /// <inheritdoc />
    public event Func<Task>? SyncStateChanged;

    /// <inheritdoc />
    public bool Sincronizando { get; private set; }

    /// <inheritdoc />
    public async Task<Result<ResultadoSincronizacaoDto>> SincronizarPendentesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        if (!_connectivityService.IsOnline)
        {
            return Result.Failure<ResultadoSincronizacaoDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Dispositivo offline. Os rascunhos permanecem salvos localmente e serão enviados quando a conexão retornar."));
        }

        if (!await _syncLock.WaitAsync(0, cancellationToken))
        {
            return Result.Success(new ResultadoSincronizacaoDto(0, 0, 0, false, []));
        }

        Sincronizando = true;
        await NotificarAlteracaoAsync();

        var sincronizados = 0;
        var falhas = 0;
        var requerReautenticacao = false;
        var erros = new List<string>();

        try
        {
            var pendentes = await _offlineDb.ListarRascunhosAsync(
                veterinarioId,
                StatusSincronizacao.PendenteEnvio,
                cancellationToken);

            foreach (var rascunho in pendentes)
            {
                var envio = await _apiClient.CriarAsync(rascunho.DadosFicha, cancellationToken);
                if (envio.IsSuccess)
                {
                    var atualizado = rascunho with
                    {
                        Status = StatusSincronizacao.Sincronizado,
                        AtualizadoEmUtc = DateTime.UtcNow,
                        UltimoErroSincronizacao = null,
                        AtendimentoRemotoId = envio.Value.Id
                    };

                    await _offlineDb.SalvarRascunhoAsync(atualizado, cancellationToken);
                    sincronizados++;
                    continue;
                }

                // Mitigação ADR-0003: em HTTP 401 preserva o rascunho pendente e solicita reautenticação sem perda de dados.
                if (envio.Error.Type == ErrorType.Unauthorized)
                {
                    requerReautenticacao = true;
                    falhas++;
                    erros.Add("Sessão expirada (401). Faça login novamente para concluir a sincronização dos rascunhos.");
                    await _offlineDb.SalvarRascunhoAsync(
                        rascunho with { UltimoErroSincronizacao = "Sessão expirada. Faça login novamente para enviar." },
                        cancellationToken);
                    break;
                }

                // Se a rede caiu no meio da fila, interrompe preservando o restante como PendenteEnvio.
                if (string.Equals(envio.Error.Code, AtendimentoClinicoApiClient.CodigoErroRedeOffline, StringComparison.Ordinal))
                {
                    falhas++;
                    erros.Add(envio.Error.Message);
                    break;
                }

                // Erros de negócio (400/403/404): mantém pendente com mensagem diagnóstica para revisão do veterinário.
                falhas++;
                erros.Add($"{rascunho.NomeAnimal}: {envio.Error.Message}");
                await _offlineDb.SalvarRascunhoAsync(
                    rascunho with
                    {
                        AtualizadoEmUtc = DateTime.UtcNow,
                        UltimoErroSincronizacao = envio.Error.Message
                    },
                    cancellationToken);
            }

            if (sincronizados > 0)
            {
                await _preferenciasService.RegistrarUltimaSincronizacaoAsync(DateTime.UtcNow, cancellationToken);
            }

            return Result.Success(new ResultadoSincronizacaoDto(
                TotalProcessados: pendentes.Count,
                Sincronizados: sincronizados,
                Falhas: falhas,
                RequerReautenticacao: requerReautenticacao,
                MensagensErro: erros));
        }
        finally
        {
            Sincronizando = false;
            _syncLock.Release();
            await NotificarAlteracaoAsync();
        }
    }

    /// <inheritdoc />
    public async Task NotificarAlteracaoAsync()
    {
        var handler = SyncStateChanged;
        if (handler is null)
        {
            return;
        }

        foreach (var callback in handler.GetInvocationList().Cast<Func<Task>>())
        {
            await callback();
        }
    }
}
