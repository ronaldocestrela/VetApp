using VetApp.Client.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Offline;

/// <summary>
/// Testes unitários em xUnit para <see cref="OfflineSyncService"/>, validando sincronização da fila offline,
/// preservação em caso de HTTP 401 (ADR-0003), modo offline e registro de erro de negócio.
/// </summary>
public sealed class OfflineSyncServiceXUnitTests
{
    /// <summary>
    /// Garante que rascunhos <see cref="StatusSincronizacao.PendenteEnvio"/> são enviados com sucesso
    /// e atualizados para <see cref="StatusSincronizacao.Sincronizado"/> com <c>AtendimentoRemotoId</c>.
    /// </summary>
    [Fact]
    public async Task SincronizarPendentesAsync_OnlineComSucesso_DeveMarcarComoSincronizado()
    {
        var vetId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        var remotoId = Guid.NewGuid();

        var db = new InMemoryOfflineDatabaseService();
        var rascunho = CriarRascunho(vetId, animalId, StatusSincronizacao.PendenteEnvio);
        await db.SalvarRascunhoAsync(rascunho);

        var api = new FakeAtendimentoClinicoApiClient(_ => Result.Success(CriarDetalhe(remotoId, animalId, vetId)));
        var connectivity = new FakeConnectivityService(isOnline: true);
        var prefs = new PreferenciasLocalStorageService(new InMemoryLocalStorageService());

        var sync = new OfflineSyncService(db, api, connectivity, prefs);
        var result = await sync.SincronizarPendentesAsync(vetId);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalProcessados);
        Assert.Equal(1, result.Value.Sincronizados);
        Assert.Equal(0, result.Value.Falhas);
        Assert.False(result.Value.RequerReautenticacao);

