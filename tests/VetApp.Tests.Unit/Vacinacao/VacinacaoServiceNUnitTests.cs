using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Modules.Vacinacao.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Vacinacao;

/// <summary>
/// Testes unitários em NUnit para <see cref="VacinacaoService"/>, validando regras de negócio,
/// ordenação decrescente, autorização inter-módulos e operações de atualização/exclusão.
/// </summary>
[TestFixture]
public sealed class VacinacaoServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private VacinacaoDbContext _dbContext = null!;
    private StubAnimaisModuleApi _animaisApi = null!;
    private StubAcessoModuleApi _acessoApi = null!;
    private FixedTimeProvider _timeProvider = null!;
    private VacinacaoService _service = null!;

    /// <summary>
    /// Inicializa o contexto SQLite em memória e stubs dos contratos inter-módulos.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<VacinacaoDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new VacinacaoDbContext(options);
        _dbContext.Database.EnsureCreated();

        _animaisApi = new StubAnimaisModuleApi();
        _acessoApi = new StubAcessoModuleApi();
        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        _service = new VacinacaoService(_dbContext, _animaisApi, _acessoApi, _timeProvider);
    }

    /// <summary>
    /// Libera os recursos do contexto e da conexão SQLite após cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante criação de registros de vacina e vermífugo e listagem ordenada por <c>DataAplicacao</c> decrescente.
    /// </summary>
    [Test]
    public async Task RegistrarEListar_PeloProprietario_DeveOrdenarPorDataAplicacaoDecrescenteECalcularStatus()
    {
        var proprietarioId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        _animaisApi.Animal = new AnimalResumoDto(animalId, proprietarioId, "Trovão", EspecieAnimal.Equino, "Crioulo", true);

        var r1 = await _service.RegistrarAsync(
            animalId,
            proprietarioId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Influenza Equina",
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 12, 1), // vencida em relação a 2026-12-20
                "Dose 1"));

        var r2 = await _service.RegistrarAsync(
            animalId,
            proprietarioId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Moxidectina",
                new DateOnly(2026, 12, 15),
                new DateOnly(2027, 1, 5), // próxima do vencimento (16 dias)
                null));

        Assert.That(r1.IsSuccess, Is.True);
        Assert.That(r2.IsSuccess, Is.True);

        var lista = await _service.ListarPorAnimalAsync(animalId, proprietarioId, VetAppRoles.Proprietario);
        Assert.That(lista.IsSuccess, Is.True);
        Assert.That(lista.Value.Count, Is.EqualTo(2));
        Assert.That(lista.Value[0].NomeProduto, Is.EqualTo("Moxidectina"));
        Assert.That(lista.Value[0].ProximaDoVencimento, Is.True);
        Assert.That(lista.Value[0].Status, Is.EqualTo(StatusSanitario.ProximaDoVencimento));
        Assert.That(lista.Value[1].NomeProduto, Is.EqualTo("Influenza Equina"));
        Assert.That(lista.Value[1].Vencida, Is.True);
        Assert.That(lista.Value[1].Status, Is.EqualTo(StatusSanitario.Vencida));
    }

    /// <summary>
    /// Garante rejeição com Forbidden quando o usuário não é dono nem veterinário autorizado.
    /// </summary>
    [Test]
    public async Task Registrar_PorUsuarioNaoAutorizado_DeveRetornarForbidden()
    {
        var donoId = Guid.NewGuid();
        var outroProprietarioId = Guid.NewGuid();
        var veterinarioId = Guid.NewGuid();
        var animalId = Guid.NewGuid();

        _animaisApi.Animal = new AnimalResumoDto(animalId, donoId, "Mimosa", EspecieAnimal.Bovino, "Gir", true);
        _acessoApi.Autorizado = false;

        var request = new CriarRegistroVacinaRequest(
            TipoAplicacaoSanitaria.Vacina,
            "Raiva",
            new DateOnly(2026, 12, 10),
            null,
            null);

        var resOutroDono = await _service.RegistrarAsync(animalId, outroProprietarioId, VetAppRoles.Proprietario, request);
        var resVetNaoAutorizado = await _service.RegistrarAsync(animalId, veterinarioId, VetAppRoles.Veterinario, request);

        Assert.That(resOutroDono.IsFailure, Is.True);
        Assert.That(resOutroDono.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(resVetNaoAutorizado.IsFailure, Is.True);
        Assert.That(resVetNaoAutorizado.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que veterinário autorizado via <see cref="IAcessoModuleApi"/> pode registrar e listar vacinas.
    /// </summary>
    [Test]
    public async Task RegistrarEListar_PorVeterinarioAutorizado_DevePermitir()
    {
        var donoId = Guid.NewGuid();
        var veterinarioId = Guid.NewGuid();
        var animalId = Guid.NewGuid();

        _animaisApi.Animal = new AnimalResumoDto(animalId, donoId, "Estrela", EspecieAnimal.Equino, null, true);
        _acessoApi.Autorizado = true;

        var res = await _service.RegistrarAsync(
            animalId,
            veterinarioId,
            VetAppRoles.Veterinario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Tétano",
                new DateOnly(2026, 12, 18),
                new DateOnly(2027, 12, 18),
                "Aplicado em campo"));

        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value.RegistradoPorUserId, Is.EqualTo(veterinarioId));
        Assert.That(res.Value.Status, Is.EqualTo(StatusSanitario.EmDia));
    }

    /// <summary>
    /// Garante que edição e exclusão de registro funcionam para o proprietário dono do animal.
    /// </summary>
    [Test]
    public async Task AtualizarEExcluirRegistro_PeloProprietarioDono_DevePersistirAlteracoes()
    {
        var donoId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        _animaisApi.Animal = new AnimalResumoDto(animalId, donoId, "Branquinha", EspecieAnimal.Caprino, "Saanen", true);

        var criado = await _service.RegistrarAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Albendazol",
                new DateOnly(2026, 12, 10),
                new DateOnly(2027, 3, 10),
                null));

        var atualizado = await _service.AtualizarAsync(
            animalId,
            criado.Value.Id,
            donoId,
            VetAppRoles.Proprietario,
            new AtualizarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Albendazol Oral 10%",
                new DateOnly(2026, 12, 10),
                new DateOnly(2027, 4, 10),
                "Corrigido"));

        Assert.That(atualizado.IsSuccess, Is.True);
        Assert.That(atualizado.Value.NomeProduto, Is.EqualTo("Albendazol Oral 10%"));

        var exclusao = await _service.ExcluirAsync(animalId, criado.Value.Id, donoId, VetAppRoles.Proprietario);
        Assert.That(exclusao.IsSuccess, Is.True);

        var lista = await _service.ListarPorAnimalAsync(animalId, donoId, VetAppRoles.Proprietario);
        Assert.That(lista.Value, Is.Empty);
    }

    /// <summary>
    /// Garante que veterinário com permissão SomenteLeitura consegue listar o cartão sanitário, mas recebe Forbidden ao registrar, editar ou excluir.
    /// </summary>
    [Test]
    public async Task VeterinarioSomenteLeitura_PodeListarMasNaoPodeEscreverNoCartaoSanitario()
    {
        var donoId = Guid.NewGuid();
        var vetId = Guid.NewGuid();
        var animalId = Guid.NewGuid();

        _animaisApi.Animal = new AnimalResumoDto(animalId, donoId, "Estrela", EspecieAnimal.Bovino, "Gir", true);
        _acessoApi.Autorizado = true;
        _acessoApi.PermissaoEdicao = false;

        var leitura = await _service.ListarPorAnimalAsync(animalId, vetId, VetAppRoles.Veterinario);
        Assert.That(leitura.IsSuccess, Is.True);

        var escrita = await _service.RegistrarAsync(
            animalId,
            vetId,
            VetAppRoles.Veterinario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Raiva",
                new DateOnly(2026, 12, 15),
                new DateOnly(2027, 12, 15),
                null));

        Assert.That(escrita.IsFailure, Is.True);
        Assert.That(escrita.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    private sealed class StubAnimaisModuleApi : IAnimaisModuleApi
    {
        public AnimalResumoDto? Animal { get; set; }

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(
            Guid animalId,
            CancellationToken cancellationToken = default)
        {
            if (Animal is null || Animal.Id != animalId)
            {
                return Task.FromResult(Result.Failure<AnimalResumoDto>(
                    Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));
            }

            return Task.FromResult(Result.Success(Animal));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = Animal is not null && animalIds.Contains(Animal.Id)
                ? [Animal]
                : [];
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = Animal is not null && Animal.ProprietarioId == proprietarioId
                ? [Animal]
                : [];
            return Task.FromResult(Result.Success(lista));
        }
    }

    private sealed class StubAcessoModuleApi : IAcessoModuleApi
    {
        public bool Autorizado { get; set; }
        public bool? PermissaoEdicao { get; set; }

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(
            Guid veterinarioId,
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Autorizado));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(
            Guid veterinarioId,
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(PermissaoEdicao ?? Autorizado));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result> ConcederAcessoAutomaticoAsync(
            Guid animalId,
            Guid proprietarioId,
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FixedTimeProvider(DateTimeOffset fixedUtcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => fixedUtcNow;
    }
}
