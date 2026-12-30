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
    private StubIdentidadeModuleApi _identidadeApi = null!;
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
        _identidadeApi = new StubIdentidadeModuleApi();
        _service = new AnimaisService(_dbContext, _acessoApi, _identidadeApi, TimeProvider.System);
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

    /// <summary>
    /// Garante que o veterinário consegue cadastrar animal para proprietário pendente, recebendo acesso automático,
    /// podendo editar/inativar enquanto pendente e perdendo permissão de edição após o proprietário ativar a conta.
    /// </summary>
    [Test]
    public async Task CriarEditarEInativar_PeloVeterinario_DeveRespeitarCicloDeVidaDoProprietarioPendente()
    {
        var vetId = Guid.NewGuid();
        var outroVetId = Guid.NewGuid();
        var propPendenteId = Guid.NewGuid();

        _identidadeApi.ProprietarioPendenteRetornado = new ProprietarioPendenteDto(
            Id: propPendenteId,
            NomeCompleto: "José da Fazenda",
            Telefone: "(62) 99999-1111",
            Email: null,
            NomePropriedade: "Fazenda Esperança",
            Cidade: "Goiânia",
            Estado: "GO",
            CadastroPendente: true);

        _identidadeApi.Usuarios[propPendenteId] = new UsuarioResumoDto(
            Id: propPendenteId,
            NomeCompleto: "José da Fazenda",
            Email: string.Empty,
            TipoPerfil: TipoPerfilUsuario.Proprietario,
            Role: VetAppRoles.Proprietario,
            CadastroPendente: true);

        var criado = await _service.CriarAnimalPeloVeterinarioAsync(
            vetId,
            new CriarAnimalPeloVeterinarioRequest(
                Nome: "Estrela",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga",
                IdadeMeses: 48,
                TamanhoCm: 152m,
                PesoKg: 450m,
                Alimentacao: "Pasto",
                AmbienteVive: "Baia",
                Proprietario: new ProprietarioPendenteRequest("José da Fazenda", "(62) 99999-1111")));

        Assert.That(criado.IsSuccess, Is.True);
        Assert.That(criado.Value.ProprietarioId, Is.EqualTo(propPendenteId));
        Assert.That(criado.Value.CadastradoPorVeterinarioId, Is.EqualTo(vetId));
        Assert.That(criado.Value.ProprietarioCadastroPendente, Is.True);
        Assert.That(_acessoApi.AcessosAutomaticos, Contains.Item((criado.Value.Id, propPendenteId, vetId)));

        // Enquanto pendente, o veterinário autor consegue editar.
        var edicaoAutor = await _service.AtualizarAnimalAsync(
            criado.Value.Id,
            vetId,
            new AtualizarAnimalRequest("Estrela II", EspecieAnimal.Equino, "Mangalarga", 49, 152m, 460m, "Pasto", "Baia"),
            VetAppRoles.Veterinario);
        Assert.That(edicaoAutor.IsSuccess, Is.True);
        Assert.That(edicaoAutor.Value.Nome, Is.EqualTo("Estrela II"));

        // Outro veterinário não consegue editar.
        var edicaoOutroVet = await _service.AtualizarAnimalAsync(
            criado.Value.Id,
            outroVetId,
            new AtualizarAnimalRequest("Hack", EspecieAnimal.Equino, "Mangalarga", 49, 152m, 460m, "Pasto", "Baia"),
            VetAppRoles.Veterinario);
        Assert.That(edicaoOutroVet.IsFailure, Is.True);
        Assert.That(edicaoOutroVet.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        // Após o proprietário ativar a conta, o veterinário não pode mais editar nem inativar.
        _identidadeApi.Usuarios[propPendenteId] = _identidadeApi.Usuarios[propPendenteId] with { CadastroPendente = false };

        var edicaoAposAtivacao = await _service.AtualizarAnimalAsync(
            criado.Value.Id,
            vetId,
            new AtualizarAnimalRequest("Bloqueado", EspecieAnimal.Equino, "Mangalarga", 50, 152m, 465m, "Pasto", "Baia"),
            VetAppRoles.Veterinario);
        Assert.That(edicaoAposAtivacao.IsFailure, Is.True);
        Assert.That(edicaoAposAtivacao.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        var inativacaoAposAtivacao = await _service.InativarAnimalAsync(criado.Value.Id, vetId, VetAppRoles.Veterinario);
        Assert.That(inativacaoAposAtivacao.IsFailure, Is.True);
        Assert.That(inativacaoAposAtivacao.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        // O proprietário agora ativo consegue editar e inativar normalmente.
        var inativacaoProprietario = await _service.InativarAnimalAsync(criado.Value.Id, propPendenteId, VetAppRoles.Proprietario);
        Assert.That(inativacaoProprietario.IsSuccess, Is.True);
    }

    private sealed class StubAcessoModuleApi : IAcessoModuleApi
    {
        public bool Autorizado { get; set; }
        public List<(Guid AnimalId, Guid ProprietarioId, Guid VeterinarioId)> AcessosAutomaticos { get; } = [];

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(
            Guid veterinarioId,
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Autorizado));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(
            Guid veterinarioId,
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Autorizado));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result> ConcederAcessoAutomaticoAsync(
            Guid animalId,
            Guid proprietarioId,
            Guid veterinarioId,
            CancellationToken cancellationToken = default)
        {
            AcessosAutomaticos.Add((animalId, proprietarioId, veterinarioId));
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class StubIdentidadeModuleApi : IIdentidadeModuleApi
    {
        public Dictionary<Guid, UsuarioResumoDto> Usuarios { get; } = [];
        public ProprietarioPendenteDto? ProprietarioPendenteRetornado { get; set; }

        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Usuarios.TryGetValue(userId, out var u)
                ? Result.Success(u)
                : Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(
            IReadOnlyCollection<Guid> userIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<Guid, UsuarioResumoDto> dict = Usuarios
                .Where(kv => userIds.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value);
            return Task.FromResult(Result.Success(dict));
        }

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(
            Guid veterinarioId,
            ProprietarioPendenteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ProprietarioPendenteRetornado is not null
                ? Result.Success(ProprietarioPendenteRetornado)
                : Result.Failure<ProprietarioPendenteDto>(Error.Conflict("Identidade.ProprietarioJaCadastrado", "Já cadastrado.")));

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ProprietarioPendenteRetornado is not null && ProprietarioPendenteRetornado.Id == proprietarioId
                ? Result.Success(ProprietarioPendenteRetornado)
                : Result.Failure<ProprietarioPendenteDto>(Error.NotFound("Identidade.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>(
                ProprietarioPendenteRetornado is null ? [] : [ProprietarioPendenteRetornado]));

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
            string termo,
            int limite = 10,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>([]));

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(
            string identificador,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Não encontrado.")));

        public Task<Result<string?>> ObterAssinaturaStorageKeyAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<string?>(null));

        public Task<Result<VetApp.Shared.Contracts.Financeiro.DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<VetApp.Shared.Contracts.Financeiro.DadosPixVeterinarioDto?>(null));

        public Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(StatusPlano.Trial));
    }
}
