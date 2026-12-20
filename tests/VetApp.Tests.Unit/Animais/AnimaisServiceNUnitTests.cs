using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Animais.Contracts;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários em NUnit para <see cref="AnimaisService"/> e <see cref="AnimaisModuleApi"/>,
/// cobrindo CRUD, soft delete, isolamento por proprietário e autorização estendida para veterinários.
/// </summary>
[TestFixture]
public sealed class AnimaisServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AnimaisDbContext _dbContext = null!;
    private StubAcessoModuleApi _acessoApi = null!;
    private AnimaisService _service = null!;
    private AnimaisModuleApi _moduleApi = null!;

    /// <summary>
    /// Inicializa um banco SQLite em memória isolado para cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AnimaisDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AnimaisDbContext(options);
        _dbContext.Database.EnsureCreated();

        _acessoApi = new StubAcessoModuleApi();
        _service = new AnimaisService(_dbContext, _acessoApi, TimeProvider.System);
        _moduleApi = new AnimaisModuleApi(_dbContext);
    }

    /// <summary>
    /// Libera os recursos do contexto e da conexão SQLite ao final de cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante que um proprietário consegue cadastrar, listar e consultar o próprio animal.
    /// </summary>
    [Test]
    public async Task CriarEListarAnimal_PeloProprietario_DevePersistirERetornarCorretamente()
    {
        var proprietarioId = Guid.NewGuid();
        var request = new CriarAnimalRequest(
            Nome: "Relâmpago",
            Especie: EspecieAnimal.Equino,
            Raca: "Quarto de Milha",
            IdadeMeses: 60,
            TamanhoCm: 155m,
            PesoKg: 480m,
            Alimentacao: "Feno e ração",
            AmbienteVive: "Haras");

        var criado = await _service.CriarAnimalAsync(proprietarioId, request);

        Assert.That(criado.IsSuccess, Is.True);
        Assert.That(criado.Value.Nome, Is.EqualTo("Relâmpago"));
        Assert.That(criado.Value.ProprietarioId, Is.EqualTo(proprietarioId));
        Assert.That(criado.Value.Ativo, Is.True);

        var lista = await _service.ListarPorProprietarioAsync(proprietarioId, EspecieAnimal.Equino, "Relâmp");
        Assert.That(lista.IsSuccess, Is.True);
        Assert.That(lista.Value.Count, Is.EqualTo(1));
        Assert.That(lista.Value[0].Id, Is.EqualTo(criado.Value.Id));
    }

    /// <summary>
    /// Garante isolamento estrito: Proprietário B não pode ler, editar nem inativar animal do Proprietário A.
    /// </summary>
    [Test]
    public async Task OperacoesPorOutroProprietario_DevemRetornarForbidden()
    {
        var proprietarioA = Guid.NewGuid();
        var proprietarioB = Guid.NewGuid();

        var criado = await _service.CriarAnimalAsync(
            proprietarioA,
            new CriarAnimalRequest("Mimosa", EspecieAnimal.Bovino, "Gir", 36, 138m, 410m, null, null));

        var leitura = await _service.ObterPorIdAsync(criado.Value.Id, proprietarioB, VetAppRoles.Proprietario);
        var edicao = await _service.AtualizarAnimalAsync(
            criado.Value.Id,
            proprietarioB,
            new AtualizarAnimalRequest("Alterado", EspecieAnimal.Bovino, "Gir", 36, 138m, 410m, null, null));
        var inativacao = await _service.InativarAnimalAsync(criado.Value.Id, proprietarioB);

        Assert.That(leitura.IsFailure, Is.True);
        Assert.That(leitura.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(edicao.IsFailure, Is.True);
        Assert.That(edicao.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(inativacao.IsFailure, Is.True);
        Assert.That(inativacao.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que veterinário sem autorização recebe Forbidden e veterinário autorizado consegue ler o animal.
    /// </summary>
    [Test]
    public async Task ObterPorId_ComoVeterinario_DeveRespeitarIAcessoModuleApi()
    {
        var proprietarioId = Guid.NewGuid();
        var veterinarioId = Guid.NewGuid();

        var criado = await _service.CriarAnimalAsync(
            proprietarioId,
            new CriarAnimalRequest("Boiadeiro", EspecieAnimal.Bovino, "Nelore", 42, 150m, 550m, null, null));

        _acessoApi.Autorizado = false;
        var negado = await _service.ObterPorIdAsync(criado.Value.Id, veterinarioId, VetAppRoles.Veterinario);
        Assert.That(negado.IsFailure, Is.True);
        Assert.That(negado.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        _acessoApi.Autorizado = true;
        var permitido = await _service.ObterPorIdAsync(criado.Value.Id, veterinarioId, VetAppRoles.Veterinario);
        Assert.That(permitido.IsSuccess, Is.True);
        Assert.That(permitido.Value.Id, Is.EqualTo(criado.Value.Id));
    }

    /// <summary>
    /// Garante que soft delete oculta o animal da listagem, retorna NotFound na consulta direta e no contrato público.
    /// </summary>
    [Test]
    public async Task InativarAnimal_DeveExecutarSoftDeleteEOcultarConsultas()
    {
        var proprietarioId = Guid.NewGuid();
        var criado = await _service.CriarAnimalAsync(
            proprietarioId,
            new CriarAnimalRequest("Branquinha", EspecieAnimal.Caprino, "Saanen", 18, 75m, 48m, null, null));

        var inativacao = await _service.InativarAnimalAsync(criado.Value.Id, proprietarioId);
        Assert.That(inativacao.IsSuccess, Is.True);

        var lista = await _service.ListarPorProprietarioAsync(proprietarioId, null, null);
        Assert.That(lista.Value, Is.Empty);

        var consulta = await _service.ObterPorIdAsync(criado.Value.Id, proprietarioId, VetAppRoles.Proprietario);
        Assert.That(consulta.IsFailure, Is.True);
        Assert.That(consulta.Error.Type, Is.EqualTo(ErrorType.NotFound));

        var resumo = await _moduleApi.ObterResumoAnimalAsync(criado.Value.Id);
        Assert.That(resumo.IsFailure, Is.True);
        Assert.That(resumo.Error.Type, Is.EqualTo(ErrorType.NotFound));
    }

    private sealed class StubAcessoModuleApi : IAcessoModuleApi
    {
        public bool Autorizado { get; set; }

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(
            Guid veterinarioId,
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Autorizado));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));
    }
}
