using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Modules.Agenda.Data;
using VetApp.Modules.Agenda.Data.Entities;
using VetApp.Modules.Agenda.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Agenda;

/// <summary>
/// Testes unitários em NUnit para o <see cref="AgendaService"/> cobrindo isolamento por usuário,
/// validação de vínculo animal/proprietário, resiliência da sincronização Google Calendar,
/// renovação de tokens OAuth e proteção anti-CSRF do parâmetro <c>state</c>.
/// </summary>
[TestFixture]
public sealed class AgendaServiceNUnitTests
{
    private static readonly GoogleCalendarSettings SettingsValidas = new(
        ClientId: "client-id-nunit",
        ClientSecret: "client-secret-nunit",
        RedirectUri: "https://localhost:7145/api/v1/agenda/google/callback",
        TokenEncryptionKey: "chave-secreta-aes-256-gcm-nunit-32-bytes!");

    private SqliteConnection _connection = null!;
    private AgendaDbContext _dbContext = null!;
    private FakeTimeProvider _timeProvider = null!;
    private StubGoogleCalendarClient _googleClient = null!;
    private AesGcmTokenCryptoService _tokenCrypto = null!;
    private AgendaService _service = null!;

    private Guid _vetId;
    private Guid _outroVetId;
    private Guid _propId;
    private Guid _outroPropId;
    private Guid _animalDoPropId;
    private Guid _animalDoOutroPropId;
    private Guid _animalSemAcessoId;

    /// <summary>
    /// Inicializa banco SQLite em memória isolado e stubs determinísticos antes de cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AgendaDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AgendaDbContext(options);
        _dbContext.Database.EnsureCreated();

        _vetId = Guid.NewGuid();
        _outroVetId = Guid.NewGuid();
        _propId = Guid.NewGuid();
        _outroPropId = Guid.NewGuid();
        _animalDoPropId = Guid.NewGuid();
        _animalDoOutroPropId = Guid.NewGuid();
        _animalSemAcessoId = Guid.NewGuid();

        _timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        _googleClient = new StubGoogleCalendarClient(_timeProvider);
        _tokenCrypto = new AesGcmTokenCryptoService(SettingsValidas);

