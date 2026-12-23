using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Financeiro.Data;
using VetApp.Modules.Financeiro.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Financeiro;

/// <summary>
/// Testes unitários em NUnit para o <see cref="FinanceiroService"/> (rateio de lote por cabeça, isolamento e resumo da visita com Pix).
/// </summary>
[TestFixture]
public sealed class FinanceiroServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private FinanceiroDbContext _dbContext = null!;
    private Guid _proprietarioId;
    private Guid _veterinarioId;
    private Guid _animalId;
    private Guid _loteId;
    private FinanceiroService _service = null!;

    /// <summary>
    /// Inicializa banco SQLite em memória isolado e stubs determinísticos antes de cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<FinanceiroDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new FinanceiroDbContext(options);
        _dbContext.Database.EnsureCreated();

        _proprietarioId = Guid.NewGuid();
        _veterinarioId = Guid.NewGuid();
        _animalId = Guid.NewGuid();
        _loteId = Guid.NewGuid();

        _service = new FinanceiroService(
            _dbContext,
            new StubAnimaisModuleApi(_animalId, _proprietarioId),
            new StubManejoModuleApi(_loteId, _animalId, totalCabecasAtivas: 4),
            new StubAcessoModuleApi(),
            new StubIdentidadeModuleApi(_veterinarioId),
            TimeProvider.System);
    }

    /// <summary>
    /// Libera o contexto e a conexão SQLite ao final de cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante que o custo consolidado do animal soma custos diretos mais a parcela rateada do lote ativo (R$ 1000 / 4 = R$ 250).
    /// </summary>
    [Test]
    public async Task ObterCustoAnimalAsync_ComLancamentoDiretoERateioDeLote_DeveSomarParcelaRateadaPorCabeca()
    {
        var direto = await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            AnimalId = _animalId,
            Categoria = CategoriaCusto.Medicamento,
            Descricao = "Antibiótico individual",
            Valor = 120m,
            DataLancamento = new DateOnly(2026, 12, 20),
            RatearPorLote = false
        });
        Assert.That(direto.IsSuccess, Is.True);

        var lote = await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            LoteId = _loteId,
            Categoria = CategoriaCusto.RacaoAlimentacao,
            Descricao = "Suplemento mineral do lote",
            Valor = 1000m,
            DataLancamento = new DateOnly(2026, 12, 21),
            RatearPorLote = true
        });
        Assert.That(lote.IsSuccess, Is.True);
        Assert.That(lote.Value.ValorRateadoPorCabeca, Is.EqualTo(250m));
        Assert.That(lote.Value.TotalAnimaisNoLote, Is.EqualTo(4));

        var resumo = await _service.ObterCustoAnimalAsync(_proprietarioId, isVeterinario: false, _animalId);
        Assert.That(resumo.IsSuccess, Is.True);
        Assert.That(resumo.Value.TotalCustosDiretos, Is.EqualTo(120m));
        Assert.That(resumo.Value.TotalCustosRateadosLote, Is.EqualTo(250m));
        Assert.That(resumo.Value.CustoTotal, Is.EqualTo(370m));
    }

    /// <summary>
    /// Garante que o resumo financeiro da visita calcula o valor líquido e enriquece o payload Pix BR Code.
    /// </summary>
    [Test]
    public async Task SalvarResumoVisitaAsync_ComChavePixConfigurada_DeveRetornarTotalEPayloadPix()
    {
        var atendimentoId = Guid.NewGuid();
        var result = await _service.SalvarResumoVisitaAsync(_veterinarioId, atendimentoId, new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 300m,
            ValorMedicacoes = 150m,
            ValorDeslocamento = 50m,
            Desconto = 25m,
            ObservacoesPagamento = "Pix na hora",
            IncluirNoPdf = true
        });

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.ValorTotal, Is.EqualTo(475m));
        Assert.That(result.Value.DadosPix, Is.Not.Null);
        Assert.That(result.Value.DadosPix!.PayloadCopiaECola, Does.StartWith("000201"));
    }

    private sealed class StubAnimaisModuleApi(Guid animalId, Guid proprietarioId) : IAnimaisModuleApi
    {
        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(id == animalId
                ? Result.Success(new AnimalResumoDto(animalId, proprietarioId, "Touro Nelore", EspecieAnimal.Bovino, "Nelore", Ativo: true, IdadeMeses: 36, PesoKg: 520m))
                : Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<AnimalResumoDto>>([]));

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(Guid propId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<AnimalResumoDto>>([]));

        public Task<Result<int>> AtualizarPesosEmLoteAsync(IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success(pesosPorAnimalId.Count));

        public Task<Result> VincularFiliacaoCriaAsync(Guid animalCriaId, Guid maeId, Guid? paiId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class StubManejoModuleApi(Guid loteId, Guid animalId, int totalCabecasAtivas) : IManejoModuleApi
    {
        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAtivosDoLoteAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([animalId]));

        public Task<Result<int>> ContarAnimaisAtivosDoLoteAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(id == loteId
                ? Result.Success(totalCabecasAtivas)
                : Result.Failure<int>(Error.NotFound("Manejo.LoteNaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyList<Guid>>> ListarLotesAtivosDoAnimalAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>(id == animalId ? [loteId] : []));
    }

    private sealed class StubAcessoModuleApi : IAcessoModuleApi
    {
        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid vetId, Guid animalId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success(true));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid vetId, Guid animalId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success(true));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid vetId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class StubIdentidadeModuleApi(Guid veterinarioId) : IIdentidadeModuleApi
    {
        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Id.NaoEncontrado", "Não encontrado.")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(new Dictionary<Guid, UsuarioResumoDto>()));

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid vetId, ProprietarioPendenteRequest req, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid propId, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(Guid vetId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>([]));

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>> BuscarVeterinariosAsync(string termo, int limite = 10, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>([]));

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(string id, CancellationToken ct = default) =>
            Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Id.NaoEncontrado", "Não encontrado.")));

        public Task<Result<string?>> ObterAssinaturaStorageKeyAsync(Guid vetId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<string?>(null));

        public Task<Result<DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(Guid vetId, CancellationToken ct = default) =>
            Task.FromResult(vetId == veterinarioId
                ? Result.Success<DadosPixVeterinarioDto?>(new DadosPixVeterinarioDto("vet@vetporte.com.br", "Dr. Carlos Vet", "Goiania"))
                : Result.Success<DadosPixVeterinarioDto?>(null));

        public Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult(Result.Success(StatusPlano.Trial));
    }
}
