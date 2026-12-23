using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários NUnit (TDD) para árvore genealógica (pedigree), bloqueio de referência circular
/// e desempenho da cria (ganho nascimento → desmama) em <see cref="AnimaisService"/>.
/// </summary>
[TestFixture]
public sealed class PedigreeServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AnimaisDbContext _dbContext = null!;
    private AnimaisService _service = null!;
    private Guid _proprietarioId;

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
        _service = new AnimaisService(
            _dbContext,
            new StubAcessoModuleApi(),
            new StubIdentidadeModuleApi(),
            TimeProvider.System);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task AtualizarAnimalAsync_QuandoCriaCicloGenealogicoDiretoOuIndireto_DeveRetornarValidation()
    {
        var avo = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Avô", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null))).Value;
        var pai = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Pai", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, PaiId: avo.Id))).Value;
        var filho = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Filho", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, PaiId: pai.Id))).Value;

        // Ciclo direto: animal pai de si mesmo
        var autoCiclo = await _service.AtualizarAnimalAsync(
            avo.Id,
            _proprietarioId,
            new AtualizarAnimalRequest("Avô", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, PaiId: avo.Id));

        Assert.That(autoCiclo.IsFailure, Is.True);
        Assert.That(autoCiclo.Error.Type, Is.EqualTo(ErrorType.Validation));
        Assert.That(autoCiclo.Error.Code, Is.EqualTo("Animais.CicloGenealogico"));

        // Ciclo indireto: Avô apontando para o próprio neto (Filho -> Pai -> Avô)
        var cicloIndireto = await _service.AtualizarAnimalAsync(
            avo.Id,
            _proprietarioId,
            new AtualizarAnimalRequest("Avô", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, PaiId: filho.Id));

        Assert.That(cicloIndireto.IsFailure, Is.True);
        Assert.That(cicloIndireto.Error.Type, Is.EqualTo(ErrorType.Validation));
        Assert.That(cicloIndireto.Error.Code, Is.EqualTo("Animais.CicloGenealogico"));
    }

    [Test]
    public async Task ObterPedigreeAsync_DeveRetornarArvoreMultiGeracionalEProleComGanhoNascimentoDesmama()
    {
        var avo = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest(
            "Bisavô PO", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null,
            NomePaiExterno: "Linhagem Importada", LinhagemGenetica: "PO Elite"))).Value;

        var mae = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest(
            "Matriz 01", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null,
            PaiId: avo.Id, NomeMaeExterno: "Vaca Fundadora"))).Value;

        var cria = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest(
            "Bezerro Campeão", EspecieAnimal.Bovino, "Nelore", null, null, 210m, null, null,
            MaeId: mae.Id,
            NomePaiExterno: "Sêmen Touro X",
            PesoNascimentoKg: 35m,
            DataNascimento: new DateOnly(2026, 1, 1),
            PesoDesmamaKg: 215m,
            DataDesmama: new DateOnly(2026, 7, 1)))).Value;

        // Pedigree da cria (profundidade 3)
        var pedigreeCria = await _service.ObterPedigreeAsync(cria.Id, _proprietarioId, VetAppRoles.Proprietario, profundidade: 3);
        Assert.That(pedigreeCria.IsSuccess, Is.True);
        Assert.That(pedigreeCria.Value.Raiz.Nome, Is.EqualTo("Bezerro Campeão"));
        Assert.That(pedigreeCria.Value.Raiz.Pai?.Nome, Is.EqualTo("Sêmen Touro X"));
        Assert.That(pedigreeCria.Value.Raiz.Mae?.Nome, Is.EqualTo("Matriz 01"));
        Assert.That(pedigreeCria.Value.Raiz.Mae?.Pai?.Nome, Is.EqualTo("Bisavô PO"));
        Assert.That(pedigreeCria.Value.Raiz.Mae?.Pai?.Pai?.Nome, Is.EqualTo("Linhagem Importada"));

        // Pedigree da mãe deve listar a cria na Prole com cálculo de ganho e GMD
        var pedigreeMae = await _service.ObterPedigreeAsync(mae.Id, _proprietarioId, VetAppRoles.Proprietario, profundidade: 2);
        Assert.That(pedigreeMae.IsSuccess, Is.True);
        Assert.That(pedigreeMae.Value.Prole.Count, Is.EqualTo(1));
        var prole = pedigreeMae.Value.Prole[0];
        Assert.That(prole.AnimalId, Is.EqualTo(cria.Id));
        Assert.That(prole.GanhoNascimentoDesmamaKg, Is.EqualTo(180m));
        // 181 dias entre 2026-01-01 e 2026-07-01 -> 180 / 181 = 0.994 kg/dia
        Assert.That(prole.GmdNascimentoDesmamaKgDia, Is.EqualTo(Math.Round(180m / 181m, 3)));
    }

    private sealed class StubAcessoModuleApi : IAcessoModuleApi
    {
        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(false));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(false));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class StubIdentidadeModuleApi : IIdentidadeModuleApi
    {
        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(new Dictionary<Guid, UsuarioResumoDto>()));

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid veterinarioId, ProprietarioPendenteRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid proprietarioId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>([]));

        public Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(string termo, int limite = 10, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<VeterinarioBuscaDto>>([]));

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(string identificador, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<string?>> ObterAssinaturaStorageKeyAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<string?>(null));

        public Task<Result<VetApp.Shared.Contracts.Financeiro.DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<VetApp.Shared.Contracts.Financeiro.DadosPixVeterinarioDto?>(null));

        public Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(StatusPlano.Trial));
    }
}
