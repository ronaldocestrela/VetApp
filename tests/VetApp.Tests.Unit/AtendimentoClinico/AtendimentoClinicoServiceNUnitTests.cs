using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Modules.AtendimentoClinico.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em NUnit para o <see cref="AtendimentoClinicoService"/>, validando autorização via
/// <see cref="IAcessoModuleApi"/>, persistência completa com múltiplos <c>ExameSistema</c> e visibilidade do histórico.
/// </summary>
[TestFixture]
public sealed class AtendimentoClinicoServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AtendimentoClinicoDbContext _dbContext = null!;
    private FakeAnimaisModuleApi _animaisApi = null!;
    private FakeAcessoModuleApi _acessoApi = null!;
    private FakeIdentidadeModuleApi _identidadeApi = null!;
    private FakeTimeProvider _timeProvider = null!;
    private AtendimentoClinicoService _service = null!;

    private Guid _proprietarioId;
    private Guid _outroProprietarioId;
    private Guid _veterinarioId;
    private Guid _veterinarioSemAcessoId;
    private Guid _animalId;

    /// <summary>
    /// Prepara o banco SQLite em memória e os fakes dos contratos inter-módulos antes de cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AtendimentoClinicoDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AtendimentoClinicoDbContext(options);
        _dbContext.Database.EnsureCreated();

        _proprietarioId = Guid.NewGuid();
        _outroProprietarioId = Guid.NewGuid();
        _veterinarioId = Guid.NewGuid();
        _veterinarioSemAcessoId = Guid.NewGuid();
        _animalId = Guid.NewGuid();

        _animaisApi = new FakeAnimaisModuleApi();
        _animaisApi.Adicionar(new AnimalResumoDto(_animalId, _proprietarioId, "Trovão", EspecieAnimal.Equino, "Mangalarga", true));

        _acessoApi = new FakeAcessoModuleApi();
        _acessoApi.Conceder(_veterinarioId, _animalId);

        _identidadeApi = new FakeIdentidadeModuleApi();
        _identidadeApi.Adicionar(new UsuarioResumoDto(_proprietarioId, "Carlos Fazenda", "carlos@fazenda.com", TipoPerfilUsuario.Proprietario, VetAppRoles.Proprietario));
        _identidadeApi.Adicionar(new UsuarioResumoDto(_veterinarioId, "Dra. Marina Vet", "marina@vet.com", TipoPerfilUsuario.Veterinario, VetAppRoles.Veterinario, "12345", "MG"));
        _identidadeApi.Adicionar(new UsuarioResumoDto(_veterinarioSemAcessoId, "Dr. Sem Acesso", "sem@vet.com", TipoPerfilUsuario.Veterinario, VetAppRoles.Veterinario, "99999", "SP"));

        _timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.Zero));

        _service = new AtendimentoClinicoService(
            _dbContext,
            _animaisApi,
            _acessoApi,
            _identidadeApi,
            _timeProvider);
    }

    /// <summary>
    /// Libera o contexto EF Core e a conexão SQLite após cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante bloqueio (403 Forbidden) quando um veterinário sem acesso tenta criar uma ficha clínica.
    /// </summary>
    [Test]
    public async Task CriarAsync_DeveRetornarForbidden_QuandoVeterinarioNaoPossuirAcesso()
    {
        var request = CriarRequestCompleto(_animalId);

        var result = await _service.CriarAsync(_veterinarioSemAcessoId, request);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(result.Error.Code, Is.EqualTo("AtendimentoClinico.AcessoNegado"));
    }

    /// <summary>
    /// Garante bloqueio imediato (403 Forbidden) após a revogação do acesso do veterinário.
    /// </summary>
    [Test]
    public async Task CriarAsync_DeveRetornarForbidden_QuandoAcessoDoVeterinarioForRevogado()
    {
        _acessoApi.Revogar(_veterinarioId, _animalId);

        var result = await _service.CriarAsync(_veterinarioId, CriarRequestCompleto(_animalId));

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante criação e recuperação completa da ficha clínica incluindo múltiplos exames por sistema e metadados enriquecidos.
    /// </summary>
    [Test]
    public async Task CriarEObterPorIdAsync_DevePersistirERecuperarFichaCompletaComMultiplosExamesSistema()
    {
        var criacao = await _service.CriarAsync(_veterinarioId, CriarRequestCompleto(_animalId));

        Assert.That(criacao.IsSuccess, Is.True);
        Assert.That(criacao.Value.AnimalId, Is.EqualTo(_animalId));
        Assert.That(criacao.Value.NomeAnimal, Is.EqualTo("Trovão"));
        Assert.That(criacao.Value.NomeProprietario, Is.EqualTo("Carlos Fazenda"));
        Assert.That(criacao.Value.NomeVeterinario, Is.EqualTo("Dra. Marina Vet"));
        Assert.That(criacao.Value.CrmvVeterinario, Is.EqualTo("12345"));
        Assert.That(criacao.Value.ExamesSistemas, Has.Count.EqualTo(2));

        var consulta = await _service.ObterPorIdAsync(criacao.Value.Id, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(consulta.IsSuccess, Is.True);
        Assert.That(consulta.Value.Id, Is.EqualTo(criacao.Value.Id));
        Assert.That(consulta.Value.QueixaPrincipal, Is.EqualTo("Cólica aguda com sudorese."));
        Assert.That(consulta.Value.TemperaturaCelsius, Is.EqualTo(38.9m));
        Assert.That(consulta.Value.ExamesSistemas.Select(e => e.Sistema),
            Is.EquivalentTo(new[] { SistemaCorporal.Digestorio, SistemaCorporal.Cardiaco }));
    }

    /// <summary>
    /// Garante que o proprietário do animal visualiza o histórico ordenado do mais recente ao mais antigo.
    /// </summary>
    [Test]
    public async Task ListarPorAnimalAsync_DeveRetornarHistoricoOrdenadoParaProprietario()
    {
        var antigo = CriarRequestCompleto(_animalId) with
        {
            DataAtendimentoUtc = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc),
            QueixaPrincipal = "Atendimento antigo"
        };
        var recente = CriarRequestCompleto(_animalId) with
        {
            DataAtendimentoUtc = new DateTime(2026, 12, 19, 15, 30, 0, DateTimeKind.Utc),
            QueixaPrincipal = "Atendimento recente"
        };

        await _service.CriarAsync(_veterinarioId, antigo);
        await _service.CriarAsync(_veterinarioId, recente);

        var historico = await _service.ListarPorAnimalAsync(_animalId, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(historico.IsSuccess, Is.True);
        Assert.That(historico.Value, Has.Count.EqualTo(2));
        Assert.That(historico.Value[0].QueixaPrincipal, Is.EqualTo("Atendimento recente"));
        Assert.That(historico.Value[1].QueixaPrincipal, Is.EqualTo("Atendimento antigo"));
        Assert.That(historico.Value[0].QuantidadeSistemasAvaliados, Is.EqualTo(2));
    }

    /// <summary>
    /// Garante isolamento entre proprietários: Proprietário B não pode consultar histórico do animal do Proprietário A.
    /// </summary>
    [Test]
    public async Task ListarPorAnimalAsync_DeveRetornarForbidden_QuandoProprietarioNaoForDono()
    {
        var result = await _service.ListarPorAnimalAsync(_animalId, _outroProprietarioId, VetAppRoles.Proprietario);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que animal inexistente retorna 404 NotFound.
    /// </summary>
    [Test]
    public async Task CriarAsync_DeveRetornarNotFound_QuandoAnimalNaoExistir()
    {
        var result = await _service.CriarAsync(_veterinarioId, CriarRequestCompleto(Guid.NewGuid()));

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.NotFound));
    }

    /// <summary>
    /// Garante que veterinário com acesso SomenteLeitura pode consultar histórico, mas recebe Forbidden ao registrar novo atendimento.
    /// </summary>
    [Test]
    public async Task CriarAsync_DeveRetornarForbidden_QuandoVeterinarioPossuiSomenteLeitura()
    {
        _acessoApi.Conceder(_veterinarioId, _animalId, VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso.SomenteLeitura);

        var leitura = await _service.ListarPorAnimalAsync(_animalId, _veterinarioId, VetAppRoles.Veterinario);
        Assert.That(leitura.IsSuccess, Is.True);

        var criacao = await _service.CriarAsync(_veterinarioId, CriarRequestCompleto(_animalId));
        Assert.That(criacao.IsFailure, Is.True);
        Assert.That(criacao.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante classificação automática de funções vitais conforme a espécie quando o cliente omite a classificação.
    /// </summary>
    [Test]
    public async Task CriarAsync_DeveClassificarFuncoesVitaisAutomaticamentePorEspecie_QuandoOmitidas()
    {
        // _animalId é Equino (FC normal 28-44, FR normal 8-16, Temp normal 37.5-38.5).
        var request = CriarRequestCompleto(_animalId) with
        {
            FrequenciaCardiacaBpm = 24,
            ClassificacaoFC = null,
            FrequenciaRespiratoriaMpm = 12,
            ClassificacaoFR = null,
            TemperaturaCelsius = 39.2m,
            ClassificacaoTemp = null
        };

        var result = await _service.CriarAsync(_veterinarioId, request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.ClassificacaoFC, Is.EqualTo(ClassificacaoFrequenciaCardiaca.Bradicardia));
        Assert.That(result.Value.ClassificacaoFR, Is.EqualTo(ClassificacaoFrequenciaRespiratoria.Normopneia));
        Assert.That(result.Value.ClassificacaoTemp, Is.EqualTo(ClassificacaoTemperatura.Hipertermia));
    }

    /// <summary>
    /// Garante preservação da classificação manual informada pelo veterinário mesmo quando diverge da faixa fisiológica padrão.
    /// </summary>
    [Test]
    public async Task CriarAsync_DevePreservarClassificacaoManual_QuandoVeterinarioSobrescrever()
    {
        // Equino com FC 36 (seria Normocardia pela faixa), mas veterinário classificou manualmente como Taquicardia.
        var request = CriarRequestCompleto(_animalId) with
        {
            FrequenciaCardiacaBpm = 36,
            ClassificacaoFC = ClassificacaoFrequenciaCardiaca.Taquicardia,
            FrequenciaRespiratoriaMpm = 12,
            ClassificacaoFR = ClassificacaoFrequenciaRespiratoria.Bradipneia,
            TemperaturaCelsius = 38.0m,
            ClassificacaoTemp = ClassificacaoTemperatura.Hipotermia
        };

        var result = await _service.CriarAsync(_veterinarioId, request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.ClassificacaoFC, Is.EqualTo(ClassificacaoFrequenciaCardiaca.Taquicardia));
        Assert.That(result.Value.ClassificacaoFR, Is.EqualTo(ClassificacaoFrequenciaRespiratoria.Bradipneia));
        Assert.That(result.Value.ClassificacaoTemp, Is.EqualTo(ClassificacaoTemperatura.Hipotermia));
    }

    /// <summary>
    /// Garante que espécie Outro mantém classificações nulas quando não informadas manualmente.
    /// </summary>
    [Test]
    public async Task CriarAsync_DeveManterClassificacaoNula_QuandoEspecieForOutroEOmitida()
    {
        var outroAnimalId = Guid.NewGuid();
        _animaisApi.Adicionar(new AnimalResumoDto(outroAnimalId, _proprietarioId, "Lama", EspecieAnimal.Outro, null, true));
        _acessoApi.Conceder(_veterinarioId, outroAnimalId);

        var request = CriarRequestCompleto(outroAnimalId) with
        {
            FrequenciaCardiacaBpm = 70,
            ClassificacaoFC = null,
            FrequenciaRespiratoriaMpm = 20,
            ClassificacaoFR = null,
            TemperaturaCelsius = 38.5m,
            ClassificacaoTemp = null
        };

        var result = await _service.CriarAsync(_veterinarioId, request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.ClassificacaoFC, Is.Null);
        Assert.That(result.Value.ClassificacaoFR, Is.Null);
        Assert.That(result.Value.ClassificacaoTemp, Is.Null);
    }

    /// <summary>
    /// Garante persistência e recuperação de exames dos sistemas Gênito-urinário e Reprodutor simultaneamente.
    /// </summary>
    [Test]
    public async Task CriarAsync_DevePersistirERecuperarSistemaReprodutorEGenitoUrinario()
    {
        var request = CriarRequestCompleto(_animalId) with
        {
            ExamesSistemas =
            [
                new ExameSistemaRequest(SistemaCorporal.GenitoUrinario, "Urina límpida", null, null, null),
                new ExameSistemaRequest(SistemaCorporal.Reprodutor, "Sem secreção vulvar", null, "Ovários simétricos", null)
            ]
        };

        var criacao = await _service.CriarAsync(_veterinarioId, request);

        Assert.That(criacao.IsSuccess, Is.True);
        Assert.That(criacao.Value.ExamesSistemas.Select(e => e.Sistema),
            Is.EquivalentTo(new[] { SistemaCorporal.GenitoUrinario, SistemaCorporal.Reprodutor }));
    }

    private static CriarAtendimentoClinicoRequest CriarRequestCompleto(Guid animalId) => new(
        AnimalId: animalId,
        DataAtendimentoUtc: null,
        QueixaPrincipal: "Cólica aguda com sudorese.",
        HistoricoMedicoPregresso: "Mudança recente de ração concentrada.",
        FormaContencao: "Cabresto em tronco",
        Temperamento: Temperamento.Inseguro,
        NivelConsciencia: NivelConsciencia.Alerta,
        Postura: Postura.Anormal,
        EstadoNutricional: EstadoNutricional.Regular,
        FrequenciaCardiacaBpm: 62,
        ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Taquicardia,
        FrequenciaRespiratoriaMpm: 24,
        ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Taquipneia,
        TemperaturaCelsius: 38.9m,
        ClassificacaoTemp: ClassificacaoTemperatura.Hipertermia,
        Hidratacao: "Desidratação leve (6%)",
        Mucosa: "Congesta",
        GloboOcular: "Levemente retraído",
        Comportamento: "Olhando para o flanco",
        TempoPreenchimentoCapilar: "3 segundos",
        Pulso: "Acelerado",
        ExamesSistemas:
        [
            new ExameSistemaRequest(SistemaCorporal.Digestorio, "Distensão abdominal leve", "Hipomotilidade cecal", "Sensibilidade abdominal", "Timpanismo discreto"),
            new ExameSistemaRequest(SistemaCorporal.Cardiaco, null, "Taquicardia sem sopros", null, null)
        ],
        SuspeitaClinica: "Compactação de cólon maior",
        ExamesComplementares: "Hemograma e lactato sérico",
        Prognostico: "Reservado",
        PrescricaoTratamentos: "Fluidoterapia com Ringer Lactato + Flunixin Meglumine 1,1 mg/kg IV.");

    private sealed class FakeAnimaisModuleApi : IAnimaisModuleApi
    {
        private readonly Dictionary<Guid, AnimalResumoDto> _animais = [];

        public void Adicionar(AnimalResumoDto animal) => _animais[animal.Id] = animal;

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(_animais.TryGetValue(animalId, out var animal)
                ? Result.Success(animal)
                : Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(IReadOnlyCollection<Guid> animalIds, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = animalIds
                .Where(_animais.ContainsKey)
                .Select(id => _animais[id])
                .ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(Guid proprietarioId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = _animais.Values
                .Where(a => a.ProprietarioId == proprietarioId && a.Ativo)
                .ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<int>> AtualizarPesosEmLoteAsync(
            IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(pesosPorAnimalId.Count));

        public Task<Result> VincularFiliacaoCriaAsync(
            Guid animalCriaId,
            Guid maeId,
            Guid? paiId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FakeAcessoModuleApi : IAcessoModuleApi
    {
        private readonly Dictionary<(Guid VetId, Guid AnimalId), VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso> _acessos = [];

        public void Conceder(Guid vetId, Guid animalId, VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso nivel = VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso.EdicaoTotal)
            => _acessos[(vetId, animalId)] = nivel;
        public void Revogar(Guid vetId, Guid animalId) => _acessos.Remove((vetId, animalId));

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(_acessos.ContainsKey((veterinarioId, animalId))));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(
                _acessos.TryGetValue((veterinarioId, animalId), out var nivel)
                && nivel == VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso.EdicaoTotal));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Guid> ids = _acessos.Keys.Where(a => a.VetId == veterinarioId).Select(a => a.AnimalId).ToList();
            return Task.FromResult(Result.Success(ids));
        }

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default)
        {
            _acessos[(veterinarioId, animalId)] = VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso.EdicaoTotal;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeIdentidadeModuleApi : IIdentidadeModuleApi
    {
        private readonly Dictionary<Guid, UsuarioResumoDto> _usuarios = [];

        public void Adicionar(UsuarioResumoDto usuario) => _usuarios[usuario.Id] = usuario;

        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_usuarios.TryGetValue(userId, out var u)
                ? Result.Success(u)
                : Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Usuário não encontrado.")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<Guid, UsuarioResumoDto> dict = userIds
                .Distinct()
                .Where(_usuarios.ContainsKey)
                .ToDictionary(id => id, id => _usuarios[id]);
            return Task.FromResult(Result.Success(dict));
        }

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid veterinarioId, ProprietarioPendenteRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<ProprietarioPendenteDto>(Error.Failure("Stub", "Não configurado.")));

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid proprietarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<ProprietarioPendenteDto>(Error.Failure("Stub", "Não configurado.")));

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>> BuscarVeterinariosAsync(string termo, int limite = 10, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>([]));

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(string identificador, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>([]));

        public Task<Result<string?>> ObterAssinaturaStorageKeyAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<string?>(null));

        public Task<Result<VetApp.Shared.Contracts.Financeiro.DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<VetApp.Shared.Contracts.Financeiro.DadosPixVeterinarioDto?>(null));

        public Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(StatusPlano.Trial));
    }

    private sealed class FakeTimeProvider(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
