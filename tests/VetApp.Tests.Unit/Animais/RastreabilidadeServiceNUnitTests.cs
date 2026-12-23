using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários NUnit (TDD) para <see cref="RastreabilidadeService"/> cobrindo identificadores físicos,
/// busca por brinco/RFID, geração de etiqueta QR Code e os 4 cenários de segurança do QR Code individual.
/// </summary>
[TestFixture]
public sealed class RastreabilidadeServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AnimaisDbContext _dbContext = null!;
    private FakeAcessoModuleApi _acessoApi = null!;
    private RastreabilidadeService _service = null!;
    private Guid _proprietarioId;
    private Guid _outroProprietarioId;
    private Guid _vetComEdicaoId;
    private Guid _vetSomenteLeituraId;
    private Guid _vetSemAcessoId;
    private Guid _animalId;

    [SetUp]
    public async Task SetUpAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AnimaisDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AnimaisDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        _proprietarioId = Guid.NewGuid();
        _outroProprietarioId = Guid.NewGuid();
        _vetComEdicaoId = Guid.NewGuid();
        _vetSomenteLeituraId = Guid.NewGuid();
        _vetSemAcessoId = Guid.NewGuid();
        _animalId = Guid.NewGuid();

        _dbContext.Animais.Add(new Animal
        {
            Id = _animalId,
            ProprietarioId = _proprietarioId,
            Nome = "Relâmpago",
            Especie = EspecieAnimal.Equino,
            Raca = "Mangalarga",
            Ativo = true,
            DataCadastroUtc = DateTime.UtcNow,
            DataAtualizacaoUtc = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync();

        _acessoApi = new FakeAcessoModuleApi();
        _acessoApi.Conceder(_vetComEdicaoId, _animalId, edicao: true);
        _acessoApi.Conceder(_vetSomenteLeituraId, _animalId, edicao: false);

        _service = new RastreabilidadeService(_dbContext, _acessoApi, TimeProvider.System);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task AdicionarIdentificadorAsync_QuandoCodigoDuplicadoParaMesmoProprietarioETipo_DeveRetornarConflict()
    {
        var primeiro = await _service.AdicionarIdentificadorAsync(
            _animalId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.BrincoVisual, "BR-1001"));

        Assert.That(primeiro.IsSuccess, Is.True);

        var duplicado = await _service.AdicionarIdentificadorAsync(
            _animalId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.BrincoVisual, "br-1001"));

        Assert.That(duplicado.IsFailure, Is.True);
        Assert.That(duplicado.Error.Type, Is.EqualTo(ErrorType.Conflict));
    }

    [Test]
    public async Task AdicionarIdentificadorAsync_QuandoVeterinarioSomenteLeitura_DeveRetornarForbidden()
    {
        var result = await _service.AdicionarIdentificadorAsync(
            _animalId,
            _vetSomenteLeituraId,
            VetAppRoles.Veterinario,
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.ChipRfid, "982000111222333"));

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    [Test]
    public async Task AdicionarIdentificadorAsync_QuandoVeterinarioEdicaoTotal_DeveCadastrarEBuscarPorCodigo()
    {
        var addResult = await _service.AdicionarIdentificadorAsync(
            _animalId,
            _vetComEdicaoId,
            VetAppRoles.Veterinario,
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.ChipRfid, "982000999888777"));

        Assert.That(addResult.IsSuccess, Is.True);

        var buscaVet = await _service.BuscarPorIdentificadorAsync("982000999", _vetComEdicaoId, VetAppRoles.Veterinario);
        Assert.That(buscaVet.IsSuccess, Is.True);
        Assert.That(buscaVet.Value.Count, Is.EqualTo(1));
        Assert.That(buscaVet.Value[0].AnimalId, Is.EqualTo(_animalId));

        var buscaSemAcesso = await _service.BuscarPorIdentificadorAsync("982000999", _vetSemAcessoId, VetAppRoles.Veterinario);
        Assert.That(buscaSemAcesso.IsSuccess, Is.True);
        Assert.That(buscaSemAcesso.Value.Count, Is.EqualTo(0));
    }

    [Test]
    public async Task VerificarAcessoQrCodeAsync_DeveRespeitarOsCenariosDeSeguranca()
    {
        // Cenário 1: Proprietário dono -> AcessoPermitido
        var dono = await _service.VerificarAcessoQrCodeAsync(_animalId, _proprietarioId, VetAppRoles.Proprietario);
        Assert.That(dono.IsSuccess, Is.True);
        Assert.That(dono.Value.Status, Is.EqualTo(StatusAcessoQrAnimal.AcessoPermitido));
        Assert.That(dono.Value.NomeAnimal, Is.EqualTo("Relâmpago"));

        // Cenário 2: Veterinário com acesso ativo -> AcessoPermitido
        var vetComAcesso = await _service.VerificarAcessoQrCodeAsync(_animalId, _vetSomenteLeituraId, VetAppRoles.Veterinario);
        Assert.That(vetComAcesso.IsSuccess, Is.True);
        Assert.That(vetComAcesso.Value.Status, Is.EqualTo(StatusAcessoQrAnimal.AcessoPermitido));

        // Cenário 3: Veterinário sem acesso -> PodeSolicitarAcesso sem vazar nome do animal
        var vetSemAcesso = await _service.VerificarAcessoQrCodeAsync(_animalId, _vetSemAcessoId, VetAppRoles.Veterinario);
        Assert.That(vetSemAcesso.IsSuccess, Is.True);
        Assert.That(vetSemAcesso.Value.Status, Is.EqualTo(StatusAcessoQrAnimal.PodeSolicitarAcesso));
        Assert.That(vetSemAcesso.Value.NomeAnimal, Is.Null);

        // Cenário 4: Outro proprietário sem vínculo -> Forbidden (403)
        var outroProp = await _service.VerificarAcessoQrCodeAsync(_animalId, _outroProprietarioId, VetAppRoles.Proprietario);
        Assert.That(outroProp.IsFailure, Is.True);
        Assert.That(outroProp.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    [Test]
    public async Task GerarEtiquetaQrCodeAsync_DeveGerarPdfESvgValidos()
    {
        await _service.AdicionarIdentificadorAsync(
            _animalId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.BrincoVisual, "BR-777"));

        var pdfResult = await _service.GerarEtiquetaQrCodeAsync(
            _animalId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            "https://vetporte.com.br",
            "pdf");

        Assert.That(pdfResult.IsSuccess, Is.True);
        Assert.That(pdfResult.Value.ContentType, Is.EqualTo("application/pdf"));
        Assert.That(pdfResult.Value.Conteudo.Length, Is.GreaterThan(100));
        // Cabeçalho mágico %PDF
        Assert.That(System.Text.Encoding.ASCII.GetString(pdfResult.Value.Conteudo, 0, 4), Is.EqualTo("%PDF"));

        var svgResult = await _service.GerarEtiquetaQrCodeAsync(
            _animalId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            "https://vetporte.com.br",
            "svg");

        Assert.That(svgResult.IsSuccess, Is.True);
        Assert.That(svgResult.Value.ContentType, Is.EqualTo("image/svg+xml"));
        var svgTexto = System.Text.Encoding.UTF8.GetString(svgResult.Value.Conteudo);
        Assert.That(svgTexto, Does.Contain("<svg"));
    }

    private sealed class FakeAcessoModuleApi : IAcessoModuleApi
    {
        private readonly Dictionary<(Guid VetId, Guid AnimalId), bool> _permissoes = new();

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
