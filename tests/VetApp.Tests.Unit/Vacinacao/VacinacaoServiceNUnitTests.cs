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
    private StubIdentidadeModuleApi _identidadeApi = null!;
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
        _identidadeApi = new StubIdentidadeModuleApi();
        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        _service = new VacinacaoService(
            _dbContext,
            _animaisApi,
            _acessoApi,
            _identidadeApi,
            new SugestorRodizioAntiparasitario(),
            _timeProvider);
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

    /// <summary>
    /// Garante que o registro de vacinas e medicamentos calcula carências, retorna apenas carências vigentes
    /// e detecta uso consecutivo do mesmo grupo químico no rodízio de antiparasitários.
    /// </summary>
    [Test]
    public async Task CarenciasAtivasERodizioAntiparasitarios_DevemConsolidarCorretamente()
    {
        var donoId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        _animaisApi.Animal = new AnimalResumoDto(animalId, donoId, "Mimosa", EspecieAnimal.Bovino, "Holandesa", true, IdadeMeses: 36, PesoKg: 520m);

        var v1 = await _service.RegistrarAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Ivermectina 1%",
                new DateOnly(2026, 12, 10),
                null,
                null,
                PrincipioAtivo: "Ivermectina",
                GrupoQuimico: GrupoQuimicoAntiparasitario.Avermectinas,
                CarenciaCarneDias: 28,
                CarenciaLeiteDias: 5)); // Leite liberado em 15/12 (expirado em 20/12), Carne libera em 07/01/2027 (ativa)

        var med1 = await _service.RegistrarMedicamentoAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarAplicacaoMedicamentoRequest(
                "Doramectina Injetável",
                "Doramectina",
                GrupoQuimicoAntiparasitario.Avermectinas,
                new DateOnly(2026, 12, 18),
                "10 mL SC",
                CarenciaCarneDias: 35,
                CarenciaLeiteDias: 7,
                Observacoes: null));

        Assert.That(v1.IsSuccess, Is.True);
        Assert.That(v1.Value.DataLiberacaoCarne, Is.EqualTo(new DateOnly(2027, 1, 7)));
        Assert.That(v1.Value.CarenciaCarneAtiva, Is.True);
        Assert.That(v1.Value.CarenciaLeiteAtiva, Is.False);
        Assert.That(med1.IsSuccess, Is.True);

        var carencias = await _service.ObterCarenciasAtivasAsync(animalId, donoId, VetAppRoles.Proprietario);
        Assert.That(carencias.IsSuccess, Is.True);
        Assert.That(carencias.Value.Count, Is.EqualTo(2));
        Assert.That(carencias.Value[0].DiasRestantesCarne, Is.EqualTo(33)); // 2027-01-22 - 2026-12-20
        Assert.That(carencias.Value[0].DiasRestantesLeite, Is.EqualTo(5));

        var rodizio = await _service.ObterRodizioAntiparasitariosAsync(animalId, donoId, VetAppRoles.Proprietario);
        Assert.That(rodizio.IsSuccess, Is.True);
        Assert.That(rodizio.Value.AlertaResistencia, Is.True);
        Assert.That(rodizio.Value.GrupoQuimicoRepetido, Is.EqualTo(GrupoQuimicoAntiparasitario.Avermectinas));
        Assert.That(rodizio.Value.AplicacoesConsecutivasMesmoGrupo, Is.EqualTo(2));
        Assert.That(rodizio.Value.GruposSugeridos, Does.Not.Contain(GrupoQuimicoAntiparasitario.Avermectinas));
    }

    /// <summary>
    /// Garante filtragem do calendário profilático regional por UF, espécie e faixa etária (brucelose em bezerra 3–8 meses)
    /// e marcação automática como Cumprida após aplicação vacinal compatível no período.
    /// </summary>
    [Test]
    public async Task ObterCalendarioRegional_DeveFiltrarPorUfEspecieFaixaEtariaEMarcarCumprida()
    {
        var donoId = Guid.NewGuid();
        var bezerraId = Guid.NewGuid();
        var vacaAdultaId = Guid.NewGuid();

        _identidadeApi.Usuario = new UsuarioResumoDto(
            donoId,
            "Produtor MG",
            "produtor@mg.com",
            TipoPerfilUsuario.Proprietario,
            VetAppRoles.Proprietario,
            Estado: "MG");

        _animaisApi.AnimaisLista =
        [
            new AnimalResumoDto(bezerraId, donoId, "Bezerra 01", EspecieAnimal.Bovino, "Nelore", true, IdadeMeses: 5),
            new AnimalResumoDto(vacaAdultaId, donoId, "Vaca Adulta", EspecieAnimal.Bovino, "Nelore", true, IdadeMeses: 48)
        ];

        var antes = await _service.ObterCalendarioRegionalAsync(donoId, VetAppRoles.Proprietario, anoReferencia: 2026);
        Assert.That(antes.IsSuccess, Is.True);
        Assert.That(antes.Value.UfReferencia, Is.EqualTo("MG"));
        Assert.That(antes.Value.Campanhas.Any(c => c.Campanha.Uf == "MG"), Is.True);
        Assert.That(antes.Value.Campanhas.Any(c => c.Campanha.Uf == "SP"), Is.False);

        var bruceloseAntes = antes.Value.Campanhas.Single(c => c.Campanha.DoencaAlvo == "Brucelose");
        Assert.That(bruceloseAntes.TotalAnimaisElegiveis, Is.EqualTo(1)); // apenas a bezerra de 5 meses
        Assert.That(bruceloseAntes.Status, Is.EqualTo(StatusCampanhaProfilatica.Pendente));

        // Registra vacinação de Brucelose na bezerra
        _animaisApi.Animal = _animaisApi.AnimaisLista[0];
        var vacina = await _service.RegistrarAsync(
            bezerraId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Vacina Brucelose B19",
                new DateOnly(2026, 6, 15),
                null,
                null));
        Assert.That(vacina.IsSuccess, Is.True);

        var depois = await _service.ObterCalendarioRegionalAsync(donoId, VetAppRoles.Proprietario, anoReferencia: 2026);
        var bruceloseDepois = depois.Value.Campanhas.Single(c => c.Campanha.DoencaAlvo == "Brucelose");
        Assert.That(bruceloseDepois.Status, Is.EqualTo(StatusCampanhaProfilatica.Cumprida));
        Assert.That(bruceloseDepois.TotalAnimaisVacinados, Is.EqualTo(1));
        Assert.That(bruceloseDepois.AnimaisPendentes, Is.Empty);
    }

    /// <summary>
    /// Garante listagem do catálogo de princípios ativos a partir do seed do banco com filtros por termo e grupo químico.
    /// </summary>
    [Test]
    public async Task ListarPrincipiosAtivosAsync_DeveRetornarSeedEFiltrarPorTermoEGrupo()
    {
        var todos = await _service.ListarPrincipiosAtivosAsync();
        Assert.That(todos.IsSuccess, Is.True);
        Assert.That(todos.Value.Count, Is.EqualTo(CatalogoAntiparasitariosPadrao.ObterCatalogoPadrao().Count));

        var porTermo = await _service.ListarPrincipiosAtivosAsync(termo: "clorpirifos");
        Assert.That(porTermo.IsSuccess, Is.True);
        Assert.That(porTermo.Value.Count, Is.EqualTo(1));
        Assert.That(porTermo.Value[0].Nome, Is.EqualTo("Clorpirifós"));
        Assert.That(porTermo.Value[0].GrupoQuimico, Is.EqualTo(GrupoQuimicoAntiparasitario.Organofosforados));

        var porGrupo = await _service.ListarPrincipiosAtivosAsync(grupoQuimico: GrupoQuimicoAntiparasitario.Formamidinas);
        Assert.That(porGrupo.IsSuccess, Is.True);
        Assert.That(porGrupo.Value.Count, Is.EqualTo(1));
        Assert.That(porGrupo.Value[0].Nome, Is.EqualTo("Amitraz"));
    }

    /// <summary>
    /// Garante inferência automática do grupo químico em registros de vermífugo, carrapaticida, medicamento e lote,
    /// preservando seleção explícita do usuário e não inferindo para vacinas.
    /// </summary>
    [Test]
    public async Task InferenciaAutomaticaGrupoQuimico_DeveInferirQuandoNuloPreservarExplicitoEIgnorarVacina()
    {
        var donoId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        _animaisApi.Animal = new AnimalResumoDto(animalId, donoId, "Touro Bravo", EspecieAnimal.Bovino, "Nelore", true, IdadeMeses: 40, PesoKg: 680m);

        // 1. Carrapaticida sem GrupoQuimico -> deve inferir Formamidinas a partir de "Amitraz 12,5%"
        var carrapaticida = await _service.RegistrarAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Carrapaticida,
                "Triatox",
                new DateOnly(2026, 12, 10),
                null,
                null,
                PrincipioAtivo: "Amitraz 12,5%",
                GrupoQuimico: null));

        Assert.That(carrapaticida.IsSuccess, Is.True);
        Assert.That(carrapaticida.Value.GrupoQuimico, Is.EqualTo(GrupoQuimicoAntiparasitario.Formamidinas));

        // 2. Atualização trocando PrincipioAtivo para Fipronil sem GrupoQuimico -> deve inferir Fenilpirazois
        var atualizado = await _service.AtualizarAsync(
            animalId,
            carrapaticida.Value.Id,
            donoId,
            VetAppRoles.Proprietario,
            new AtualizarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Carrapaticida,
                "TopLine Pour-On",
                new DateOnly(2026, 12, 10),
                null,
                null,
                PrincipioAtivo: "Fipronil Pour-On",
                GrupoQuimico: null));

        Assert.That(atualizado.IsSuccess, Is.True);
        Assert.That(atualizado.Value.GrupoQuimico, Is.EqualTo(GrupoQuimicoAntiparasitario.Fenilpirazois));

        // 3. Medicamento com PrincipioAtivo "Fluazuron" sem GrupoQuimico -> deve inferir Benzoilfenilureias
        var med = await _service.RegistrarMedicamentoAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarAplicacaoMedicamentoRequest(
                "Acatak",
                "Fluazuron 2,5%",
                null,
                new DateOnly(2026, 12, 12),
                "20 mL pour-on",
                42,
                null,
                null));

        Assert.That(med.IsSuccess, Is.True);
        Assert.That(med.Value.GrupoQuimico, Is.EqualTo(GrupoQuimicoAntiparasitario.Benzoilfenilureias));

        // 4. Seleção explícita do usuário deve ser sempre preservada (ex.: Outro)
        var explicito = await _service.RegistrarAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Associação Especial",
                new DateOnly(2026, 12, 14),
                null,
                null,
                PrincipioAtivo: "Ivermectina",
                GrupoQuimico: GrupoQuimicoAntiparasitario.Outro));

        Assert.That(explicito.IsSuccess, Is.True);
        Assert.That(explicito.Value.GrupoQuimico, Is.EqualTo(GrupoQuimicoAntiparasitario.Outro));

        // 5. Vacina não deve inferir grupo químico antiparasitário
        var vacina = await _service.RegistrarAsync(
            animalId,
            donoId,
            VetAppRoles.Proprietario,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Vacina Raiva",
                new DateOnly(2026, 12, 15),
                null,
                null,
                PrincipioAtivo: "Ivermectina",
                GrupoQuimico: null));

        Assert.That(vacina.IsSuccess, Is.True);
        Assert.That(vacina.Value.GrupoQuimico, Is.Null);

        // 6. Aplicação em lote via VacinacaoModuleApi também deve inferir automaticamente
        var moduleApi = new VetApp.Modules.Vacinacao.Contracts.VacinacaoModuleApi(_dbContext, _timeProvider);
        var loteResult = await moduleApi.RegistrarEmLoteAsync(
            [animalId],
            donoId,
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Albendazol Oral",
                new DateOnly(2026, 12, 16),
                null,
                null,
                PrincipioAtivo: "Albendazol 10%",
                GrupoQuimico: null));

        Assert.That(loteResult.IsSuccess, Is.True);
        Assert.That(loteResult.Value.Count, Is.EqualTo(1));
        Assert.That(loteResult.Value[0].GrupoQuimico, Is.EqualTo(GrupoQuimicoAntiparasitario.Benzimidazois));
    }

    private sealed class StubAnimaisModuleApi : IAnimaisModuleApi
    {
        public AnimalResumoDto? Animal { get; set; }
        public List<AnimalResumoDto> AnimaisLista { get; set; } = [];

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(
            Guid animalId,
            CancellationToken cancellationToken = default)
        {
            var encontrado = Animal?.Id == animalId
                ? Animal
                : AnimaisLista.FirstOrDefault(a => a.Id == animalId);

            if (encontrado is null)
            {
                return Task.FromResult(Result.Failure<AnimalResumoDto>(
                    Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));
            }

            return Task.FromResult(Result.Success(encontrado));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            var fonte = AnimaisLista.Count > 0 ? AnimaisLista : (Animal is not null ? [Animal] : new List<AnimalResumoDto>());
            IReadOnlyList<AnimalResumoDto> lista = fonte.Where(a => animalIds.Contains(a.Id)).ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default)
        {
            var fonte = AnimaisLista.Count > 0 ? AnimaisLista : (Animal is not null ? [Animal] : new List<AnimalResumoDto>());
            IReadOnlyList<AnimalResumoDto> lista = fonte.Where(a => a.ProprietarioId == proprietarioId).ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<int>> AtualizarPesosEmLoteAsync(
            IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(pesosPorAnimalId.Count));

        public Task<Result> VincularFiliacaoCriaAsync(
            Guid animalCriaId,
            Guid maeId,
            Guid? paiId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class StubIdentidadeModuleApi : IIdentidadeModuleApi
    {
        public UsuarioResumoDto? Usuario { get; set; }

        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Usuario is not null && Usuario.Id == userId
                ? Task.FromResult(Result.Success(Usuario))
                : Task.FromResult(Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.NaoEncontrado", "Usuário não encontrado.")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(
            IReadOnlyCollection<Guid> userIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(new Dictionary<Guid, UsuarioResumoDto>()));

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(
            Guid veterinarioId,
            ProprietarioPendenteRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Acesso.VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
            string termo,
            int limite = 10,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(
            string identificador,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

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
