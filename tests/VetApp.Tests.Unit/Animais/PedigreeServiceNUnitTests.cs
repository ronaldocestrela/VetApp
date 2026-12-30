using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Animais.Contracts;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários NUnit (TDD) para árvore genealógica (pedigree), bloqueio de referência circular,
/// isolamento multi-tenant de ancestrais e desempenho da cria (ganho nascimento → desmama) em <see cref="AnimaisService"/>.
/// </summary>
[TestFixture]
public sealed class PedigreeServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AnimaisDbContext _dbContext = null!;
    private AnimaisService _service = null!;
    private AnimaisModuleApi _moduleApi = null!;
    private StubAcessoModuleApi _acessoStub = null!;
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
        _acessoStub = new StubAcessoModuleApi();
        _service = new AnimaisService(
            _dbContext,
            _acessoStub,
            new StubIdentidadeModuleApi(),
            TimeProvider.System);
        _moduleApi = new AnimaisModuleApi(_dbContext);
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
    public async Task CriarOuAtualizarAnimalAsync_ComAncestralDeOutroProprietario_DeveRejeitarIsolamentoMultiTenant()
    {
        var outroProprietarioId = Guid.NewGuid();
        var touroOutro = (await _service.CriarAnimalAsync(
            outroProprietarioId,
            new CriarAnimalRequest("Touro Externo", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null))).Value;

        var criacaoComPaiDeOutro = await _service.CriarAnimalAsync(
            _proprietarioId,
            new CriarAnimalRequest("Bezerro", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, PaiId: touroOutro.Id));

        Assert.That(criacaoComPaiDeOutro.IsFailure, Is.True);
        Assert.That(criacaoComPaiDeOutro.Error.Type, Is.EqualTo(ErrorType.Validation));
        Assert.That(criacaoComPaiDeOutro.Error.Code, Is.EqualTo("Animais.AncestralDeOutroProprietario"));

        var bezerro = (await _service.CriarAnimalAsync(
            _proprietarioId,
            new CriarAnimalRequest("Bezerro", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null))).Value;

        var atualizacaoComMaeDeOutro = await _service.AtualizarAnimalAsync(
            bezerro.Id,
            _proprietarioId,
            new AtualizarAnimalRequest("Bezerro", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, MaeId: touroOutro.Id));

        Assert.That(atualizacaoComMaeDeOutro.IsFailure, Is.True);
        Assert.That(atualizacaoComMaeDeOutro.Error.Type, Is.EqualTo(ErrorType.Validation));
        Assert.That(atualizacaoComMaeDeOutro.Error.Code, Is.EqualTo("Animais.AncestralDeOutroProprietario"));
    }

    [Test]
    public async Task VincularFiliacaoCriaAsync_DeveBloquearCicloIndiretoEAncestralDeOutroProprietario()
    {
        var outroProprietarioId = Guid.NewGuid();
        var maeOutro = (await _service.CriarAnimalAsync(
            outroProprietarioId,
            new CriarAnimalRequest("Matriz Outro", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null))).Value;

        var avo = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Matriz Avó", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null))).Value;
        var filha = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Matriz Filha", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, MaeId: avo.Id))).Value;
        var neta = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Bezerra Neta", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, MaeId: filha.Id))).Value;

        // Cross-tenant via módulo Reprodução deve ser rejeitado
        var crossTenant = await _moduleApi.VincularFiliacaoCriaAsync(neta.Id, maeOutro.Id, null);
        Assert.That(crossTenant.IsFailure, Is.True);
        Assert.That(crossTenant.Error.Type, Is.EqualTo(ErrorType.Validation));
        Assert.That(crossTenant.Error.Code, Is.EqualTo("Animais.AncestralDeOutroProprietario"));

        // Ciclo indireto: tentar vincular a própria neta como mãe da avó deve ser rejeitado
        var cicloIndireto = await _moduleApi.VincularFiliacaoCriaAsync(avo.Id, neta.Id, null);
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

    [Test]
    public async Task ObterPedigreeAsync_QuandoAncestralFoiInativado_DevePreservarHistoricoComAtivoFalse()
    {
        var touro = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest(
            "Touro Histórico", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, LinhagemGenetica: "PO"))).Value;

        var cria = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest(
            "Bezerro 02", EspecieAnimal.Bovino, "Nelore", null, null, null, null, null, PaiId: touro.Id))).Value;

        var inativar = await _service.InativarAnimalAsync(touro.Id, _proprietarioId);
        Assert.That(inativar.IsSuccess, Is.True);

        var pedigree = await _service.ObterPedigreeAsync(cria.Id, _proprietarioId, VetAppRoles.Proprietario, profundidade: 2);
        Assert.That(pedigree.IsSuccess, Is.True);
        Assert.That(pedigree.Value.Raiz.Pai, Is.Not.Null);
        Assert.That(pedigree.Value.Raiz.Pai!.Nome, Is.EqualTo("Touro Histórico"));
        Assert.That(pedigree.Value.Raiz.Pai.Ativo, Is.False);
    }

    [Test]
    public async Task ObterPedigreeAsync_DeveAplicarClampProfundidadeValidarAutorizacaoECasosDeBordaDaProle()
    {
        var avo = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Avô", EspecieAnimal.Equino, "QM", null, null, null, null, null))).Value;
        var pai = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest("Pai", EspecieAnimal.Equino, "QM", null, null, null, null, null, PaiId: avo.Id))).Value;
        var criaMesmaData = (await _service.CriarAnimalAsync(_proprietarioId, new CriarAnimalRequest(
            "Potro Dia Zero", EspecieAnimal.Equino, "QM", null, null, null, null, null,
            PaiId: pai.Id,
            NomePaiExterno: "Nome Ignorado Pois PaiId Existe",
            PesoNascimentoKg: 40m,
            DataNascimento: new DateOnly(2026, 3, 1),
            PesoDesmamaKg: 40m,
            DataDesmama: new DateOnly(2026, 3, 1)))).Value;

        // Profundidade 0 -> clamp para 1 (não deve descer até o avô) e PaiId cadastrado prevalece sobre NomePaiExterno
        var prof0 = await _service.ObterPedigreeAsync(criaMesmaData.Id, _proprietarioId, VetAppRoles.Proprietario, profundidade: 0);
        Assert.That(prof0.IsSuccess, Is.True);
        Assert.That(prof0.Value.Profundidade, Is.EqualTo(1));
        Assert.That(prof0.Value.Raiz.Pai?.Nome, Is.EqualTo("Pai"));
        Assert.That(prof0.Value.Raiz.Pai?.Pai, Is.Null);

        // Profundidade 99 -> clamp para 5
        var prof99 = await _service.ObterPedigreeAsync(pai.Id, _proprietarioId, VetAppRoles.Proprietario, profundidade: 99);
        Assert.That(prof99.IsSuccess, Is.True);
        Assert.That(prof99.Value.Profundidade, Is.EqualTo(5));
        Assert.That(prof99.Value.Prole.Count, Is.EqualTo(1));
        Assert.That(prof99.Value.Prole[0].GanhoNascimentoDesmamaKg, Is.EqualTo(0m));
        Assert.That(prof99.Value.Prole[0].GmdNascimentoDesmamaKgDia, Is.Null);

        // Autorização: veterinário sem acesso -> Forbidden; veterinário com acesso -> Success; outro proprietário -> Forbidden
        var vetId = Guid.NewGuid();
        var vetSemAcesso = await _service.ObterPedigreeAsync(criaMesmaData.Id, vetId, VetAppRoles.Veterinario);
        Assert.That(vetSemAcesso.IsFailure, Is.True);
        Assert.That(vetSemAcesso.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        _acessoStub.Autorizar(vetId, criaMesmaData.Id);
        var vetComAcesso = await _service.ObterPedigreeAsync(criaMesmaData.Id, vetId, VetAppRoles.Veterinario);
        Assert.That(vetComAcesso.IsSuccess, Is.True);

        var outroProp = await _service.ObterPedigreeAsync(criaMesmaData.Id, Guid.NewGuid(), VetAppRoles.Proprietario);
        Assert.That(outroProp.IsFailure, Is.True);
        Assert.That(outroProp.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    private sealed class StubAcessoModuleApi : IAcessoModuleApi
    {
        private readonly HashSet<(Guid VetId, Guid AnimalId)> _autorizados = [];

        public void Autorizar(Guid vetId, Guid animalId) => _autorizados.Add((vetId, animalId));

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_autorizados.Contains((veterinarioId, animalId))));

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