        var salvo = await db.ObterRascunhoPorIdAsync(rascunho.LocalId);
        Assert.NotNull(salvo);
        Assert.Equal(StatusSincronizacao.Sincronizado, salvo!.Status);
        Assert.Equal(remotoId, salvo.AtendimentoRemotoId);
        Assert.Null(salvo.UltimoErroSincronizacao);
    }

    /// <summary>
    /// Garante mitigação do ADR-0003: quando a API retorna 401 Unauthorized, preserva o rascunho em
    /// <see cref="StatusSincronizacao.PendenteEnvio"/> e sinaliza <c>RequerReautenticacao = true</c>.
    /// </summary>
    [Fact]
    public async Task SincronizarPendentesAsync_Quando401Unauthorized_DevePreservarRascunhoESinalizarReautenticacao()
    {
        var vetId = Guid.NewGuid();
        var animalId = Guid.NewGuid();

        var db = new InMemoryOfflineDatabaseService();
        var rascunho = CriarRascunho(vetId, animalId, StatusSincronizacao.PendenteEnvio);
        await db.SalvarRascunhoAsync(rascunho);

        var api = new FakeAtendimentoClinicoApiClient(_ =>
            Result.Failure<AtendimentoClinicoDetalheDto>(Error.Unauthorized("Auth.Expirado", "Token expirado.")));
        var connectivity = new FakeConnectivityService(isOnline: true);
        var prefs = new PreferenciasLocalStorageService(new InMemoryLocalStorageService());

        var sync = new OfflineSyncService(db, api, connectivity, prefs);
        var result = await sync.SincronizarPendentesAsync(vetId);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.RequerReautenticacao);
        Assert.Equal(0, result.Value.Sincronizados);
        Assert.Equal(1, result.Value.Falhas);

        var salvo = await db.ObterRascunhoPorIdAsync(rascunho.LocalId);
        Assert.NotNull(salvo);
        Assert.Equal(StatusSincronizacao.PendenteEnvio, salvo!.Status);
        Assert.NotNull(salvo.UltimoErroSincronizacao);
    }

    /// <summary>
    /// Garante que quando o dispositivo está offline, a sincronização retorna falha controlada sem perder rascunhos.
    /// </summary>
    [Fact]
    public async Task SincronizarPendentesAsync_QuandoOffline_DeveRetornarFalhaEPreservarFila()
    {
        var vetId = Guid.NewGuid();
        var db = new InMemoryOfflineDatabaseService();
        var rascunho = CriarRascunho(vetId, Guid.NewGuid(), StatusSincronizacao.PendenteEnvio);
        await db.SalvarRascunhoAsync(rascunho);

        var api = new FakeAtendimentoClinicoApiClient(_ => throw new InvalidOperationException("Não deveria chamar API offline."));
        var connectivity = new FakeConnectivityService(isOnline: false);
        var prefs = new PreferenciasLocalStorageService(new InMemoryLocalStorageService());

        var sync = new OfflineSyncService(db, api, connectivity, prefs);
        var result = await sync.SincronizarPendentesAsync(vetId);

        Assert.True(result.IsFailure);
        Assert.Equal(AtendimentoClinicoApiClient.CodigoErroRedeOffline, result.Error.Code);

        var pendentes = await db.ContarRascunhosPorStatusAsync(vetId, StatusSincronizacao.PendenteEnvio);
        Assert.Equal(1, pendentes);
    }

    /// <summary>
    /// Garante que um animal cadastrado offline é sincronizado antes das fichas clínicas,
    /// remapeando o <c>LocalAnimalId</c> para o <c>AnimalId</c> remoto no rascunho de atendimento.
    /// </summary>
    [Fact]
    public async Task SincronizarPendentesAsync_AnimalOfflineComRascunhoClinico_DeveSincronizarERemapearAnimalId()
    {
        var vetId = Guid.NewGuid();
        var localAnimalId = Guid.NewGuid();
        var remoteAnimalId = Guid.NewGuid();
        var remotePropId = Guid.NewGuid();
        var remoteAtendimentoId = Guid.NewGuid();

        var db = new InMemoryOfflineDatabaseService();
        var animalOffline = new AnimalPendenteOfflineDto(
            LocalAnimalId: localAnimalId,
            VeterinarioId: vetId,
            DadosAnimal: new CriarAnimalPeloVeterinarioRequest(
                Nome: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Crioulo",
                IdadeMeses: 48,
                TamanhoCm: 148m,
                PesoKg: 430m,
                Alimentacao: null,
                AmbienteVive: null,
                Proprietario: new ProprietarioPendenteRequest("Carlos Produtor", "(62) 99999-1234")),
            NomeProprietarioExibicao: "Carlos Produtor",
            Status: StatusSincronizacao.PendenteEnvio,
            AtualizadoEmUtc: DateTime.UtcNow);

        await db.SalvarAnimalPendenteAsync(animalOffline);

        var rascunho = CriarRascunho(vetId, localAnimalId, StatusSincronizacao.PendenteEnvio);
        await db.SalvarRascunhoAsync(rascunho);

        Guid? animalIdRecebidoNaFicha = null;
        var atendimentoApi = new FakeAtendimentoClinicoApiClient(req =>
        {
            animalIdRecebidoNaFicha = req.AnimalId;
            return Result.Success(CriarDetalhe(remoteAtendimentoId, req.AnimalId, vetId));
        });
        var animaisApi = new FakeAnimaisApiClient(_ => Result.Success(new AnimalDto(
            Id: remoteAnimalId,
            ProprietarioId: remotePropId,
            Nome: "Trovão",
            Especie: EspecieAnimal.Equino,
            Raca: "Crioulo",
            IdadeMeses: 48,
            TamanhoCm: 148m,
            PesoKg: 430m,
            Alimentacao: null,
            AmbienteVive: null,
            Ativo: true,
            DataCadastroUtc: DateTime.UtcNow,
            DataAtualizacaoUtc: DateTime.UtcNow,
            CadastradoPorVeterinarioId: vetId,
            ProprietarioCadastroPendente: true)));

        var sync = new OfflineSyncService(
            db,
            atendimentoApi,
            new FakeConnectivityService(isOnline: true),
            new PreferenciasLocalStorageService(new InMemoryLocalStorageService()),
            animaisApi);

        var result = await sync.SincronizarPendentesAsync(vetId);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Sincronizados);
        Assert.Equal(0, result.Value.Falhas);
        Assert.Equal(remoteAnimalId, animalIdRecebidoNaFicha);

        var animalSalvo = await db.ObterAnimalPendentePorIdAsync(localAnimalId);
        Assert.NotNull(animalSalvo);
        Assert.Equal(StatusSincronizacao.Sincronizado, animalSalvo!.Status);
        Assert.Equal(remoteAnimalId, animalSalvo.AnimalRemotoId);

        var rascunhoSalvo = await db.ObterRascunhoPorIdAsync(rascunho.LocalId);
        Assert.NotNull(rascunhoSalvo);
        Assert.Equal(StatusSincronizacao.Sincronizado, rascunhoSalvo!.Status);
        Assert.Equal(remoteAnimalId, rascunhoSalvo.AnimalId);
    }

    /// <summary>
    /// Garante que quando o servidor retorna 409 Conflict (proprietário já possui conta ativa),
    /// o animal offline é pausado em <see cref="StatusSincronizacao.Conflito"/> e a ficha clínica vinculada é preservada sem perda de dados.
    /// </summary>
    [Fact]
    public async Task SincronizarPendentesAsync_ConflitoNoAnimalOffline_DevePausarEmConflitoEPreservarFichaClinica()
    {
        var vetId = Guid.NewGuid();
        var localAnimalId = Guid.NewGuid();

        var db = new InMemoryOfflineDatabaseService();
        var animalOffline = new AnimalPendenteOfflineDto(
            LocalAnimalId: localAnimalId,
            VeterinarioId: vetId,
            DadosAnimal: new CriarAnimalPeloVeterinarioRequest(
                Nome: "Mimosa",
                Especie: EspecieAnimal.Bovino,
                Raca: "Nelore",
                IdadeMeses: 30,
                TamanhoCm: null,
                PesoKg: 420m,
                Alimentacao: null,
                AmbienteVive: null,
                Proprietario: new ProprietarioPendenteRequest("Dono Já Ativo", "(11) 98888-7777")),
            NomeProprietarioExibicao: "Dono Já Ativo",
            Status: StatusSincronizacao.PendenteEnvio,
            AtualizadoEmUtc: DateTime.UtcNow);

        await db.SalvarAnimalPendenteAsync(animalOffline);

        var rascunho = CriarRascunho(vetId, localAnimalId, StatusSincronizacao.PendenteEnvio);
        await db.SalvarRascunhoAsync(rascunho);

        var atendimentoApiChamado = false;
        var atendimentoApi = new FakeAtendimentoClinicoApiClient(_ =>
        {
            atendimentoApiChamado = true;
            throw new InvalidOperationException("Não deveria enviar ficha de animal em conflito.");
        });
        var animaisApi = new FakeAnimaisApiClient(_ => Result.Failure<AnimalDto>(
            Error.Conflict("Identidade.ProprietarioJaCadastrado", "Este proprietário já possui conta ativa no VetApp.")));

        var sync = new OfflineSyncService(
            db,
            atendimentoApi,
            new FakeConnectivityService(isOnline: true),
            new PreferenciasLocalStorageService(new InMemoryLocalStorageService()),
            animaisApi);

        var result = await sync.SincronizarPendentesAsync(vetId);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Sincronizados);
        Assert.Equal(1, result.Value.Conflitos);
        Assert.Equal(1, result.Value.Falhas);
        Assert.False(atendimentoApiChamado);

        var animalSalvo = await db.ObterAnimalPendentePorIdAsync(localAnimalId);
        Assert.NotNull(animalSalvo);
        Assert.Equal(StatusSincronizacao.Conflito, animalSalvo!.Status);
        Assert.Contains("conta ativa", animalSalvo.UltimoErroSincronizacao);

        // Rascunho clínico permanece íntegro aguardando resolução do conflito.
        var rascunhoSalvo = await db.ObterRascunhoPorIdAsync(rascunho.LocalId);
        Assert.NotNull(rascunhoSalvo);
        Assert.Equal(StatusSincronizacao.PendenteEnvio, rascunhoSalvo!.Status);
    }

    /// <summary>
    /// Garante que rascunhos ainda em edição (<see cref="StatusSincronizacao.Rascunho"/>) não são enviados na fila automática.
    /// </summary>
    [Fact]
    public async Task SincronizarPendentesAsync_DeveIgnorarRascunhosEmEdicao()
    {
        var vetId = Guid.NewGuid();
        var db = new InMemoryOfflineDatabaseService();
        await db.SalvarRascunhoAsync(CriarRascunho(vetId, Guid.NewGuid(), StatusSincronizacao.Rascunho));

        var api = new FakeAtendimentoClinicoApiClient(_ => throw new InvalidOperationException("Não deveria enviar rascunho em edição."));
        var connectivity = new FakeConnectivityService(isOnline: true);
        var prefs = new PreferenciasLocalStorageService(new InMemoryLocalStorageService());

        var sync = new OfflineSyncService(db, api, connectivity, prefs);
        var result = await sync.SincronizarPendentesAsync(vetId);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.TotalProcessados);
    }

    private static RascunhoAtendimentoOfflineDto CriarRascunho(Guid vetId, Guid animalId, StatusSincronizacao status) =>
        new(
            LocalId: Guid.NewGuid(),
            VeterinarioId: vetId,
            AnimalId: animalId,
            NomeAnimal: "Trovão",
            EspecieAnimal: EspecieAnimal.Equino,
            NomeProprietario: "Carlos Fazenda",
            DadosFicha: new CriarAtendimentoClinicoRequest(
                AnimalId: animalId,
                DataAtendimentoUtc: new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc),
                QueixaPrincipal: "Claudicação leve em campo",
                HistoricoMedicoPregresso: null,
                FormaContencao: null,
                Temperamento: null,
                NivelConsciencia: null,
                Postura: null,
                EstadoNutricional: null,
                FrequenciaCardiacaBpm: null,
                ClassificacaoFC: null,
                FrequenciaRespiratoriaMpm: null,
                ClassificacaoFR: null,
                TemperaturaCelsius: null,
                ClassificacaoTemp: null,
                Hidratacao: null,
                Mucosa: null,
                GloboOcular: null,
                Comportamento: null,
                TempoPreenchimentoCapilar: null,
                Pulso: null,
                ExamesSistemas: null,
                SuspeitaClinica: null,
                ExamesComplementares: null,
                Prognostico: null,
                PrescricaoTratamentos: null),
            Status: status,
            AtualizadoEmUtc: DateTime.UtcNow);

    private static AtendimentoClinicoDetalheDto CriarDetalhe(Guid id, Guid animalId, Guid vetId) =>
        new(
            Id: id,
            AnimalId: animalId,
            NomeAnimal: "Trovão",
            EspecieAnimal: EspecieAnimal.Equino,
            RacaAnimal: "Mangalarga",
            NomeProprietario: "Carlos Fazenda",
            VeterinarioId: vetId,
            NomeVeterinario: "Dra. Clara",
            CrmvVeterinario: "12345",
            UfCrmvVeterinario: "MG",
            DataAtendimentoUtc: DateTime.UtcNow,
            DataCadastroUtc: DateTime.UtcNow,
            QueixaPrincipal: "Claudicação leve em campo",
            HistoricoMedicoPregresso: null,
            FormaContencao: null,
            Temperamento: null,
            NivelConsciencia: null,
            Postura: null,
            EstadoNutricional: null,
            FrequenciaCardiacaBpm: null,
            ClassificacaoFC: null,
            FrequenciaRespiratoriaMpm: null,
            ClassificacaoFR: null,
            TemperaturaCelsius: null,
            ClassificacaoTemp: null,
            Hidratacao: null,
            Mucosa: null,
            GloboOcular: null,
            Comportamento: null,
            TempoPreenchimentoCapilar: null,
            Pulso: null,
            ExamesSistemas: [],
            SuspeitaClinica: null,
            ExamesComplementares: null,
            Prognostico: null,
            PrescricaoTratamentos: null);

    private sealed class InMemoryOfflineDatabaseService : IOfflineDatabaseService
    {
        private readonly Dictionary<Guid, RascunhoAtendimentoOfflineDto> _rascunhos = [];
        private readonly Dictionary<Guid, List<PacienteCacheOfflineDto>> _pacientes = [];
        private readonly Dictionary<Guid, AnimalPendenteOfflineDto> _animaisPendentes = [];
        private readonly Dictionary<Guid, List<ProprietarioPendenteDto>> _proprietariosPendentes = [];

        public Task SalvarCachePacientesAsync(Guid veterinarioId, IReadOnlyList<PacienteCacheOfflineDto> pacientes, CancellationToken cancellationToken = default)
        {
            _pacientes[veterinarioId] = pacientes.ToList();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<PacienteCacheOfflineDto>> ListarCachePacientesAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PacienteCacheOfflineDto>>(_pacientes.TryGetValue(veterinarioId, out var l) ? l : []);

        public Task<PacienteCacheOfflineDto?> ObterPacienteCacheAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(_pacientes.TryGetValue(veterinarioId, out var l) ? l.FirstOrDefault(p => p.AnimalId == animalId) : null);

        public Task SalvarRascunhoAsync(RascunhoAtendimentoOfflineDto rascunho, CancellationToken cancellationToken = default)
        {
            _rascunhos[rascunho.LocalId] = rascunho;
            return Task.CompletedTask;
        }

        public Task<RascunhoAtendimentoOfflineDto?> ObterRascunhoPorIdAsync(Guid localId, CancellationToken cancellationToken = default)
            => Task.FromResult(_rascunhos.TryGetValue(localId, out var r) ? r : null);

        public Task<IReadOnlyList<RascunhoAtendimentoOfflineDto>> ListarRascunhosAsync(Guid veterinarioId, StatusSincronizacao? filtroStatus = null, CancellationToken cancellationToken = default)
        {
            var query = _rascunhos.Values.Where(r => r.VeterinarioId == veterinarioId);
            if (filtroStatus.HasValue)
            {
                query = query.Where(r => r.Status == filtroStatus.Value);
            }

            return Task.FromResult<IReadOnlyList<RascunhoAtendimentoOfflineDto>>(query.ToList());
        }

        public Task RemoverRascunhoAsync(Guid localId, CancellationToken cancellationToken = default)
        {
            _rascunhos.Remove(localId);
            return Task.CompletedTask;
        }

        public Task<int> ContarRascunhosPorStatusAsync(Guid veterinarioId, StatusSincronizacao status, CancellationToken cancellationToken = default)
            => Task.FromResult(_rascunhos.Values.Count(r => r.VeterinarioId == veterinarioId && r.Status == status));

        public Task SalvarAnimalPendenteAsync(AnimalPendenteOfflineDto animal, CancellationToken cancellationToken = default)
        {
            _animaisPendentes[animal.LocalAnimalId] = animal;
            return Task.CompletedTask;
        }

        public Task<AnimalPendenteOfflineDto?> ObterAnimalPendentePorIdAsync(Guid localAnimalId, CancellationToken cancellationToken = default)
            => Task.FromResult(_animaisPendentes.TryGetValue(localAnimalId, out var a) ? a : null);

        public Task<IReadOnlyList<AnimalPendenteOfflineDto>> ListarAnimaisPendentesAsync(Guid veterinarioId, StatusSincronizacao? filtroStatus = null, CancellationToken cancellationToken = default)
        {
            var query = _animaisPendentes.Values.Where(a => a.VeterinarioId == veterinarioId);
            if (filtroStatus.HasValue)
            {
                query = query.Where(a => a.Status == filtroStatus.Value);
            }

            return Task.FromResult<IReadOnlyList<AnimalPendenteOfflineDto>>(query.ToList());
        }

        public Task RemoverAnimalPendenteAsync(Guid localAnimalId, CancellationToken cancellationToken = default)
        {
            _animaisPendentes.Remove(localAnimalId);
            return Task.CompletedTask;
        }

        public Task SalvarCacheProprietariosPendentesAsync(Guid veterinarioId, IReadOnlyList<ProprietarioPendenteDto> proprietarios, CancellationToken cancellationToken = default)
        {
            _proprietariosPendentes[veterinarioId] = proprietarios.ToList();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ProprietarioPendenteDto>> ListarCacheProprietariosPendentesAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ProprietarioPendenteDto>>(_proprietariosPendentes.TryGetValue(veterinarioId, out var l) ? l : []);

        public Task LimparDadosVeterinarioAsync(Guid veterinarioId, bool incluirRascunhosNaoSincronizados, CancellationToken cancellationToken = default)
        {
            _pacientes.Remove(veterinarioId);
            _proprietariosPendentes.Remove(veterinarioId);
            foreach (var key in _rascunhos.Where(kv => kv.Value.VeterinarioId == veterinarioId
                && (incluirRascunhosNaoSincronizados || kv.Value.Status == StatusSincronizacao.Sincronizado)).Select(kv => kv.Key).ToList())
            {
                _rascunhos.Remove(key);
            }

            foreach (var key in _animaisPendentes.Where(kv => kv.Value.VeterinarioId == veterinarioId
                && (incluirRascunhosNaoSincronizados || kv.Value.Status == StatusSincronizacao.Sincronizado)).Select(kv => kv.Key).ToList())
            {
                _animaisPendentes.Remove(key);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FakeAnimaisApiClient(Func<CriarAnimalPeloVeterinarioRequest, Result<AnimalDto>> onCriar)
        : IAnimaisApiClient
    {
        public Task<Result<AnimalDto>> CriarPeloVeterinarioAsync(CriarAnimalPeloVeterinarioRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(onCriar(request));

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>([]));
    }

    private sealed class FakeAtendimentoClinicoApiClient(Func<CriarAtendimentoClinicoRequest, Result<AtendimentoClinicoDetalheDto>> onCriar)
        : IAtendimentoClinicoApiClient
    {
        public Task<Result<AtendimentoClinicoDetalheDto>> CriarAsync(CriarAtendimentoClinicoRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(onCriar(request));

        public Task<Result<IReadOnlyList<AtendimentoClinicoResumoDto>>> ListarPorAnimalAsync(Guid animalId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<Result<AtendimentoClinicoDetalheDto>> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<Result<(byte[] Conteudo, string NomeArquivo)>> BaixarPdfAsync(Guid id, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    private sealed class FakeConnectivityService(bool isOnline) : IConnectivityService
    {
        public bool IsOnline { get; } = isOnline;
        public event Func<bool, Task>? ConnectivityChanged { add { } remove { } }
        public Task InitializeAsync() => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class InMemoryLocalStorageService : ILocalStorageService
    {
        private readonly Dictionary<string, string> _store = [];

        public ValueTask<string?> GetItemAsync(string key, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(_store.TryGetValue(key, out var v) ? v : null);

        public ValueTask SetItemAsync(string key, string value, CancellationToken cancellationToken = default)
        {
            _store[key] = value;
            return ValueTask.CompletedTask;
        }

        public ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default)
        {
            _store.Remove(key);
            return ValueTask.CompletedTask;
        }
    }
}
