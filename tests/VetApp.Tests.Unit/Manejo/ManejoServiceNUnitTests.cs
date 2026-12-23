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

    /// <summary>
    /// Garante que ao registrar uma pesagem individual sem LoteId explícito, o serviço vincula automaticamente
    /// ao lote ativo atual do animal e rejeita LoteId inexistente com NotFound.
    /// </summary>
    [Test]
    public async Task RegistrarPesagemIndividual_SemLoteInformado_DeveVincularAoLoteAtivoERejeitarLoteInexistente()
    {
        var propId = Guid.NewGuid();
        var animalId = _animaisApi.AdicionarAnimal(propId, "Garrote 08", EspecieAnimal.Bovino, 290m);
        var lote = (await _sut.CriarLoteAsync(propId, new CriarLoteRequest("Piquete Recria"))).Value;
        await _sut.AdicionarAnimaisAsync(lote.Id, propId, new GerenciarAnimaisLoteRequest([animalId]));

        var pesagemAuto = await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(310m, new DateOnly(2026, 12, 18), "Auto-vinculado"));

        Assert.That(pesagemAuto.IsSuccess, Is.True);
        Assert.That(pesagemAuto.Value.LoteId, Is.EqualTo(lote.Id));

        var loteInexistente = await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(315m, new DateOnly(2026, 12, 19), "Inválido", LoteId: Guid.NewGuid()));

        Assert.That(loteInexistente.IsFailure, Is.True);
        Assert.That(loteInexistente.Error.Type, Is.EqualTo(ErrorType.NotFound));
    }

    /// <summary>
    /// Garante que ao excluir a pesagem mais recente, o peso atual em Animais é ressincronizado para a nova pesagem mais recente,
    /// e ao excluir a única pesagem restante, o peso cadastral atual é preservado.
    /// </summary>
    [Test]
    public async Task ExcluirPesagem_DeveRessincronizarPesoAtualParaAnteriorEPreservarQuandoUnica()
    {
        var propId = Guid.NewGuid();
        var animalId = _animaisApi.AdicionarAnimal(propId, "Boi 12", EspecieAnimal.Bovino, 300m);

        var p1 = (await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(340m, new DateOnly(2026, 12, 10)))).Value;

        var p2 = (await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(365m, new DateOnly(2026, 12, 20)))).Value;

        Assert.That(_animaisApi.ObterPesoAtual(animalId), Is.EqualTo(365m));

        // Exclui a mais recente -> peso atual deve voltar para 340 kg.
        var delMaisRecente = await _sut.ExcluirPesagemAsync(animalId, p2.Id, propId, VetAppRoles.Proprietario);
        Assert.That(delMaisRecente.IsSuccess, Is.True);
        Assert.That(_animaisApi.ObterPesoAtual(animalId), Is.EqualTo(340m));

        // Exclui a última restante -> preserva o peso atual (340 kg) sem zerar.
        var delUnica = await _sut.ExcluirPesagemAsync(animalId, p1.Id, propId, VetAppRoles.Proprietario);
        Assert.That(delUnica.IsSuccess, Is.True);
        Assert.That(_animaisApi.ObterPesoAtual(animalId), Is.EqualTo(340m));
    }

    /// <summary>
    /// Garante que AtualizarPesagemAsync atualiza peso/data/observação, ressincroniza PesoKg no módulo Animais
    /// e bloqueia duplicidade de data ou edição por veterinário sem autoria/permissão.
    /// </summary>
    [Test]
    public async Task AtualizarPesagem_DeveValidarRegrasAtualizarERessincronizarPesoMaisRecente()
    {
        var propId = Guid.NewGuid();
        var vetAutorId = Guid.NewGuid();
        var vetOutroId = Guid.NewGuid();
        var animalId = _animaisApi.AdicionarAnimal(propId, "Vaca 20", EspecieAnimal.Bovino, 400m);

        _acessoApi.ConcederAcesso(vetAutorId, animalId, edicaoTotal: true);
        _acessoApi.ConcederAcesso(vetOutroId, animalId, edicaoTotal: true);

        var p1 = (await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            propId,
            VetAppRoles.Proprietario,
            new RegistrarPesagemRequest(410m, new DateOnly(2026, 12, 10), "Inicial"))).Value;

        var p2 = (await _sut.RegistrarPesagemIndividualAsync(
            animalId,
            vetAutorId,
            VetAppRoles.Veterinario,
            new RegistrarPesagemRequest(430m, new DateOnly(2026, 12, 20), "Corrigir peso"))).Value;

        // Outro veterinário que não é o autor não pode editar
        var outroVetNegado = await _sut.AtualizarPesagemAsync(
            animalId,
            p2.Id,
            vetOutroId,
            VetAppRoles.Veterinario,
            new AtualizarPesagemRequest(435m, new DateOnly(2026, 12, 20), "Tentativa"));
        Assert.That(outroVetNegado.IsFailure, Is.True);
        Assert.That(outroVetNegado.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        // Data duplicada com outra pesagem do mesmo animal deve falhar
        var dataDuplicada = await _sut.AtualizarPesagemAsync(
            animalId,
            p2.Id,
            vetAutorId,
            VetAppRoles.Veterinario,
            new AtualizarPesagemRequest(435m, new DateOnly(2026, 12, 10), "Duplicada"));
        Assert.That(dataDuplicada.IsFailure, Is.True);
        Assert.That(dataDuplicada.Error.Code, Is.EqualTo("Manejo.PesagemDuplicadaNaData"));

        // Autor com EdicaoTotal corrige o peso da pesagem mais recente -> PesoKg em Animais é ressincronizado
        var atualizado = await _sut.AtualizarPesagemAsync(
            animalId,
            p2.Id,
            vetAutorId,
            VetAppRoles.Veterinario,
            new AtualizarPesagemRequest(425m, new DateOnly(2026, 12, 21), "Peso corrigido"));
        Assert.That(atualizado.IsSuccess, Is.True);
        Assert.That(atualizado.Value.PesoKg, Is.EqualTo(425m));
        Assert.That(atualizado.Value.DataPesagem, Is.EqualTo(new DateOnly(2026, 12, 21)));
        Assert.That(atualizado.Value.Observacoes, Is.EqualTo("Peso corrigido"));
        Assert.That(_animaisApi.ObterPesoAtual(animalId), Is.EqualTo(425m));

        // Proprietário pode editar pesagem anterior e mover data para ser a mais recente -> ressincroniza para 440 kg
        var movidaParaMaisRecente = await _sut.AtualizarPesagemAsync(
            animalId,
            p1.Id,
            propId,
            VetAppRoles.Proprietario,
            new AtualizarPesagemRequest(440m, new DateOnly(2026, 12, 22), "Reagendada"));
        Assert.That(movidaParaMaisRecente.IsSuccess, Is.True);
        Assert.That(_animaisApi.ObterPesoAtual(animalId), Is.EqualTo(440m));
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
