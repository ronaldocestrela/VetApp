using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Manejo.Data;
using VetApp.Modules.Manejo.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Manejo;

/// <summary>
/// Testes unitários em NUnit para o <see cref="ManejoService"/> cobrindo isolamento por proprietário,
/// regra de 1 lote ativo por vez, permissões do veterinário, atomicidade de manejo coletivo e unicidade de pesagem por data.
/// </summary>
[TestFixture]
public sealed class ManejoServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private ManejoDbContext _dbContext = null!;
    private FakeAnimaisModuleApi _animaisApi = null!;
    private FakeAcessoModuleApi _acessoApi = null!;
    private FakeVacinacaoModuleApi _vacinacaoApi = null!;
    private FixedTimeProvider _timeProvider = null!;
    private ManejoService _sut = null!;

    /// <summary>
    /// Configura banco SQLite em memória isolado e fakes de contratos inter-módulos antes de cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ManejoDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new ManejoDbContext(options);
        _dbContext.Database.EnsureCreated();

        _animaisApi = new FakeAnimaisModuleApi();
        _acessoApi = new FakeAcessoModuleApi();
        _vacinacaoApi = new FakeVacinacaoModuleApi();
        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

        _sut = new ManejoService(
            _dbContext,
            _animaisApi,
            _acessoApi,
            _vacinacaoApi,
            new CalculadoraGmdService(),
            _timeProvider);
    }

    /// <summary>
    /// Libera recursos do contexto EF Core e conexão SQLite em memória.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante a regra de 1 lote ativo por animal: vincular ou transferir encerra o vínculo anterior preservando o histórico.
    /// </summary>
    [Test]
    public async Task TransferirAnimais_DeveEncerrarVinculoAnteriorECriarNovoNoDestino()
    {
        var propId = Guid.NewGuid();
        var animalId = _animaisApi.AdicionarAnimal(propId, "Boi 01", EspecieAnimal.Bovino, 420m);

        var lote1 = (await _sut.CriarLoteAsync(propId, new CriarLoteRequest("Lote Recria", "Piquete Norte"))).Value;
        var lote2 = (await _sut.CriarLoteAsync(propId, new CriarLoteRequest("Lote Engorda", "Piquete Sul"))).Value;

        var addResult = await _sut.AdicionarAnimaisAsync(lote1.Id, propId, new GerenciarAnimaisLoteRequest([animalId]));
        Assert.That(addResult.IsSuccess, Is.True);
        Assert.That(addResult.Value.TotalMovimentados, Is.EqualTo(1));

        var transfResult = await _sut.TransferirAnimaisAsync(
            lote1.Id,
            propId,
            new TransferirAnimaisLoteRequest(lote2.Id, [animalId]));

        Assert.That(transfResult.IsSuccess, Is.True);
        Assert.That(transfResult.Value.TotalMovimentados, Is.EqualTo(1));

        var vinculos = await _dbContext.LotesAnimais.Where(la => la.AnimalId == animalId).ToListAsync();
        Assert.That(vinculos.Count, Is.EqualTo(2));
        Assert.That(vinculos.Count(v => v.DataSaidaUtc == null), Is.EqualTo(1));
        Assert.That(vinculos.Single(v => v.DataSaidaUtc == null).LoteId, Is.EqualTo(lote2.Id));
    }

    /// <summary>
    /// Garante isolamento estrito: um proprietário não acessa nem altera lotes de outro proprietário.
    /// </summary>
    [Test]
    public async Task ObterDetalheLote_OutroProprietario_DeveRetornarForbidden()
    {
        var propA = Guid.NewGuid();
        var propB = Guid.NewGuid();
        var lote = (await _sut.CriarLoteAsync(propA, new CriarLoteRequest("Lote A"))).Value;

        var result = await _sut.ObterDetalheLoteAsync(lote.Id, propB, VetAppRoles.Proprietario);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que veterinário com permissão SomenteLeitura é bloqueado ao tentar aplicar vacina ou pesar lote,
    /// enquanto veterinário com EdicaoTotal executa com sucesso.
    /// </summary>
    [Test]
    public async Task AplicarSanitarioLote_VeterinarioSomenteLeituraVsEdicaoTotal_DeveRespeitarPermissao()
    {
        var propId = Guid.NewGuid();
        var vetId = Guid.NewGuid();
        var animalId = _animaisApi.AdicionarAnimal(propId, "Bezerro 10", EspecieAnimal.Bovino, 210m);
        var lote = (await _sut.CriarLoteAsync(propId, new CriarLoteRequest("Lote Bezerros"))).Value;
        await _sut.AdicionarAnimaisAsync(lote.Id, propId, new GerenciarAnimaisLoteRequest([animalId]));

        _acessoApi.ConcederAcesso(vetId, animalId, edicaoTotal: false);

        var request = new AplicarSanitarioLoteRequest(
            TipoAplicacaoSanitaria.Vacina,
            "Febre Aftosa",
            new DateOnly(2026, 12, 20),
            CarenciaCarneDias: 15);

        var negado = await _sut.AplicarSanitarioLoteAsync(lote.Id, vetId, VetAppRoles.Veterinario, request);
        Assert.That(negado.IsFailure, Is.True);
        Assert.That(negado.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(_vacinacaoApi.TotalChamadasEmLote, Is.EqualTo(0));

        _acessoApi.ConcederAcesso(vetId, animalId, edicaoTotal: true);

        var permitido = await _sut.AplicarSanitarioLoteAsync(lote.Id, vetId, VetAppRoles.Veterinario, request);
        Assert.That(permitido.IsSuccess, Is.True);
        Assert.That(permitido.Value.TotalAnimaisAfetados, Is.EqualTo(1));
        Assert.That(permitido.Value.TipoOperacao, Is.EqualTo(TipoOperacaoManejo.Vacinacao));
        Assert.That(_vacinacaoApi.TotalChamadasEmLote, Is.EqualTo(1));
    }

    /// <summary>
    /// Garante unicidade de pesagem por animal/data, idempotência via ClientRequestId e atualização do peso atual no módulo Animais.
    /// </summary>
    [Test]
    public async Task RegistrarPesagemIndividual_MesmaDataRejeitadaEClientRequestIdIdempotente()
    {
        var propId = Guid.NewGuid();
        var animalId = _animaisApi.AdicionarAnimal(propId, "Novilha 05", EspecieAnimal.Bovino, 300m);
        var data = new DateOnly(2026, 12, 20);
        var clientId = Guid.NewGuid();

        var primeira = await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(325m, data, "Curral", null, clientId));

        Assert.That(primeira.IsSuccess, Is.True);
        Assert.That(_animaisApi.ObterPesoAtual(animalId), Is.EqualTo(325m));

        // Reenvio idempotente com mesmo ClientRequestId retorna o mesmo registro sem erro.
        var reenvio = await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(325m, data, "Curral", null, clientId));

        Assert.That(reenvio.IsSuccess, Is.True);
        Assert.That(reenvio.Value.Id, Is.EqualTo(primeira.Value.Id));

        // Segunda pesagem distinta na mesma data deve ser rejeitada.
        var duplicada = await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(330m, data, "Outra pesagem"));

        Assert.That(duplicada.IsFailure, Is.True);
        Assert.That(duplicada.Error.Code, Is.EqualTo("Manejo.PesagemDuplicadaNaData"));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeAnimaisModuleApi : IAnimaisModuleApi
    {
        private readonly Dictionary<Guid, AnimalResumoDto> _animais = new();

        public Guid AdicionarAnimal(Guid proprietarioId, string nome, EspecieAnimal especie, decimal? pesoKg)
        {
            var id = Guid.NewGuid();
            _animais[id] = new AnimalResumoDto(id, proprietarioId, nome, especie, null, true, null, 24, pesoKg);
            return id;
        }

        public decimal? ObterPesoAtual(Guid animalId) => _animais[animalId].PesoKg;

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_animais.TryGetValue(animalId, out var dto)
                ? Result.Success(dto)
                : Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = animalIds
                .Where(_animais.ContainsKey)
                .Select(id => _animais[id])
                .ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = _animais.Values.Where(a => a.ProprietarioId == proprietarioId).ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<int>> AtualizarPesosEmLoteAsync(
            IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId,
            CancellationToken cancellationToken = default)
        {
            var count = 0;
            foreach (var (id, peso) in pesosPorAnimalId)
            {
                if (_animais.TryGetValue(id, out var atual))
                {
                    _animais[id] = atual with { PesoKg = peso };
                    count++;
                }
            }

            return Task.FromResult(Result.Success(count));
        }

        public Task<Result> VincularFiliacaoCriaAsync(
            Guid animalCriaId,
            Guid maeId,
            Guid? paiId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FakeAcessoModuleApi : IAcessoModuleApi
    {
        private readonly Dictionary<(Guid VetId, Guid AnimalId), bool> _acessos = new();

        public void ConcederAcesso(Guid vetId, Guid animalId, bool edicaoTotal) =>
            _acessos[(vetId, animalId)] = edicaoTotal;

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_acessos.ContainsKey((veterinarioId, animalId))));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_acessos.TryGetValue((veterinarioId, animalId), out var edicao) && edicao));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Guid> ids = _acessos.Keys.Where(k => k.VetId == veterinarioId).Select(k => k.AnimalId).ToList();
            return Task.FromResult(Result.Success(ids));
        }

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default)
        {
            _acessos[(veterinarioId, animalId)] = true;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeVacinacaoModuleApi : IVacinacaoModuleApi
    {
        public int TotalChamadasEmLote { get; private set; }

        public Task<Result<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>> ObterResumosSanitariosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>(new Dictionary<Guid, ResumoSanitarioAnimalDto>()));

        public Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CarenciaAtivaDto>>([]));

        public Task<Result<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>> ObterResumosCarenciasAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>(new Dictionary<Guid, ResumoCarenciasAnimalDto>()));

        public Task<Result<IReadOnlyList<RegistroVacinaDto>>> RegistrarEmLoteAsync(
            IReadOnlyCollection<Guid> animalIds,
            Guid registradoPorUserId,
            CriarRegistroVacinaRequest request,
            CancellationToken cancellationToken = default)
        {
            TotalChamadasEmLote++;
            IReadOnlyList<RegistroVacinaDto> dtos = animalIds
                .Select(id => new RegistroVacinaDto(
                    Guid.NewGuid(),
                    id,
                    request.Tipo,
                    request.NomeProduto,
                    request.DataAplicacao,
                    request.ProximaDose,
                    request.Observacoes,
                    registradoPorUserId,
                    false,
                    false,
                    StatusSanitario.EmDia,
                    request.PrincipioAtivo,
                    request.GrupoQuimico,
                    request.CarenciaCarneDias,
                    request.CarenciaLeiteDias))
                .ToList();
            return Task.FromResult(Result.Success(dtos));
        }

        public Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarVacinasVigentesAsync(
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<RegistroVacinaDto>>([]));
    }
}