        _service = new AgendaService(
            _dbContext,
            new StubIdentidadeModuleApi(_vetId, _outroVetId, _propId, _outroPropId),
            new StubAnimaisModuleApi(_animalDoPropId, _propId, _animalDoOutroPropId, _outroPropId, _animalSemAcessoId),
            new StubAcessoModuleApi(_vetId, [_animalDoPropId, _animalDoOutroPropId]),
            new IcsCalendarGenerator(_timeProvider),
            _googleClient,
            _tokenCrypto,
            SettingsValidas,
            _timeProvider);
    }

    /// <summary>
    /// Libera o contexto e a conexão SQLite ao final de cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante isolamento estrito: outro veterinário ou outro proprietário não pode consultar, editar,
    /// excluir ou exportar <c>.ics</c> de uma visita de terceiros.
    /// </summary>
    [Test]
    public async Task IsolamentoPorUsuario_TerceirosNaoDevemAcessarOuAlterarVisita()
    {
        var criada = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            AnimalId = _animalDoPropId,
            Titulo = "Avaliação clínica",
            InicioUtc = new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc),
            FimUtc = new DateTime(2026, 12, 24, 11, 0, 0, DateTimeKind.Utc)
        });
        Assert.That(criada.IsSuccess, Is.True);

        var outroVetLista = await _service.ListarVisitasAsync(_outroVetId, isVeterinario: true);
        var outroPropLista = await _service.ListarVisitasAsync(_outroPropId, isVeterinario: false);
        var outroVetDetalhe = await _service.ObterVisitaPorIdAsync(_outroVetId, isVeterinario: true, criada.Value.Id);
        var outroPropIcs = await _service.ExportarIcsAsync(_outroPropId, isVeterinario: false, criada.Value.Id);
        var outroVetExcluir = await _service.ExcluirVisitaAsync(_outroVetId, criada.Value.Id);

        Assert.That(outroVetLista.Value, Is.Empty);
        Assert.That(outroPropLista.Value, Is.Empty);
        Assert.That(outroVetDetalhe.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(outroPropIcs.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(outroVetExcluir.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que vincular um animal pertencente a outro proprietário ou sem autorização falha tanto na criação quanto na edição.
    /// </summary>
    [Test]
    public async Task CriarEAtualizarVisita_ComAnimalIncompativelOuSemAcesso_DeveFalhar()
    {
        var inicio = new DateTime(2026, 12, 24, 14, 0, 0, DateTimeKind.Utc);
        var fim = inicio.AddHours(1);

        var semAcesso = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            AnimalId = _animalSemAcessoId,
            Titulo = "Retorno sem acesso",
            InicioUtc = inicio,
            FimUtc = fim
        });
        Assert.That(semAcesso.IsFailure, Is.True);
        Assert.That(semAcesso.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        var outroDono = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            AnimalId = _animalDoOutroPropId,
            Titulo = "Retorno animal outro dono",
            InicioUtc = inicio,
            FimUtc = fim
        });
        Assert.That(outroDono.IsFailure, Is.True);
        Assert.That(outroDono.Error.Code, Is.EqualTo("Agenda.AnimalProprietarioIncompativel"));

        var valida = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            AnimalId = _animalDoPropId,
            Titulo = "Visita válida",
            InicioUtc = inicio,
            FimUtc = fim
        });
        Assert.That(valida.IsSuccess, Is.True);

        var updateSemAcesso = await _service.AtualizarVisitaAsync(_vetId, valida.Value.Id, new AtualizarAgendamentoVisitaRequest
        {
            AnimalId = _animalSemAcessoId,
            Titulo = "Editado",
            InicioUtc = inicio.AddHours(1),
            FimUtc = fim.AddHours(1)
        });
        Assert.That(updateSemAcesso.IsFailure, Is.True);
        Assert.That(updateSemAcesso.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        var updateOutroDono = await _service.AtualizarVisitaAsync(_vetId, valida.Value.Id, new AtualizarAgendamentoVisitaRequest
        {
            AnimalId = _animalDoOutroPropId,
            Titulo = "Editado",
            InicioUtc = inicio.AddHours(1),
            FimUtc = fim.AddHours(1)
        });
        Assert.That(updateOutroDono.IsFailure, Is.True);
        Assert.That(updateOutroDono.Error.Code, Is.EqualTo("Agenda.AnimalProprietarioIncompativel"));
    }

    /// <summary>
    /// Garante resiliência na sincronização Google Calendar: falha externa não bloqueia a persistência local,
    /// retorna aviso não bloqueante e permite re-sincronizar depois (inclusive removendo evento quando cancelada).
    /// </summary>
    [Test]
    public async Task SincronizacaoGoogle_FalhaExternaNaoBloqueiaLocalERetentativaManualFuncionaInclusiveCancelada()
    {
        await ConectarGoogleAsync(_vetId, "access-1", "refresh-1");

        // Simula indisponibilidade externa na criação
        _googleClient.FalharCriarOuAtualizar = true;

        var criada = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            Titulo = "Visita com Google fora do ar",
            InicioUtc = new DateTime(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc),
            FimUtc = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc)
        });

        Assert.That(criada.IsSuccess, Is.True);
        Assert.That(criada.Value.GoogleEventId, Is.Null);
        Assert.That(criada.Value.AvisoSincronizacaoGoogle, Does.Contain("salvo localmente"));

        // Google volta ao ar -> re-sincronização manual cria evento
        _googleClient.FalharCriarOuAtualizar = false;
        var resync = await _service.SincronizarVisitaGoogleAsync(_vetId, criada.Value.Id);
        Assert.That(resync.IsSuccess, Is.True);
        Assert.That(resync.Value.GoogleEventId, Is.Not.Null.And.Not.Empty);

        // Simula falha ao remover evento durante cancelamento
        _googleClient.FalharExcluir = true;
        var cancelada = await _service.AtualizarStatusVisitaAsync(_vetId, isVeterinario: true, criada.Value.Id, StatusVisita.Cancelada);
        Assert.That(cancelada.IsSuccess, Is.True);
        Assert.That(cancelada.Value.Status, Is.EqualTo(StatusVisita.Cancelada));
        Assert.That(cancelada.Value.GoogleEventId, Is.Not.Null);
        Assert.That(cancelada.Value.AvisoSincronizacaoGoogle, Does.Contain("não foi possível remover"));

        // Google volta ao ar -> re-sincronização manual em visita cancelada deve excluir o evento (e não recriar)
        _googleClient.FalharExcluir = false;
        var resyncCancelada = await _service.SincronizarVisitaGoogleAsync(_vetId, criada.Value.Id);
        Assert.That(resyncCancelada.IsSuccess, Is.True);
        Assert.That(resyncCancelada.Value.GoogleEventId, Is.Null);
        Assert.That(_googleClient.TotalExclusoes, Is.GreaterThanOrEqualTo(1));
    }

    /// <summary>
    /// Garante que access token expirado é renovado automaticamente via refresh token e que a ausência
    /// de refresh token não grava o access token como refresh token nem falha silenciosamente.
    /// </summary>
    [Test]
    public async Task RenovacaoTokenGoogle_DeveRenovarQuandoExpiradoEFalharQuandoRefreshAusente()
    {
        // Cenário 1: token expirado com refresh válido -> renova automaticamente
        await ConectarGoogleAsync(_vetId, "access-expirado", "refresh-valido", expiraEm: _timeProvider.GetUtcNow().AddMinutes(-5));

        var visita = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            Titulo = "Visita com renovação",
            InicioUtc = new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc),
            FimUtc = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc)
        });

        Assert.That(visita.IsSuccess, Is.True);
        Assert.That(visita.Value.GoogleEventId, Is.Not.Null);
        Assert.That(_googleClient.TotalRenovacoes, Is.EqualTo(1));

        // Cenário 2: callback sem refresh_token não reutiliza access_token como refresh_token
        await _service.DesconectarGoogleAsync(_vetId);
        _googleClient.RetornarRefreshToken = false;
        var urlResult = _service.GerarUrlConexaoGoogle(_vetId);
        var state = ExtrairState(urlResult.Value.AuthorizationUrl);

        var cb = await _service.ProcessarCallbackGoogleAsync("code-sem-refresh", state);
        Assert.That(cb.IsSuccess, Is.True);

        var integracao = await _dbContext.IntegracoesGoogleCalendar.SingleAsync(i => i.UserId == _vetId);
        Assert.That(integracao.RefreshTokenCriptografado, Is.Empty);

        // Avança o relógio além da expiração -> tentativa de sync deve sinalizar necessidade de reconexão
        _timeProvider.Advance(TimeSpan.FromHours(2));
        var visitaSemRefresh = await _service.CriarVisitaAsync(_vetId, new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = _propId,
            Titulo = "Visita sem refresh",
            InicioUtc = new DateTime(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc),
            FimUtc = new DateTime(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc)
        });

        Assert.That(visitaSemRefresh.IsSuccess, Is.True);
        Assert.That(visitaSemRefresh.Value.AvisoSincronizacaoGoogle, Does.Contain("Reconecte"));
    }

    /// <summary>
    /// Garante que o callback OAuth rejeita <c>state</c> adulterado ou expirado (> 15 minutos).
    /// </summary>
    [Test]
    public async Task ProcessarCallbackGoogleAsync_ComStateAdulteradoOuExpirado_DeveRejeitar()
    {
        var urlResult = _service.GerarUrlConexaoGoogle(_vetId);
        var state = ExtrairState(urlResult.Value.AuthorizationUrl);

        var adulterado = await _service.ProcessarCallbackGoogleAsync("code-1", state[..^4] + "FFFF");
        Assert.That(adulterado.IsFailure, Is.True);
        Assert.That(adulterado.Error.Type, Is.EqualTo(ErrorType.Unauthorized));

        _timeProvider.Advance(TimeSpan.FromMinutes(16));
        var expirado = await _service.ProcessarCallbackGoogleAsync("code-1", state);
        Assert.That(expirado.IsFailure, Is.True);
        Assert.That(expirado.Error.Code, Is.EqualTo("Agenda.StateExpirado"));
    }

    private async Task ConectarGoogleAsync(Guid userId, string accessToken, string refreshToken, DateTimeOffset? expiraEm = null)
    {
        _dbContext.IntegracoesGoogleCalendar.Add(new IntegracaoGoogleCalendar
        {
            UserId = userId,
            AccessTokenCriptografado = _tokenCrypto.Protect(accessToken).Value,
            RefreshTokenCriptografado = string.IsNullOrEmpty(refreshToken) ? string.Empty : _tokenCrypto.Protect(refreshToken).Value,
            ExpiraEmUtc = expiraEm ?? _timeProvider.GetUtcNow().AddHours(1),
            CalendarId = "primary",
            SincronizacaoAtiva = true,
            DataAtualizacaoUtc = _timeProvider.GetUtcNow()
        });
        await _dbContext.SaveChangesAsync();
    }

    private static string ExtrairState(string url)
    {
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query["state"]!;
    }

    private sealed class FakeTimeProvider(DateTimeOffset agora) : TimeProvider
    {
        private DateTimeOffset _agora = agora;
        public override DateTimeOffset GetUtcNow() => _agora;
        public void Advance(TimeSpan delta) => _agora = _agora.Add(delta);
    }

    private sealed class StubGoogleCalendarClient(TimeProvider timeProvider) : IGoogleCalendarClient
    {
        private int _seq;
        public bool FalharCriarOuAtualizar { get; set; }
        public bool FalharExcluir { get; set; }
        public bool RetornarRefreshToken { get; set; } = true;
        public int TotalRenovacoes { get; private set; }
        public int TotalExclusoes { get; private set; }

        public Result<string> ConstruirUrlAutorizacao(string state) =>
            Result.Success($"https://accounts.google.com/o/oauth2/v2/auth?state={Uri.EscapeDataString(state)}");

        public Task<Result<GoogleOAuthTokens>> TrocarCodigoPorTokensAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new GoogleOAuthTokens(
                $"access-{code}",
                RetornarRefreshToken ? $"refresh-{code}" : null,
                timeProvider.GetUtcNow().AddHours(1))));

        public Task<Result<GoogleOAuthTokens>> RenovarAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
        {
            TotalRenovacoes++;
            return Task.FromResult(Result.Success(new GoogleOAuthTokens(
                $"renewed-{refreshToken}",
                refreshToken,
                timeProvider.GetUtcNow().AddHours(1))));
        }

        public Task<Result<string>> CriarOuAtualizarEventoAsync(
            string accessToken,
            string calendarId,
            string? googleEventIdExistente,
            GoogleCalendarEventPayload evento,
            CancellationToken cancellationToken = default)
        {
            if (FalharCriarOuAtualizar)
            {
                return Task.FromResult(Result.Failure<string>(Error.Failure("Agenda.GoogleIndisponivel", "Timeout Google.")));
            }

            return Task.FromResult(Result.Success(googleEventIdExistente ?? $"gcal-{Interlocked.Increment(ref _seq)}"));
        }

        public Task<Result> ExcluirEventoAsync(
            string accessToken,
            string calendarId,
            string googleEventId,
            CancellationToken cancellationToken = default)
        {
            if (FalharExcluir)
            {
                return Task.FromResult(Result.Failure(Error.Failure("Agenda.GoogleIndisponivel", "Erro 503 Google.")));
            }

            TotalExclusoes++;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class StubIdentidadeModuleApi(Guid vetId, Guid outroVetId, Guid propId, Guid outroPropId) : IIdentidadeModuleApi
    {
        private readonly Dictionary<Guid, UsuarioResumoDto> _usuarios = new()
        {
            [vetId] = new UsuarioResumoDto(vetId, "Dra. Ana Vet", "ana@vet.com", TipoPerfilUsuario.Veterinario, VetAppRoles.Veterinario, "12345", "GO"),
            [outroVetId] = new UsuarioResumoDto(outroVetId, "Dr. Bruno Vet", "bruno@vet.com", TipoPerfilUsuario.Veterinario, VetAppRoles.Veterinario, "54321", "GO"),
            [propId] = new UsuarioResumoDto(propId, "Sr. João", "joao@faz.com", TipoPerfilUsuario.Proprietario, VetAppRoles.Proprietario, NomePropriedade: "Fazenda Esperança", Cidade: "Goiânia", Estado: "GO"),
            [outroPropId] = new UsuarioResumoDto(outroPropId, "Sra. Clara", "clara@faz.com", TipoPerfilUsuario.Proprietario, VetAppRoles.Proprietario, NomePropriedade: "Sítio Verde", Cidade: "Anápolis", Estado: "GO")
        };

        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_usuarios.TryGetValue(userId, out var u)
                ? Result.Success(u)
                : Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Usuário não encontrado.")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(
            IReadOnlyCollection<Guid> userIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<Guid, UsuarioResumoDto> dict = userIds
                .Where(_usuarios.ContainsKey)
                .Distinct()
                .ToDictionary(id => id, id => _usuarios[id]);
            return Task.FromResult(Result.Success(dict));
        }

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid veterinarioId, ProprietarioPendenteRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid proprietarioId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(string termo, int limite = 10, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(string identificador, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<string?>> ObterAssinaturaStorageKeyAsync(Guid veterinarioId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success(StatusPlano.Ativo));
    }

    private sealed class StubAnimaisModuleApi(
        Guid animalDoPropId,
        Guid propId,
        Guid animalDoOutroPropId,
        Guid outroPropId,
        Guid animalSemAcessoId) : IAnimaisModuleApi
    {
        private readonly Dictionary<Guid, AnimalResumoDto> _animais = new()
        {
            [animalDoPropId] = new AnimalResumoDto(animalDoPropId, propId, "Trovão", EspecieAnimal.Equino, "Mangalarga", true, PesoKg: 450m),
            [animalDoOutroPropId] = new AnimalResumoDto(animalDoOutroPropId, outroPropId, "Estrela", EspecieAnimal.Bovino, "Nelore", true, PesoKg: 520m),
            [animalSemAcessoId] = new AnimalResumoDto(animalSemAcessoId, propId, "Relâmpago", EspecieAnimal.Equino, "Quarto de Milha", true, PesoKg: 480m)
        };

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_animais.TryGetValue(animalId, out var a)
                ? Result.Success(a)
                : Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = animalIds
                .Where(_animais.ContainsKey)
                .Distinct()
                .Select(id => _animais[id])
                .ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(Guid proprietarioId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result<int>> AtualizarPesosEmLoteAsync(IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Result> VincularFiliacaoCriaAsync(Guid animalCriaId, Guid maeId, Guid? paiId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class StubAcessoModuleApi(Guid vetAutorizadoId, IReadOnlyCollection<Guid> animaisAutorizados) : IAcessoModuleApi
    {
        private readonly HashSet<Guid> _autorizados = [.. animaisAutorizados];

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(veterinarioId == vetAutorizadoId && _autorizados.Contains(animalId)));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            VeterinarioPossuiAcessoAsync(veterinarioId, animalId, cancellationToken);

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>(veterinarioId == vetAutorizadoId ? _autorizados.ToList() : []));

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }
}
