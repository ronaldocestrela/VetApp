using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Acesso.Contracts;
using VetApp.Modules.Acesso.Data;
using VetApp.Modules.Acesso.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Acesso;

/// <summary>
/// Testes unitários em NUnit cobrindo regras de negócio do módulo <c>Acesso</c>
/// (convites de 24h, resgate, conflitos, histórico de revogações e contrato <see cref="IAcessoModuleApi"/>).
/// </summary>
[TestFixture]
public sealed class AcessoServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AcessoDbContext _dbContext = null!;
    private StubAnimaisModuleApi _animaisStub = null!;
    private StubIdentidadeModuleApi _identidadeStub = null!;
    private StubVacinacaoModuleApi _vacinacaoStub = null!;
    private StubAtendimentoClinicoModuleApi _atendimentoStub = null!;
    private MutableTimeProvider _timeProvider = null!;
    private AcessoService _service = null!;
    private AcessoModuleApi _moduleApi = null!;

    private Guid _proprietarioId;
    private Guid _outroProprietarioId;
    private Guid _veterinarioId;
    private Guid _animalId;

    /// <summary>
    /// Inicializa banco SQLite em memória, stubs inter-módulos e relógio determinístico antes de cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AcessoDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AcessoDbContext(options);
        _dbContext.Database.EnsureCreated();

        _proprietarioId = Guid.NewGuid();
        _outroProprietarioId = Guid.NewGuid();
        _veterinarioId = Guid.NewGuid();
        _animalId = Guid.NewGuid();

        _animaisStub = new StubAnimaisModuleApi();
        _animaisStub.Animais[_animalId] = new AnimalResumoDto(
            _animalId,
            _proprietarioId,
            "Relâmpago",
            EspecieAnimal.Equino,
            "Quarto de Milha",
            Ativo: true);

        _identidadeStub = new StubIdentidadeModuleApi();
        _identidadeStub.Usuarios[_proprietarioId] = new UsuarioResumoDto(
            _proprietarioId,
            "João da Fazenda",
            "joao@fazenda.com",
            TipoPerfilUsuario.Proprietario,
            VetAppRoles.Proprietario,
            NomePropriedade: "Fazenda Boa Vista",
            Cidade: "Uberaba",
            Estado: "MG");
        _identidadeStub.Usuarios[_veterinarioId] = new UsuarioResumoDto(
            _veterinarioId,
            "Dra. Ana Vet",
            "ana@vet.com",
            TipoPerfilUsuario.Veterinario,
            VetAppRoles.Veterinario,
            Crmv: "12345",
            UfCrmv: "MG");

        _vacinacaoStub = new StubVacinacaoModuleApi();
        _atendimentoStub = new StubAtendimentoClinicoModuleApi();
        _timeProvider = new MutableTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        _service = new AcessoService(_dbContext, _animaisStub, _identidadeStub, _vacinacaoStub, _atendimentoStub, _timeProvider);
        _moduleApi = new AcessoModuleApi(_dbContext);
    }

    /// <summary>
    /// Libera contexto e conexão em memória após cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante geração de convite com validade de 24h e suporte a múltiplos convites pendentes simultâneos.
    /// </summary>
    [Test]
    public async Task GerarConviteAsync_DeveGerarMultiplosConvitesValidosPor24Horas()
    {
        var c1 = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        var c2 = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));

        Assert.That(c1.IsSuccess, Is.True);
        Assert.That(c2.IsSuccess, Is.True);
        Assert.That(c1.Value.CodigoAcesso, Has.Length.EqualTo(8));
        Assert.That(c1.Value.CodigoAcesso, Is.Not.EqualTo(c2.Value.CodigoAcesso));
        Assert.That(c1.Value.ExpiraEmUtc, Is.EqualTo(new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc)));
        Assert.That(c1.Value.Utilizado, Is.False);
    }

    /// <summary>
    /// Garante bloqueio (403 Forbidden) quando outro proprietário tenta gerar convite para animal alheio.
    /// </summary>
    [Test]
    public async Task GerarConviteAsync_QuandoNaoEhDonoDoAnimal_DeveRetornarForbidden()
    {
        var result = await _service.GerarConviteAsync(_outroProprietarioId, new GerarConviteAcessoRequest(_animalId));

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    /// <summary>
    /// Garante resgate com sucesso, concessão ativa via <see cref="IAcessoModuleApi"/> e rejeição de reutilização.
    /// </summary>
    [Test]
    public async Task ResgatarConviteAsync_QuandoValido_DeveConcederAcessoEBloquearReutilizacao()
    {
        var convite = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        Assert.That(convite.IsSuccess, Is.True);

        var resgate = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite.Value.CodigoAcesso.ToLowerInvariant()));

        Assert.That(resgate.IsSuccess, Is.True);
        Assert.That(resgate.Value.Ativo, Is.True);
        Assert.That(resgate.Value.NomeVeterinario, Is.EqualTo("Dra. Ana Vet"));
        Assert.That(resgate.Value.Crmv, Is.EqualTo("12345"));

        var possuiAcesso = await _moduleApi.VeterinarioPossuiAcessoAsync(_veterinarioId, _animalId);
        Assert.That(possuiAcesso.IsSuccess, Is.True);
        Assert.That(possuiAcesso.Value, Is.True);

        var outroVetId = Guid.NewGuid();
        var reutilizacao = await _service.ResgatarConviteAsync(
            outroVetId,
            new ResgatarConviteAcessoRequest(convite.Value.CodigoAcesso));

        Assert.That(reutilizacao.IsFailure, Is.True);
        Assert.That(reutilizacao.Error.Type, Is.EqualTo(ErrorType.Conflict));
    }

    /// <summary>
    /// Garante rejeição de convite expirado após 24 horas.
    /// </summary>
    [Test]
    public async Task ResgatarConviteAsync_QuandoExpirado_DeveRetornarValidation()
    {
        var convite = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        _timeProvider.Advance(TimeSpan.FromHours(24).Add(TimeSpan.FromSeconds(1)));

        var resgate = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite.Value.CodigoAcesso));

        Assert.That(resgate.IsFailure, Is.True);
        Assert.That(resgate.Error.Type, Is.EqualTo(ErrorType.Validation));
    }

    /// <summary>
    /// Garante 409 Conflict quando veterinário já possui acesso ativo, preservando o convite como não utilizado.
    /// </summary>
    [Test]
    public async Task ResgatarConviteAsync_QuandoVeterinarioJaPossuiAcessoAtivo_DeveRetornarConflictSemConsumirConvite()
    {
        var convite1 = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        var convite2 = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));

        var primeiroResgate = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite1.Value.CodigoAcesso));
        Assert.That(primeiroResgate.IsSuccess, Is.True);

        var segundoResgate = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite2.Value.CodigoAcesso));

        Assert.That(segundoResgate.IsFailure, Is.True);
        Assert.That(segundoResgate.Error.Type, Is.EqualTo(ErrorType.Conflict));

        // O segundo convite permanece intacto e pode ser resgatado por outro veterinário.
        var outroVetId = Guid.NewGuid();
        _identidadeStub.Usuarios[outroVetId] = new UsuarioResumoDto(
            outroVetId, "Dr. Carlos", "carlos@vet.com", TipoPerfilUsuario.Veterinario, VetAppRoles.Veterinario, "99999", "SP");

        var resgateOutroVet = await _service.ResgatarConviteAsync(
            outroVetId,
            new ResgatarConviteAcessoRequest(convite2.Value.CodigoAcesso));

        Assert.That(resgateOutroVet.IsSuccess, Is.True);
    }

    /// <summary>
    /// Garante revogação imediata pelo proprietário e preservação do histórico quando o veterinário recebe novo convite.
    /// </summary>
    [Test]
    public async Task RevogarAcessoAsync_DeveBloquearImediatamenteEPreservarHistoricoEmNovaConcessao()
    {
        var convite1 = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        var acesso1 = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite1.Value.CodigoAcesso));

        _timeProvider.Advance(TimeSpan.FromHours(1));

        var revogacao = await _service.RevogarAcessoAsync(acesso1.Value.Id, _proprietarioId);
        Assert.That(revogacao.IsSuccess, Is.True);

        var possuiAcessoAposRevogacao = await _moduleApi.VeterinarioPossuiAcessoAsync(_veterinarioId, _animalId);
        Assert.That(possuiAcessoAposRevogacao.Value, Is.False);

        var pacientesAposRevogacao = await _service.ListarMeusPacientesAsync(_veterinarioId);
        Assert.That(pacientesAposRevogacao.IsSuccess, Is.True);
        Assert.That(pacientesAposRevogacao.Value, Is.Empty);

        // Nova concessão após revogação deve criar um novo registro preservando o histórico anterior.
        _timeProvider.Advance(TimeSpan.FromHours(1));
        var convite2 = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        var acesso2 = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite2.Value.CodigoAcesso));

        Assert.That(acesso2.IsSuccess, Is.True);
        Assert.That(acesso2.Value.Id, Is.Not.EqualTo(acesso1.Value.Id));

        var historico = await _service.ListarAcessosPorAnimalAsync(_animalId, _proprietarioId);
        Assert.That(historico.IsSuccess, Is.True);
        Assert.That(historico.Value, Has.Count.EqualTo(2));
        Assert.That(historico.Value.Count(a => a.Ativo), Is.EqualTo(1));
        Assert.That(historico.Value.Count(a => !a.Ativo && a.DataRevogacaoUtc.HasValue), Is.EqualTo(1));
    }

    /// <summary>
    /// Garante que a listagem de pacientes do veterinário retorna apenas animais autorizados e ativos.
    /// </summary>
    [Test]
    public async Task ListarMeusPacientesAsync_DeveRetornarApenasAnimaisAutorizadosEAtivos()
    {
        var convite = await _service.GerarConviteAsync(_proprietarioId, new GerarConviteAcessoRequest(_animalId));
        await _service.ResgatarConviteAsync(_veterinarioId, new ResgatarConviteAcessoRequest(convite.Value.CodigoAcesso));

        var pacientes = await _service.ListarMeusPacientesAsync(_veterinarioId);

        Assert.That(pacientes.IsSuccess, Is.True);
        Assert.That(pacientes.Value, Has.Count.EqualTo(1));
        Assert.That(pacientes.Value[0].NomeAnimal, Is.EqualTo("Relâmpago"));
        Assert.That(pacientes.Value[0].NomeProprietario, Is.EqualTo("João da Fazenda"));

        var idsAutorizados = await _moduleApi.ListarAnimaisAutorizadosAsync(_veterinarioId);
        Assert.That(idsAutorizados.IsSuccess, Is.True);
        Assert.That(idsAutorizados.Value, Is.EquivalentTo(new[] { _animalId }));
    }

    /// <summary>
    /// Garante que convite SomenteLeitura propaga o nível ao resgatar, bloqueia VeterinarioPossuiPermissaoEdicaoAsync
    /// e permite promoção posterior para EdicaoTotal pelo proprietário.
    /// </summary>
    [Test]
    public async Task NivelPermissao_ConviteSomenteLeituraEAtualizacaoParaEdicaoTotal()
    {
        var convite = await _service.GerarConviteAsync(
            _proprietarioId,
            new GerarConviteAcessoRequest(_animalId, NivelPermissaoAcesso.SomenteLeitura));

        Assert.That(convite.IsSuccess, Is.True);
        Assert.That(convite.Value.NivelPermissao, Is.EqualTo(NivelPermissaoAcesso.SomenteLeitura));

        var acesso = await _service.ResgatarConviteAsync(
            _veterinarioId,
            new ResgatarConviteAcessoRequest(convite.Value.CodigoAcesso));

        Assert.That(acesso.IsSuccess, Is.True);
        Assert.That(acesso.Value.NivelPermissao, Is.EqualTo(NivelPermissaoAcesso.SomenteLeitura));

        Assert.That((await _moduleApi.VeterinarioPossuiAcessoAsync(_veterinarioId, _animalId)).Value, Is.True);
        Assert.That((await _moduleApi.VeterinarioPossuiPermissaoEdicaoAsync(_veterinarioId, _animalId)).Value, Is.False);

        var atualizado = await _service.AtualizarPermissaoAsync(
            acesso.Value.Id,
            _proprietarioId,
            new AtualizarPermissaoAcessoRequest(NivelPermissaoAcesso.EdicaoTotal));

        Assert.That(atualizado.IsSuccess, Is.True);
        Assert.That(atualizado.Value.NivelPermissao, Is.EqualTo(NivelPermissaoAcesso.EdicaoTotal));
        Assert.That((await _moduleApi.VeterinarioPossuiPermissaoEdicaoAsync(_veterinarioId, _animalId)).Value, Is.True);
    }

    /// <summary>
    /// Garante busca de veterinário por e-mail/CRMV e concessão direta de acesso com bloqueio de duplicidade.
    /// </summary>
    [Test]
    public async Task ConcederAcessoDiretoAsync_DeveConcederSemCodigoEBloquearDuplicidade()
    {
        var busca = await _service.BuscarVeterinariosAsync("12345/MG");
        Assert.That(busca.IsSuccess, Is.True);
        Assert.That(busca.Value, Has.Count.EqualTo(1));
        Assert.That(busca.Value[0].VeterinarioId, Is.EqualTo(_veterinarioId));

        var concessao = await _service.ConcederAcessoDiretoAsync(
            _proprietarioId,
            new ConcederAcessoDiretoRequest(_animalId, _veterinarioId, NivelPermissaoAcesso.SomenteLeitura));

        Assert.That(concessao.IsSuccess, Is.True);
        Assert.That(concessao.Value.NivelPermissao, Is.EqualTo(NivelPermissaoAcesso.SomenteLeitura));

        var duplicada = await _service.ConcederAcessoDiretoAsync(
            _proprietarioId,
            new ConcederAcessoDiretoRequest(_animalId, _veterinarioId, NivelPermissaoAcesso.EdicaoTotal));

        Assert.That(duplicada.IsFailure, Is.True);
        Assert.That(duplicada.Error.Type, Is.EqualTo(ErrorType.Conflict));
    }

    /// <summary>
    /// Garante fluxo completo de solicitação rápida sem AnimalId específico:
    /// veterinário solicita por e-mail, proprietário escolhe animais e ajusta o nível na aprovação.
    /// </summary>
    [Test]
    public async Task SolicitacaoAcesso_FluxoCompletoComSelecaoDeAnimaisEAjusteDeNivel()
    {
        var segundoAnimalId = Guid.NewGuid();
        _animaisStub.Animais[segundoAnimalId] = new AnimalResumoDto(
            segundoAnimalId, _proprietarioId, "Trovão", EspecieAnimal.Bovino, "Nelore", Ativo: true);

        var solicitacao = await _service.CriarSolicitacaoAsync(
            _veterinarioId,
            new CriarSolicitacaoAcessoRequest("joao@fazenda.com", AnimalId: null, NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal));

        Assert.That(solicitacao.IsSuccess, Is.True);
        Assert.That(solicitacao.Value.Status, Is.EqualTo(StatusSolicitacaoAcesso.Pendente));

        var pendentes = await _service.ListarSolicitacoesPendentesAsync(_proprietarioId);
        Assert.That(pendentes.IsSuccess, Is.True);
        Assert.That(pendentes.Value, Has.Count.EqualTo(1));

        // Proprietário aprova liberando apenas o segundo animal e reduzindo para SomenteLeitura.
        var aprovacao = await _service.AprovarSolicitacaoAsync(
            solicitacao.Value.Id,
            _proprietarioId,
            new AprovarSolicitacaoAcessoRequest(
                AnimalIds: [segundoAnimalId],
                LiberarTodosAnimais: false,
                NivelPermissaoAprovado: NivelPermissaoAcesso.SomenteLeitura));

        Assert.That(aprovacao.IsSuccess, Is.True);
        Assert.That(aprovacao.Value, Has.Count.EqualTo(1));
        Assert.That(aprovacao.Value[0].AnimalId, Is.EqualTo(segundoAnimalId));
        Assert.That(aprovacao.Value[0].NivelPermissao, Is.EqualTo(NivelPermissaoAcesso.SomenteLeitura));

        Assert.That((await _moduleApi.VeterinarioPossuiAcessoAsync(_veterinarioId, segundoAnimalId)).Value, Is.True);
        Assert.That((await _moduleApi.VeterinarioPossuiPermissaoEdicaoAsync(_veterinarioId, segundoAnimalId)).Value, Is.False);
        Assert.That((await _moduleApi.VeterinarioPossuiAcessoAsync(_veterinarioId, _animalId)).Value, Is.False);

        var pendentesApos = await _service.ListarSolicitacoesPendentesAsync(_proprietarioId);
        Assert.That(pendentesApos.Value, Is.Empty);
    }

    /// <summary>
    /// Garante que a recusa de solicitação não concede acesso ao veterinário.
    /// </summary>
    [Test]
    public async Task RecusarSolicitacaoAsync_DeveMarcarComoRecusadaSemConcederAcesso()
    {
        var solicitacao = await _service.CriarSolicitacaoAsync(
            _veterinarioId,
            new CriarSolicitacaoAcessoRequest("joao@fazenda.com", _animalId, NivelPermissaoAcesso.EdicaoTotal));

        Assert.That(solicitacao.IsSuccess, Is.True);

        var recusa = await _service.RecusarSolicitacaoAsync(solicitacao.Value.Id, _proprietarioId);
        Assert.That(recusa.IsSuccess, Is.True);

        Assert.That((await _moduleApi.VeterinarioPossuiAcessoAsync(_veterinarioId, _animalId)).Value, Is.False);
        Assert.That((await _service.ListarSolicitacoesPendentesAsync(_proprietarioId)).Value, Is.Empty);
    }

    private sealed class StubAnimaisModuleApi : IAnimaisModuleApi
    {
        public Dictionary<Guid, AnimalResumoDto> Animais { get; } = [];

        public Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(
            Guid animalId,
            CancellationToken cancellationToken = default)
        {
            if (Animais.TryGetValue(animalId, out var animal) && animal.Ativo)
            {
                return Task.FromResult(Result.Success(animal));
            }

            return Task.FromResult(Result.Failure<AnimalResumoDto>(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado.")));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = Animais.Values
                .Where(a => a.Ativo && animalIds.Contains(a.Id))
                .OrderBy(a => a.Nome)
                .ToList();

            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AnimalResumoDto> lista = Animais.Values
                .Where(a => a.Ativo && a.ProprietarioId == proprietarioId)
                .OrderBy(a => a.Nome)
                .ToList();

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
        public Dictionary<Guid, UsuarioResumoDto> Usuarios { get; } = [];

        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            if (Usuarios.TryGetValue(userId, out var usuario))
            {
                return Task.FromResult(Result.Success(usuario));
            }

            return Task.FromResult(Result.Failure<UsuarioResumoDto>(
                Error.NotFound("Identidade.UsuarioNaoEncontrado", "Usuário não encontrado.")));
        }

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
            Task.FromResult(Result.Failure<ProprietarioPendenteDto>(Error.Failure("Stub", "Não configurado.")));

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(
            Guid proprietarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<ProprietarioPendenteDto>(Error.Failure("Stub", "Não configurado.")));

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(
            Guid veterinarioId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<ProprietarioPendenteDto>>([]));

        public Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
            string termo,
            int limite = 10,
            CancellationToken cancellationToken = default)
        {
            var upper = termo.Trim().ToUpperInvariant();
            IReadOnlyList<VeterinarioBuscaDto> lista = Usuarios.Values
                .Where(u => u.TipoPerfil == TipoPerfilUsuario.Veterinario
                            && (u.Email.ToUpperInvariant().Contains(upper)
                                || $"{u.Crmv}/{u.UfCrmv}".ToUpperInvariant().Contains(upper)))
                .Select(u => new VeterinarioBuscaDto(u.Id, u.NomeCompleto, u.Email, u.Crmv, u.UfCrmv))
                .Take(limite)
                .ToList();
            return Task.FromResult(Result.Success(lista));
        }

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(
            string identificador,
            CancellationToken cancellationToken = default)
        {
            var prop = Usuarios.Values.FirstOrDefault(u =>
                u.TipoPerfil == TipoPerfilUsuario.Proprietario
                && string.Equals(u.Email, identificador.Trim(), StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(prop is not null
                ? Result.Success(prop)
                : Result.Failure<UsuarioResumoDto>(Error.NotFound("Identidade.ProprietarioNaoEncontrado", "Não encontrado.")));
        }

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

    /// <summary>
    /// Garante que o painel multi-propriedades agrupa corretamente animais por proprietário,
    /// soma pendências sanitárias, identifica o último atendimento mais recente e ignora acessos revogados.
    /// </summary>
    [Test]
    public async Task ListarMeusPacientesPorPropriedadeAsync_DeveAgruparPorPropriedadeComContadoresEUltimoAtendimento()
    {
        var animal2Id = Guid.NewGuid();
        var animalProp2Id = Guid.NewGuid();
        var animalRevogadoId = Guid.NewGuid();

        _animaisStub.Animais[animal2Id] = new AnimalResumoDto(
            animal2Id, _proprietarioId, "Estrela", EspecieAnimal.Bovino, "Nelore", Ativo: true);
        _animaisStub.Animais[animalProp2Id] = new AnimalResumoDto(
            animalProp2Id, _outroProprietarioId, "Alazão", EspecieAnimal.Equino, "Mangalarga", Ativo: true);
        _animaisStub.Animais[animalRevogadoId] = new AnimalResumoDto(
            animalRevogadoId, _outroProprietarioId, "Revogado", EspecieAnimal.Caprino, null, Ativo: true);

        _identidadeStub.Usuarios[_outroProprietarioId] = new UsuarioResumoDto(
            _outroProprietarioId,
            "Maria Criadora",
            "maria@sitio.com",
            TipoPerfilUsuario.Proprietario,
            VetAppRoles.Proprietario,
            NomePropriedade: "Haras Alvorada",
            Cidade: "Campinas",
            Estado: "SP");

        await _service.ConcederAcessoDiretoAsync(
            _proprietarioId,
            new ConcederAcessoDiretoRequest(_animalId, _veterinarioId, NivelPermissaoAcesso.EdicaoTotal));
        await _service.ConcederAcessoDiretoAsync(
            _proprietarioId,
            new ConcederAcessoDiretoRequest(animal2Id, _veterinarioId, NivelPermissaoAcesso.SomenteLeitura));
        await _service.ConcederAcessoDiretoAsync(
            _outroProprietarioId,
            new ConcederAcessoDiretoRequest(animalProp2Id, _veterinarioId, NivelPermissaoAcesso.EdicaoTotal));
        var acessoRevogado = await _service.ConcederAcessoDiretoAsync(
            _outroProprietarioId,
            new ConcederAcessoDiretoRequest(animalRevogadoId, _veterinarioId, NivelPermissaoAcesso.EdicaoTotal));
        await _service.RevogarAcessoAsync(acessoRevogado.Value.Id, _outroProprietarioId);

        _vacinacaoStub.Resumos[_animalId] = new ResumoSanitarioAnimalDto(_animalId, TotalVencidas: 2, TotalProximasDoVencimento: 1);
        _vacinacaoStub.Resumos[animal2Id] = new ResumoSanitarioAnimalDto(animal2Id, TotalVencidas: 0, TotalProximasDoVencimento: 1);

        var dataAntiga = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
        var dataRecente = new DateTime(2026, 12, 19, 15, 30, 0, DateTimeKind.Utc);
        _atendimentoStub.UltimosAtendimentos[_animalId] = dataAntiga;
        _atendimentoStub.UltimosAtendimentos[animal2Id] = dataRecente;

        var resultado = await _service.ListarMeusPacientesPorPropriedadeAsync(_veterinarioId);

        Assert.That(resultado.IsSuccess, Is.True);
        Assert.That(resultado.Value.Count, Is.EqualTo(2));

        // Ordenação alfabética por nome de exibição da propriedade: "Fazenda Boa Vista" antes de "Haras Alvorada".
        var fazenda = resultado.Value[0];
        Assert.That(fazenda.ProprietarioId, Is.EqualTo(_proprietarioId));
        Assert.That(fazenda.NomePropriedade, Is.EqualTo("Fazenda Boa Vista"));
        Assert.That(fazenda.Cidade, Is.EqualTo("Uberaba"));
        Assert.That(fazenda.Estado, Is.EqualTo("MG"));
        Assert.That(fazenda.TotalAnimais, Is.EqualTo(2));
        Assert.That(fazenda.TotalVacinasVencidas, Is.EqualTo(2));
        Assert.That(fazenda.TotalVacinasProximas, Is.EqualTo(2));
        Assert.That(fazenda.TotalPendenciasSanitarias, Is.EqualTo(4));
        Assert.That(fazenda.UltimoAtendimentoUtc, Is.EqualTo(dataRecente));
        Assert.That(fazenda.Animais.Select(a => a.NomeAnimal), Is.EqualTo(new[] { "Estrela", "Relâmpago" }));

        var haras = resultado.Value[1];
        Assert.That(haras.ProprietarioId, Is.EqualTo(_outroProprietarioId));
        Assert.That(haras.NomePropriedade, Is.EqualTo("Haras Alvorada"));
        Assert.That(haras.TotalAnimais, Is.EqualTo(1));
        Assert.That(haras.TotalPendenciasSanitarias, Is.EqualTo(0));
        Assert.That(haras.UltimoAtendimentoUtc, Is.Null);
    }

    /// <summary>
    /// Garante retorno de lista vazia quando o veterinário não possui acessos ativos.
    /// </summary>
    [Test]
    public async Task ListarMeusPacientesPorPropriedadeAsync_SemAcessosAtivos_DeveRetornarListaVazia()
    {
        var resultado = await _service.ListarMeusPacientesPorPropriedadeAsync(_veterinarioId);

        Assert.That(resultado.IsSuccess, Is.True);
        Assert.That(resultado.Value, Is.Empty);
    }

    private sealed class StubVacinacaoModuleApi : IVacinacaoModuleApi
    {
        public Dictionary<Guid, ResumoSanitarioAnimalDto> Resumos { get; } = [];

        public Task<Result<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>> ObterResumosSanitariosAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto> dict = Resumos
                .Where(kv => animalIds.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value);
            return Task.FromResult(Result.Success(dict));
        }

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Vacinacao.CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Vacinacao.CarenciaAtivaDto>>([]));

        public Task<Result<IReadOnlyDictionary<Guid, VetApp.Shared.Contracts.Vacinacao.ResumoCarenciasAnimalDto>>> ObterResumosCarenciasAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, VetApp.Shared.Contracts.Vacinacao.ResumoCarenciasAnimalDto>>(
                new Dictionary<Guid, VetApp.Shared.Contracts.Vacinacao.ResumoCarenciasAnimalDto>()));

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Vacinacao.RegistroVacinaDto>>> RegistrarEmLoteAsync(
            IReadOnlyCollection<Guid> animalIds,
            Guid registradoPorUserId,
            VetApp.Shared.Contracts.Vacinacao.CriarRegistroVacinaRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Vacinacao.RegistroVacinaDto>>([]));

        public Task<Result<IReadOnlyList<VetApp.Shared.Contracts.Vacinacao.RegistroVacinaDto>>> ListarVacinasVigentesAsync(
            Guid animalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<VetApp.Shared.Contracts.Vacinacao.RegistroVacinaDto>>([]));
    }

    private sealed class StubAtendimentoClinicoModuleApi : IAtendimentoClinicoModuleApi
    {
        public Dictionary<Guid, DateTime> UltimosAtendimentos { get; } = [];

        public Task<Result<IReadOnlyDictionary<Guid, DateTime>>> ObterUltimosAtendimentosPorAnimaisAsync(
            IReadOnlyCollection<Guid> animalIds,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyDictionary<Guid, DateTime> dict = UltimosAtendimentos
                .Where(kv => animalIds.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value);
            return Task.FromResult(Result.Success(dict));
        }

        public Task<Result<AtendimentoResumoModuloDto>> ObterResumoAtendimentoAsync(
            Guid atendimentoId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<AtendimentoResumoModuloDto>(Error.NotFound("AtendimentoClinico.NaoEncontrado", "Não encontrado.")));
    }

    private sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
