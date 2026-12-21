using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Orquestra o envio ordenado da fila offline do SQLite WASM:
/// primeiro sincroniza cadastros de animais pendentes (remapeando <c>LocalAnimalId</c> para o <c>AnimalId</c> remoto nos rascunhos locais
/// e pausando eventuais conflitos em <see cref="StatusSincronizacao.Conflito"/> sem perda de dados),
/// e em seguida envia as fichas clínicas pendentes (<see cref="StatusSincronizacao.PendenteEnvio"/>).
/// </summary>
public sealed class OfflineSyncService : IOfflineSyncService
{
    private readonly IOfflineDatabaseService _offlineDb;
    private readonly IAtendimentoClinicoApiClient _apiClient;
    private readonly IConnectivityService _connectivityService;
    private readonly PreferenciasLocalStorageService _preferenciasService;
    private readonly IAnimaisApiClient? _animaisApiClient;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    /// <summary>
    /// Inicializa uma nova instância de <see cref="OfflineSyncService"/>.
    /// </summary>
    /// <param name="offlineDb">Camada de persistência SQLite WASM.</param>
    /// <param name="apiClient">Cliente HTTP do módulo de Atendimento Clínico.</param>
    /// <param name="connectivityService">Serviço de monitoramento de conectividade.</param>
    /// <param name="preferenciasService">Serviço de preferências em LocalStorage.</param>
    /// <param name="animaisApiClient">Cliente HTTP do módulo de Animais para sincronização de animais cadastrados offline.</param>
    public OfflineSyncService(
        IOfflineDatabaseService offlineDb,
        IAtendimentoClinicoApiClient apiClient,
        IConnectivityService connectivityService,
        PreferenciasLocalStorageService preferenciasService,
        IAnimaisApiClient? animaisApiClient = null)
    {
        _offlineDb = offlineDb;
        _apiClient = apiClient;
        _connectivityService = connectivityService;
        _preferenciasService = preferenciasService;
        _animaisApiClient = animaisApiClient;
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
                "Dispositivo offline. Os cadastros e rascunhos permanecem salvos localmente e serão enviados quando a conexão retornar."));
        }

        if (!await _syncLock.WaitAsync(0, cancellationToken))
        {
            return Result.Success(new ResultadoSincronizacaoDto(0, 0, 0, false, [], 0));
        }

        Sincronizando = true;
        await NotificarAlteracaoAsync();

        var totalProcessados = 0;
        var sincronizados = 0;
        var falhas = 0;
        var conflitos = 0;
        var requerReautenticacao = false;
        var interrompidoPorRede = false;
        var erros = new List<string>();

        try
        {
            // Etapa 1: sincroniza primeiro os animais cadastrados offline pelo veterinário.
            if (_animaisApiClient is not null)
            {
                var animaisPendentes = await _offlineDb.ListarAnimaisPendentesAsync(
                    veterinarioId,
                    StatusSincronizacao.PendenteEnvio,
                    cancellationToken);

                totalProcessados += animaisPendentes.Count;

                foreach (var animalPendente in animaisPendentes)
                {
                    var envioAnimal = await _animaisApiClient.CriarPeloVeterinarioAsync(
                        animalPendente.DadosAnimal,
                        cancellationToken);

                    if (envioAnimal.IsSuccess)
                    {
                        var animalRemoto = envioAnimal.Value;
                        await _offlineDb.SalvarAnimalPendenteAsync(
                            animalPendente with
                            {
                                Status = StatusSincronizacao.Sincronizado,
                                AtualizadoEmUtc = DateTime.UtcNow,
                                UltimoErroSincronizacao = null,
                                AnimalRemotoId = animalRemoto.Id,
                                ProprietarioRemotoId = animalRemoto.ProprietarioId
                            },
                            cancellationToken);

                        // Remapeia imediatamente qualquer rascunho de ficha clínica que referencie o LocalAnimalId temporário.
                        await RemapearRascunhosDoAnimalAsync(
                            veterinarioId,
                            animalPendente.LocalAnimalId,
                            animalRemoto.Id,
                            cancellationToken);

                        sincronizados++;
                        continue;
                    }

                    if (envioAnimal.Error.Type == ErrorType.Unauthorized)
                    {
                        requerReautenticacao = true;
                        falhas++;
                        erros.Add("Sessão expirada (401). Faça login novamente para concluir a sincronização.");
                        await _offlineDb.SalvarAnimalPendenteAsync(
                            animalPendente with { UltimoErroSincronizacao = "Sessão expirada. Faça login novamente para enviar." },
                            cancellationToken);
                        break;
                    }

                    if (string.Equals(envioAnimal.Error.Code, AtendimentoClinicoApiClient.CodigoErroRedeOffline, StringComparison.Ordinal))
                    {
                        interrompidoPorRede = true;
                        falhas++;
                        erros.Add(envioAnimal.Error.Message);
                        break;
                    }

                    if (envioAnimal.Error.Type == ErrorType.Conflict)
                    {
                        // Pausa o item em Conflito sem descartar o animal nem os rascunhos de ficha clínica vinculados.
                        conflitos++;
                        falhas++;
                        erros.Add($"{animalPendente.DadosAnimal.Nome}: {envioAnimal.Error.Message}");
                        await _offlineDb.SalvarAnimalPendenteAsync(
                            animalPendente with
                            {
                                Status = StatusSincronizacao.Conflito,
                                AtualizadoEmUtc = DateTime.UtcNow,
                                UltimoErroSincronizacao = envioAnimal.Error.Message
                            },
                            cancellationToken);
                        continue;
                    }

                    falhas++;
                    erros.Add($"{animalPendente.DadosAnimal.Nome}: {envioAnimal.Error.Message}");
                    await _offlineDb.SalvarAnimalPendenteAsync(
                        animalPendente with
                        {
                            AtualizadoEmUtc = DateTime.UtcNow,
                            UltimoErroSincronizacao = envioAnimal.Error.Message
                        },
                        cancellationToken);
                }
            }

            if (requerReautenticacao || interrompidoPorRede)
            {
                return Result.Success(new ResultadoSincronizacaoDto(
                    TotalProcessados: totalProcessados,
                    Sincronizados: sincronizados,
                    Falhas: falhas,
                    RequerReautenticacao: requerReautenticacao,
                    MensagensErro: erros,
                    Conflitos: conflitos));
            }

            // Identifica quais LocalAnimalId ainda não foram sincronizados (PendenteEnvio ou Conflito) para não enviar fichas órfãs.
            var todosAnimaisLocais = await _offlineDb.ListarAnimaisPendentesAsync(veterinarioId, null, cancellationToken);
            var animaisAindaNaoSincronizados = todosAnimaisLocais
                .Where(a => a.Status != StatusSincronizacao.Sincronizado)
                .Select(a => a.LocalAnimalId)
                .ToHashSet();

            // Etapa 2: sincroniza as fichas clínicas pendentes cujos animais já existem no servidor.
            var pendentes = await _offlineDb.ListarRascunhosAsync(
                veterinarioId,
                StatusSincronizacao.PendenteEnvio,
                cancellationToken);

            foreach (var rascunho in pendentes)
            {
                if (animaisAindaNaoSincronizados.Contains(rascunho.AnimalId))
                {
                    // Aguarda a resolução/sincronização do animal pendente antes de enviar esta ficha clínica.
                    continue;
                }

                totalProcessados++;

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
                TotalProcessados: totalProcessados,
                Sincronizados: sincronizados,
                Falhas: falhas,
                RequerReautenticacao: requerReautenticacao,
                MensagensErro: erros,
                Conflitos: conflitos));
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

    private async Task RemapearRascunhosDoAnimalAsync(
        Guid veterinarioId,
        Guid localAnimalId,
        Guid remoteAnimalId,
        CancellationToken cancellationToken)
    {
        var rascunhos = await _offlineDb.ListarRascunhosAsync(veterinarioId, null, cancellationToken);
        foreach (var rascunho in rascunhos.Where(r => r.AnimalId == localAnimalId))
        {
            var remapeado = rascunho with
            {
                AnimalId = remoteAnimalId,
                DadosFicha = rascunho.DadosFicha with { AnimalId = remoteAnimalId },
                AtualizadoEmUtc = DateTime.UtcNow
            };
            await _offlineDb.SalvarRascunhoAsync(remapeado, cancellationToken);
        }
    }
}
