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
    private Guid _outroProprietarioId;
    private Guid _veterinarioId;
    private Guid _outroVeterinarioId;
    private Guid _animalId;
    private Guid _loteId;
    private Guid _loteOutroProprietarioId;
    private Guid _loteVazioId;
    private Guid _atendimentoId;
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
        _outroProprietarioId = Guid.NewGuid();
        _veterinarioId = Guid.NewGuid();
        _outroVeterinarioId = Guid.NewGuid();
        _animalId = Guid.NewGuid();
        _loteId = Guid.NewGuid();
        _loteOutroProprietarioId = Guid.NewGuid();
        _loteVazioId = Guid.NewGuid();
        _atendimentoId = Guid.NewGuid();

        _service = new FinanceiroService(
            _dbContext,
            new StubAnimaisModuleApi(_animalId, _proprietarioId),
            new StubManejoModuleApi(
                _loteId,
                _proprietarioId,
                _loteOutroProprietarioId,
                _outroProprietarioId,
                _loteVazioId,
                _animalId,
                totalCabecasAtivas: 4),
            new StubAcessoModuleApi(),
            new StubIdentidadeModuleApi(_veterinarioId),
            new StubAtendimentoClinicoModuleApi(_atendimentoId, _animalId, _veterinarioId),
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
        var result = await _service.SalvarResumoVisitaAsync(_veterinarioId, _atendimentoId, new SalvarResumoFinanceiroVisitaRequest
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

    /// <summary>
    /// Garante que um proprietário não pode lançar custos em um lote pertencente a outro proprietário.
    /// </summary>
    [Test]
    public async Task CriarLancamentoAsync_ComLoteDeOutroProprietario_DeveRetornarForbidden()
    {
        var result = await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            LoteId = _loteOutroProprietarioId,
            Categoria = CategoriaCusto.RacaoAlimentacao,
            Descricao = "Tentativa indevida em lote alheio",
            Valor = 500m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = true
        });

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
        Assert.That(result.Error.Code, Is.EqualTo("Financeiro.LoteDeOutroProprietario"));
    }

    /// <summary>
    /// Garante que rateio em lote com zero animais ativos não gera divisão por zero e mantém valor rateado nulo.
    /// </summary>
    [Test]
    public async Task CriarLancamentoAsync_ComRateioEmLoteVazio_DeveRetornarValorRateadoNulo()
    {
        var result = await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            LoteId = _loteVazioId,
            Categoria = CategoriaCusto.Insumo,
            Descricao = "Sal mineral lote vazio",
            Valor = 200m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = true
        });

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.TotalAnimaisNoLote, Is.EqualTo(0));
        Assert.That(result.Value.ValorRateadoPorCabeca, Is.Null);
    }

    /// <summary>
    /// Garante que o resumo da propriedade agrega corretamente os custos por lote com cabeças ativas e custo rateado por cabeça.
    /// </summary>
    [Test]
    public async Task ObterResumoPropriedadeAsync_ComLancamentosEmLote_DeveRetornarAgregacaoPorLote()
    {
        await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            LoteId = _loteId,
            Categoria = CategoriaCusto.RacaoAlimentacao,
            Descricao = "Ração concentrada",
            Valor = 800m,
            DataLancamento = new DateOnly(2026, 12, 21),
            RatearPorLote = true
        });

        await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            LoteId = _loteId,
            Categoria = CategoriaCusto.Insumo,
            Descricao = "Cerca elétrica do piquete",
            Valor = 200m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = false
        });

        var resumo = await _service.ObterResumoPropriedadeAsync(_proprietarioId);

        Assert.That(resumo.IsSuccess, Is.True);
        Assert.That(resumo.Value.PorLote, Is.Not.Null);
        Assert.That(resumo.Value.PorLote!.Count, Is.EqualTo(1));
        var porLote = resumo.Value.PorLote[0];
        Assert.That(porLote.LoteId, Is.EqualTo(_loteId));
        Assert.That(porLote.NomeLote, Is.EqualTo("Lote Engorda"));
        Assert.That(porLote.ValorTotal, Is.EqualTo(1000m));
        Assert.That(porLote.QuantidadeLancamentos, Is.EqualTo(2));
        Assert.That(porLote.TotalAnimaisAtivos, Is.EqualTo(4));
        Assert.That(porLote.CustoRateadoPorCabeca, Is.EqualTo(200m));
    }

    /// <summary>
    /// Garante que atualização e exclusão de lançamentos respeitam o isolamento entre proprietários.
    /// </summary>
    [Test]
    public async Task AtualizarEExcluirLancamentoAsync_ComPosseValidaEInvalida_DeveAplicarRegrasCorretamente()
    {
        var criado = await _service.CriarLancamentoAsync(_proprietarioId, new CriarLancamentoCustoRequest
        {
            AnimalId = _animalId,
            Categoria = CategoriaCusto.Medicamento,
            Descricao = "Custo inicial",
            Valor = 100m,
            DataLancamento = new DateOnly(2026, 12, 20),
            RatearPorLote = false
        });
        Assert.That(criado.IsSuccess, Is.True);

        var atualizacaoIndevida = await _service.AtualizarLancamentoAsync(_outroProprietarioId, criado.Value.Id, new AtualizarLancamentoCustoRequest
        {
            AnimalId = _animalId,
            Categoria = CategoriaCusto.Exame,
            Descricao = "Invasão",
            Valor = 50m,
            DataLancamento = new DateOnly(2026, 12, 20),
            RatearPorLote = false
        });
        Assert.That(atualizacaoIndevida.IsFailure, Is.True);
        Assert.That(atualizacaoIndevida.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        var atualizado = await _service.AtualizarLancamentoAsync(_proprietarioId, criado.Value.Id, new AtualizarLancamentoCustoRequest
        {
            AnimalId = _animalId,
            Categoria = CategoriaCusto.Exame,
            Descricao = "Custo revisado",
            Valor = 175.50m,
            DataLancamento = new DateOnly(2026, 12, 21),
            RatearPorLote = false
        });
        Assert.That(atualizado.IsSuccess, Is.True);
        Assert.That(atualizado.Value.Descricao, Is.EqualTo("Custo revisado"));
        Assert.That(atualizado.Value.Valor, Is.EqualTo(175.50m));

        var exclusaoIndevida = await _service.ExcluirLancamentoAsync(_outroProprietarioId, criado.Value.Id);
        Assert.That(exclusaoIndevida.IsFailure, Is.True);
        Assert.That(exclusaoIndevida.Error.Type, Is.EqualTo(ErrorType.Forbidden));

        var excluido = await _service.ExcluirLancamentoAsync(_proprietarioId, criado.Value.Id);
        Assert.That(excluido.IsSuccess, Is.True);

        var segundoDelete = await _service.ExcluirLancamentoAsync(_proprietarioId, criado.Value.Id);
        Assert.That(segundoDelete.IsFailure, Is.True);
        Assert.That(segundoDelete.Error.Type, Is.EqualTo(ErrorType.NotFound));
    }

    /// <summary>
    /// Garante que salvar resumo de visita valida existência e autoria do atendimento clínico.
    /// </summary>
    [Test]
    public async Task SalvarResumoVisitaAsync_AtendimentoInexistenteOuOutroVet_DeveBloquear()
    {
        var inexistente = await _service.SalvarResumoVisitaAsync(_veterinarioId, Guid.NewGuid(), new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 200m
        });
        Assert.That(inexistente.IsFailure, Is.True);
        Assert.That(inexistente.Error.Type, Is.EqualTo(ErrorType.NotFound));

        var outroVet = await _service.SalvarResumoVisitaAsync(_outroVeterinarioId, _atendimentoId, new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 200m
        });
        Assert.That(outroVet.IsFailure, Is.True);
        Assert.That(outroVet.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante que apenas o proprietário do animal atendido (ou o veterinário autor) pode consultar o resumo da visita.
    /// </summary>
    [Test]
    public async Task ObterResumoVisitaAsync_OutroProprietario_DeveRetornarForbidden()
    {
        var salvo = await _service.SalvarResumoVisitaAsync(_veterinarioId, _atendimentoId, new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 250m,
            IncluirNoPdf = true
        });
        Assert.That(salvo.IsSuccess, Is.True);

        var donoPermitido = await _service.ObterResumoVisitaAsync(_proprietarioId, isVeterinario: false, _atendimentoId);
        Assert.That(donoPermitido.IsSuccess, Is.True);

        var outroDono = await _service.ObterResumoVisitaAsync(_outroProprietarioId, isVeterinario: false, _atendimentoId);
        Assert.That(outroDono.IsFailure, Is.True);
        Assert.That(outroDono.Error.Type, Is.EqualTo(ErrorType.Forbidden));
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

    private sealed class StubManejoModuleApi(
        Guid loteId,
        Guid proprietarioId,
        Guid loteOutroProprietarioId,
        Guid outroProprietarioId,
        Guid loteVazioId,
        Guid animalId,
        int totalCabecasAtivas) : IManejoModuleApi
    {
        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAtivosDoLoteAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>(id == loteId ? [animalId] : []));

        public Task<Result<int>> ContarAnimaisAtivosDoLoteAsync(Guid id, CancellationToken ct = default)
        {
            if (id == loteId) return Task.FromResult(Result.Success(totalCabecasAtivas));
            if (id == loteOutroProprietarioId) return Task.FromResult(Result.Success(2));
            if (id == loteVazioId) return Task.FromResult(Result.Success(0));
            return Task.FromResult(Result.Failure<int>(Error.NotFound("Manejo.LoteNaoEncontrado", "Não encontrado.")));
        }

        public Task<Result<IReadOnlyList<Guid>>> ListarLotesAtivosDoAnimalAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>(id == animalId ? [loteId] : []));

        public Task<Result<LoteResumoModuloDto>> ObterResumoLoteAsync(Guid id, CancellationToken ct = default)
        {
            if (id == loteId) return Task.FromResult(Result.Success(new LoteResumoModuloDto(loteId, proprietarioId, "Lote Engorda", true, totalCabecasAtivas)));
            if (id == loteOutroProprietarioId) return Task.FromResult(Result.Success(new LoteResumoModuloDto(loteOutroProprietarioId, outroProprietarioId, "Lote Alheio", true, 2)));
            if (id == loteVazioId) return Task.FromResult(Result.Success(new LoteResumoModuloDto(loteVazioId, proprietarioId, "Lote Vazio", true, 0)));
            return Task.FromResult(Result.Failure<LoteResumoModuloDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Não encontrado.")));
        }
    }

    private sealed class StubAtendimentoClinicoModuleApi(Guid atendimentoId, Guid animalId, Guid veterinarioId) : IAtendimentoClinicoModuleApi
    {
        public Task<Result<IReadOnlyDictionary<Guid, DateTime>>> ObterUltimosAtendimentosPorAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, DateTime>>(new Dictionary<Guid, DateTime>()));

        public Task<Result<AtendimentoResumoModuloDto>> ObterResumoAtendimentoAsync(
            Guid id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(id == atendimentoId
                ? Result.Success(new AtendimentoResumoModuloDto(atendimentoId, animalId, veterinarioId))
                : Result.Failure<AtendimentoResumoModuloDto>(Error.NotFound("AtendimentoClinico.NaoEncontrado", "Atendimento não encontrado.")));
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
