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
/// Testes unitários em NUnit para <see cref="AtendimentoClinicoService.GerarPdfAsync"/>,
/// validando autorização (proprietário dono, veterinário autorizado, revogação e isolamento) e metadados do arquivo PDF.
/// </summary>
[TestFixture]
public sealed class AtendimentoClinicoPdfServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AtendimentoClinicoDbContext _dbContext = null!;
    private FakeAnimaisModuleApi _animaisApi = null!;
    private FakeAcessoModuleApi _acessoApi = null!;
    private FakeIdentidadeModuleApi _identidadeApi = null!;
    private FakeTimeProvider _timeProvider = null!;
    private FakePdfGenerator _pdfGenerator = null!;
    private AtendimentoClinicoService _service = null!;

    private Guid _proprietarioId;
    private Guid _outroProprietarioId;
    private Guid _veterinarioId;
    private Guid _animalId;
    private Guid _atendimentoId;

    /// <summary>
    /// Prepara o banco SQLite em memória e registra um atendimento clínico de base antes de cada teste.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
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
        _animalId = Guid.NewGuid();

        _animaisApi = new FakeAnimaisModuleApi();
        _animaisApi.Adicionar(new AnimalResumoDto(_animalId, _proprietarioId, "Estrela Dourada", EspecieAnimal.Bovino, "Nelore", true));

        _acessoApi = new FakeAcessoModuleApi();
        _acessoApi.Conceder(_veterinarioId, _animalId);

        _identidadeApi = new FakeIdentidadeModuleApi();
        _identidadeApi.Adicionar(new UsuarioResumoDto(_proprietarioId, "João Dono", "joao@fazenda.com", TipoPerfilUsuario.Proprietario, VetAppRoles.Proprietario));
        _identidadeApi.Adicionar(new UsuarioResumoDto(_veterinarioId, "Dra. Clara Vet", "clara@vet.com", TipoPerfilUsuario.Veterinario, VetAppRoles.Veterinario, "54321", "GO"));

        _timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
        _pdfGenerator = new FakePdfGenerator();

        _service = new AtendimentoClinicoService(
            _dbContext,
            _animaisApi,
            _acessoApi,
            _identidadeApi,
            _timeProvider,
            _pdfGenerator);

        var criado = await _service.CriarAsync(
            _veterinarioId,
            new CriarAtendimentoClinicoRequest(
                AnimalId: _animalId,
                DataAtendimentoUtc: new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
                QueixaPrincipal: "Claudicação em membro posterior direito.",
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
                PrescricaoTratamentos: null));

        Assert.That(criado.IsSuccess, Is.True);
        _atendimentoId = criado.Value.Id;
    }

    /// <summary>
    /// Libera recursos após cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante que o proprietário dono do animal consegue gerar o PDF com nome amigável e content-type correto.
    /// </summary>
    [Test]
    public async Task GerarPdfAsync_ProprietarioDono_DeveRetornarPdfComNomeAmigavel()
    {
        var result = await _service.GerarPdfAsync(_atendimentoId, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.ContentType, Is.EqualTo("application/pdf"));
        Assert.That(result.Value.NomeArquivo, Is.EqualTo("atendimento-estrela-dourada-20261220.pdf"));
        Assert.That(result.Value.Conteudo.Length, Is.GreaterThan(0));
    }

    /// <summary>
    /// Garante que o veterinário autorizado consegue gerar o PDF e é bloqueado após revogação.
    /// </summary>
    [Test]
    public async Task GerarPdfAsync_VeterinarioAutorizadoERevogado_DevePermitirDepoisBloquear()
    {
        var permitido = await _service.GerarPdfAsync(_atendimentoId, _veterinarioId, VetAppRoles.Veterinario);
        Assert.That(permitido.IsSuccess, Is.True);

        _acessoApi.Revogar(_veterinarioId, _animalId);

        var revogado = await _service.GerarPdfAsync(_atendimentoId, _veterinarioId, VetAppRoles.Veterinario);
        Assert.That(revogado.IsFailure, Is.True);
        Assert.That(revogado.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que outro proprietário não consegue gerar PDF de animal alheio.
    /// </summary>
    [Test]
    public async Task GerarPdfAsync_OutroProprietario_DeveRetornarForbidden()
    {
        var result = await _service.GerarPdfAsync(_atendimentoId, _outroProprietarioId, VetAppRoles.Proprietario);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que atendimento inexistente retorna NotFound.
    /// </summary>
    [Test]
    public async Task GerarPdfAsync_AtendimentoInexistente_DeveRetornarNotFound()
    {
        var result = await _service.GerarPdfAsync(Guid.NewGuid(), _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.NotFound));
    }

    private sealed class FakePdfGenerator : IAtendimentoClinicoPdfGenerator
    {
        public byte[] GerarPdf(
            AtendimentoClinicoDetalheDto atendimento,
            byte[]? assinaturaRubricaPng = null,
            VetApp.Shared.Contracts.Financeiro.ResumoFinanceiroVisitaDto? resumoFinanceiro = null) => "%PDF-1.4\nFAKE"u8.ToArray();
    }

    private sealed class FakeAnimaisModuleApi : IAnimaisModuleApi
    {
        private readonly Dictionary<Guid, AnimalResumoDto> _itens = [];

        public void Adicionar(AnimalResumoDto animal) => _itens[animal.Id] = animal;

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(_itens.TryGetValue(animalId, out var a)
                ? Result.Success(a)
                : Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = animalIds
                .Where(_itens.ContainsKey)
                .Distinct()
                .Select(id => _itens[id])
                .ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = _itens.Values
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
        private readonly HashSet<(Guid VetId, Guid AnimalId)> _acessos = [];

        public void Conceder(Guid vetId, Guid animalId) => _acessos.Add((vetId, animalId));
        public void Revogar(Guid vetId, Guid animalId) => _acessos.Remove((vetId, animalId));

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(_acessos.Contains((veterinarioId, animalId))));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(_acessos.Contains((veterinarioId, animalId))));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<Guid>>(_acessos.Where(x => x.VetId == veterinarioId).Select(x => x.AnimalId).ToList()));

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default)
        {
            _acessos.Add((veterinarioId, animalId));
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeIdentidadeModuleApi : IIdentidadeModuleApi
    {
        private readonly Dictionary<Guid, UsuarioResumoDto> _usuarios = [];

        public void Adicionar(UsuarioResumoDto u) => _usuarios[u.Id] = u;

        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_usuarios.TryGetValue(userId, out var u)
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

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid veterinarioId, ProprietarioPendenteRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<ProprietarioPendenteDto>(Error.Failure("Stub", "Não configurado.")));

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid proprietarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<ProprietarioPendenteDto>(Error.Failure("Stub", "Não configurado.")));

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>([]));

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>> BuscarVeterinariosAsync(string termo, int limite = 10, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>([]));

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(string identificador, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Não encontrado.")));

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
