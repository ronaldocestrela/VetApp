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
    private const string MensagemTrialExpiradoOffline =
        "Período de teste expirado. Ative seu plano para sincronizar os registros preservados.";

    private readonly IOfflineDatabaseService _offlineDb;
    private readonly IAtendimentoClinicoApiClient _apiClient;
    private readonly IConnectivityService _connectivityService;
    private readonly PreferenciasLocalStorageService _preferenciasService;
    private readonly IAnimaisApiClient? _animaisApiClient;
    private readonly IVacinacaoApiClient? _vacinacaoApiClient;
    private readonly IPesagemOfflineSyncClient? _pesagemSyncClient;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    /// <summary>
    /// Inicializa uma nova instância de <see cref="OfflineSyncService"/>.
    /// </summary>
    /// <param name="offlineDb">Camada de persistência SQLite WASM.</param>
    /// <param name="apiClient">Cliente HTTP do módulo de Atendimento Clínico.</param>
    /// <param name="connectivityService">Serviço de monitoramento de conectividade.</param>
    /// <param name="preferenciasService">Serviço de preferências em LocalStorage.</param>
    /// <param name="animaisApiClient">Cliente HTTP do módulo de Animais para sincronização de animais cadastrados offline.</param>
    /// <param name="vacinacaoApiClient">Cliente HTTP do módulo de Vacinação para sincronização idempotente de vacinas/vermífugos offline.</param>
    /// <param name="pesagemSyncClient">Cliente opcional para sincronização idempotente de pesagens offline.</param>
    public OfflineSyncService(
        IOfflineDatabaseService offlineDb,
        IAtendimentoClinicoApiClient apiClient,
        IConnectivityService connectivityService,
        PreferenciasLocalStorageService preferenciasService,
        IAnimaisApiClient? animaisApiClient = null,
        IVacinacaoApiClient? vacinacaoApiClient = null,
        IPesagemOfflineSyncClient? pesagemSyncClient = null)
    {
        _offlineDb = offlineDb;
        _apiClient = apiClient;
        _connectivityService = connectivityService;
        _preferenciasService = preferenciasService;
        _animaisApiClient = animaisApiClient;
        _vacinacaoApiClient = vacinacaoApiClient;
        _pesagemSyncClient = pesagemSyncClient;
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
        var trialExpirado = false;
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

                    if (EhErroTrialExpirado(envioAnimal.Error))
                    {
                        trialExpirado = true;
                        falhas++;
                        erros.Add("Período de teste expirado (402). Ative seu plano para enviar os registros offline preservados.");
                        await _offlineDb.SalvarAnimalPendenteAsync(
                            animalPendente with { UltimoErroSincronizacao = MensagemTrialExpiradoOffline },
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

            if (requerReautenticacao || trialExpirado || interrompidoPorRede)
            {
                return Result.Success(new ResultadoSincronizacaoDto(
                    TotalProcessados: totalProcessados,
                    Sincronizados: sincronizados,
                    Falhas: falhas,
                    RequerReautenticacao: requerReautenticacao,
                    MensagensErro: erros,
                    Conflitos: conflitos,
                    TrialExpirado: trialExpirado));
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

                // Mitigação ADR-0018: em HTTP 402 preserva o rascunho pendente sem perda de dados até a ativação do plano.
                if (EhErroTrialExpirado(envio.Error))
                {
                    trialExpirado = true;
                    falhas++;
                    erros.Add("Período de teste expirado (402). Ative seu plano para enviar os rascunhos preservados.");
                    await _offlineDb.SalvarRascunhoAsync(
                        rascunho with { UltimoErroSincronizacao = MensagemTrialExpiradoOffline },
                        cancellationToken);
                    break;
                }

                // Se a rede caiu no meio da fila, interrompe preservando o restante como PendenteEnvio.
                if (string.Equals(envio.Error.Code, AtendimentoClinicoApiClient.CodigoErroRedeOffline, StringComparison.Ordinal))
                {
                    interrompidoPorRede = true;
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

            // Etapa 3: sincroniza registros de vacinas/vermífugos offline com idempotência via ClientRequestId.
            if (!requerReautenticacao && !trialExpirado && !interrompidoPorRede && _vacinacaoApiClient is not null)
            {
                var vacinasPendentes = await _offlineDb.ListarVacinasPendentesAsync(
                    veterinarioId,
                    StatusSincronizacao.PendenteEnvio,
                    cancellationToken);

                foreach (var vacina in vacinasPendentes)
                {
                    if (animaisAindaNaoSincronizados.Contains(vacina.AnimalId))
                    {
                        continue;
                    }

                    totalProcessados++;

                    var payloadComIdempotencia = vacina.DadosVacina with { ClientRequestId = vacina.ClientRequestId };
                    var envioVacina = await _vacinacaoApiClient.RegistrarAsync(
                        vacina.AnimalId,
                        payloadComIdempotencia,
                        cancellationToken);

                    if (envioVacina.IsSuccess)
                    {
                        await _offlineDb.SalvarVacinaPendenteAsync(
                            vacina with
                            {
                                Status = StatusSincronizacao.Sincronizado,
                                AtualizadoEmUtc = DateTime.UtcNow,
                                UltimoErroSincronizacao = null,
                                VacinaRemotaId = envioVacina.Value.Id
                            },
                            cancellationToken);
                        sincronizados++;
                        continue;
                    }

                    if (envioVacina.Error.Type == ErrorType.Unauthorized)
                    {
                        requerReautenticacao = true;
                        falhas++;
                        erros.Add("Sessão expirada (401). Faça login novamente para concluir a sincronização das vacinas.");
                        await _offlineDb.SalvarVacinaPendenteAsync(
                            vacina with { UltimoErroSincronizacao = "Sessão expirada. Faça login novamente para enviar." },
                            cancellationToken);
                        break;
                    }

                    if (EhErroTrialExpirado(envioVacina.Error))
                    {
                        trialExpirado = true;
                        falhas++;
                        erros.Add("Período de teste expirado (402). Ative seu plano para sincronizar as vacinas pendentes.");
                        await _offlineDb.SalvarVacinaPendenteAsync(
                            vacina with { UltimoErroSincronizacao = MensagemTrialExpiradoOffline },
                            cancellationToken);
                        break;
                    }

                    if (string.Equals(envioVacina.Error.Code, AtendimentoClinicoApiClient.CodigoErroRedeOffline, StringComparison.Ordinal))
                    {
                        interrompidoPorRede = true;
                        falhas++;
                        erros.Add(envioVacina.Error.Message);
                        break;
                    }

                    falhas++;
                    erros.Add($"{vacina.NomeAnimal} ({vacina.DadosVacina.NomeProduto}): {envioVacina.Error.Message}");
                    await _offlineDb.SalvarVacinaPendenteAsync(
                        vacina with
                        {
                            Status = StatusSincronizacao.Erro,
                            AtualizadoEmUtc = DateTime.UtcNow,
                            UltimoErroSincronizacao = envioVacina.Error.Message
                        },
                        cancellationToken);
                }
            }

            // Etapa 4: sincroniza registros de pesagens offline com idempotência via ClientRequestId (quando cliente estiver disponível).
            if (!requerReautenticacao && !trialExpirado && !interrompidoPorRede && _pesagemSyncClient is not null)
            {
                var pesagensPendentes = await _offlineDb.ListarPesagensPendentesAsync(
                    veterinarioId,
                    StatusSincronizacao.PendenteEnvio,
                    cancellationToken);

                foreach (var pesagem in pesagensPendentes)
                {
                    if (animaisAindaNaoSincronizados.Contains(pesagem.AnimalId))
                    {
                        continue;
                    }

                    totalProcessados++;

                    var envioPesagem = await _pesagemSyncClient.SincronizarPesagemAsync(pesagem, cancellationToken);
                    if (envioPesagem.IsSuccess)
                    {
                        await _offlineDb.SalvarPesagemPendenteAsync(
                            pesagem with
                            {
                                Status = StatusSincronizacao.Sincronizado,
                                AtualizadoEmUtc = DateTime.UtcNow,
                                UltimoErroSincronizacao = null,
                                PesagemRemotaId = envioPesagem.Value
                            },
                            cancellationToken);
                        sincronizados++;
                        continue;
                    }

                    if (envioPesagem.Error.Type == ErrorType.Unauthorized)
                    {
                        requerReautenticacao = true;
                        falhas++;
                        erros.Add("Sessão expirada (401). Faça login novamente para concluir a sincronização das pesagens.");
                        await _offlineDb.SalvarPesagemPendenteAsync(
                            pesagem with { UltimoErroSincronizacao = "Sessão expirada. Faça login novamente para enviar." },
                            cancellationToken);
                        break;
                    }

                    if (EhErroTrialExpirado(envioPesagem.Error))
                    {
                        trialExpirado = true;
                        falhas++;
                        erros.Add("Período de teste expirado (402). Ative seu plano para sincronizar as pesagens pendentes.");
                        await _offlineDb.SalvarPesagemPendenteAsync(
                            pesagem with { UltimoErroSincronizacao = MensagemTrialExpiradoOffline },
                            cancellationToken);
                        break;
                    }

                    if (string.Equals(envioPesagem.Error.Code, AtendimentoClinicoApiClient.CodigoErroRedeOffline, StringComparison.Ordinal))
                    {
                        interrompidoPorRede = true;
                        falhas++;
                        erros.Add(envioPesagem.Error.Message);
                        break;
                    }

                    falhas++;
                    erros.Add($"{pesagem.NomeAnimal} ({pesagem.PesoKg:N1} kg): {envioPesagem.Error.Message}");
                    await _offlineDb.SalvarPesagemPendenteAsync(
                        pesagem with
                        {
                            Status = StatusSincronizacao.Erro,
                            AtualizadoEmUtc = DateTime.UtcNow,
                            UltimoErroSincronizacao = envioPesagem.Error.Message
                        },
                        cancellationToken);
                }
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
                Conflitos: conflitos,
                TrialExpirado: trialExpirado));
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

        var vacinas = await _offlineDb.ListarVacinasPendentesAsync(veterinarioId, null, cancellationToken);
        foreach (var vacina in vacinas.Where(v => v.AnimalId == localAnimalId))
        {
            await _offlineDb.SalvarVacinaPendenteAsync(
                vacina with
                {
                    AnimalId = remoteAnimalId,
                    AtualizadoEmUtc = DateTime.UtcNow
                },
                cancellationToken);
        }

        var pesagens = await _offlineDb.ListarPesagensPendentesAsync(veterinarioId, null, cancellationToken);
        foreach (var pesagem in pesagens.Where(p => p.AnimalId == localAnimalId))
        {
            await _offlineDb.SalvarPesagemPendenteAsync(
                pesagem with
                {
                    AnimalId = remoteAnimalId,
                    AtualizadoEmUtc = DateTime.UtcNow
                },
                cancellationToken);
        }
    }

    private static bool EhErroTrialExpirado(Error error) =>
        error.Type == ErrorType.PaymentRequired
        || string.Equals(error.Code, "TRIAL_EXPIRED", StringComparison.OrdinalIgnoreCase);
}
