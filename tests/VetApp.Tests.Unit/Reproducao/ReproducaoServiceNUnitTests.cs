using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Reproducao.Data;
using VetApp.Modules.Reproducao.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Reproducao;

/// <summary>
/// Testes unitários NUnit (TDD) para <see cref="ReproducaoService"/> cobrindo previsão automática de parto,
/// permissões de proprietário e veterinário (<c>EdicaoTotal</c> vs <c>SomenteLeitura</c>), agenda de partos previstos
/// e vínculo automático de filiação ao registrar parto com cria.
/// </summary>
[TestFixture]
public sealed class ReproducaoServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private ReproducaoDbContext _dbContext = null!;
    private FakeAnimaisModuleApi _animaisApi = null!;
    private FakeAcessoModuleApi _acessoApi = null!;
    private ReproducaoService _service = null!;
    private Guid _proprietarioId;
    private Guid _vetEdicaoId;
    private Guid _vetLeituraId;
    private Guid _vacaId;
    private Guid _touroId;
    private Guid _bezerroId;

    [SetUp]
    public async Task SetUpAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ReproducaoDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new ReproducaoDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        _proprietarioId = Guid.NewGuid();
        _vetEdicaoId = Guid.NewGuid();
        _vetLeituraId = Guid.NewGuid();
        _vacaId = Guid.NewGuid();
        _touroId = Guid.NewGuid();
        _bezerroId = Guid.NewGuid();

        _animaisApi = new FakeAnimaisModuleApi();
        _animaisApi.Adicionar(new AnimalResumoDto(_vacaId, _proprietarioId, "Estrela", EspecieAnimal.Bovino, "Nelore", true));
        _animaisApi.Adicionar(new AnimalResumoDto(_touroId, _proprietarioId, "Imperador", EspecieAnimal.Bovino, "Nelore", true));
        _animaisApi.Adicionar(new AnimalResumoDto(_bezerroId, _proprietarioId, "Bezerro 01", EspecieAnimal.Bovino, "Nelore", true));

        _acessoApi = new FakeAcessoModuleApi();
        _acessoApi.Conceder(_vetEdicaoId, _vacaId, edicao: true);
        _acessoApi.Conceder(_vetLeituraId, _vacaId, edicao: false);

        _service = new ReproducaoService(_dbContext, _animaisApi, _acessoApi, TimeProvider.System);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task RegistrarEventoAsync_InseminacaoBovina_DeveCalcularPrevisaoParto285Dias()
    {
        var dataIa = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-250);
        var result = await _service.RegistrarEventoAsync(
            _vetEdicaoId,
            VetAppRoles.Veterinario,
            new CriarEventoReprodutivoRequest(
                _vacaId,
                TipoEventoReprodutivo.InseminacaoArtificial,
                dataIa,
                AnimalReprodutorId: _touroId));

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.DataPrevistaParto, Is.EqualTo(dataIa.AddDays(285)));
        Assert.That(result.Value.NomeReprodutor, Is.EqualTo("Imperador"));

        var partos = await _service.ListarPartosPrevistosAsync(_proprietarioId, VetAppRoles.Proprietario, diasHorizonte: 60);
        Assert.That(partos.IsSuccess, Is.True);
        Assert.That(partos.Value.Count, Is.EqualTo(1));
        Assert.That(partos.Value[0].AnimalFemeaId, Is.EqualTo(_vacaId));
    }

    [Test]
    public async Task RegistrarEventoAsync_QuandoVeterinarioSomenteLeitura_DeveRetornarForbidden()
    {
        var result = await _service.RegistrarEventoAsync(
            _vetLeituraId,
            VetAppRoles.Veterinario,
            new CriarEventoReprodutivoRequest(
                _vacaId,
                TipoEventoReprodutivo.CoberturaNatural,
                DateOnly.FromDateTime(DateTime.UtcNow)));

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    [Test]
    public async Task RegistrarEventoAsync_PartoComCria_DeveVincularFiliacaoEEncerrarPartoPrevisto()
    {
        var dataIa = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-285);
        await _service.RegistrarEventoAsync(
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarEventoReprodutivoRequest(
                _vacaId,
                TipoEventoReprodutivo.InseminacaoArtificial,
                dataIa,
                AnimalReprodutorId: _touroId));

        var partoResult = await _service.RegistrarEventoAsync(
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarEventoReprodutivoRequest(
                _vacaId,
                TipoEventoReprodutivo.Parto,
                DateOnly.FromDateTime(DateTime.UtcNow),
                AnimalReprodutorId: _touroId,
                AnimalCriaId: _bezerroId,
                Observacoes: "Parto normal sem intercorrências."));

        Assert.That(partoResult.IsSuccess, Is.True);
        Assert.That(_animaisApi.VinculosFiliacao.Count, Is.EqualTo(1));
        Assert.That(_animaisApi.VinculosFiliacao[0], Is.EqualTo((_bezerroId, _vacaId, (Guid?)_touroId)));

        // Após o parto registrado, a fêmea não deve mais aparecer na lista de partos previstos.
        var partos = await _service.ListarPartosPrevistosAsync(_proprietarioId, VetAppRoles.Proprietario);
        Assert.That(partos.IsSuccess, Is.True);
        Assert.That(partos.Value.Count, Is.EqualTo(0));
    }

    private sealed class FakeAnimaisModuleApi : IAnimaisModuleApi
    {
        private readonly Dictionary<Guid, AnimalResumoDto> _animais = [];
        public List<(Guid CriaId, Guid MaeId, Guid? PaiId)> VinculosFiliacao { get; } = [];

        public void Adicionar(AnimalResumoDto animal) => _animais[animal.Id] = animal;

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_animais.TryGetValue(animalId, out var a)
                ? Result.Success(a)
                : Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(IReadOnlyCollection<Guid> animalIds, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = animalIds.Where(_animais.ContainsKey).Select(id => _animais[id]).ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(Guid proprietarioId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = _animais.Values.Where(a => a.ProprietarioId == proprietarioId).ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<int>> AtualizarPesosEmLoteAsync(IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(pesosPorAnimalId.Count));

        public Task<Result> VincularFiliacaoCriaAsync(Guid animalCriaId, Guid maeId, Guid? paiId, CancellationToken cancellationToken = default)
        {
            VinculosFiliacao.Add((animalCriaId, maeId, paiId));
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeAcessoModuleApi : IAcessoModuleApi
    {
        private readonly Dictionary<(Guid VetId, Guid AnimalId), bool> _permissoes = [];

        public void Conceder(Guid vetId, Guid animalId, bool edicao) => _permissoes[(vetId, animalId)] = edicao;

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_permissoes.ContainsKey((veterinarioId, animalId))));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_permissoes.TryGetValue((veterinarioId, animalId), out var ed) && ed));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Guid> ids = _permissoes.Keys.Where(k => k.VetId == veterinarioId).Select(k => k.AnimalId).ToList();
            return Task.FromResult(Result.Success(ids));
        }

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }
}
