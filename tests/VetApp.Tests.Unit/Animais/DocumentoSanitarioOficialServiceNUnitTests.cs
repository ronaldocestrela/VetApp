using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários NUnit (TDD) para <see cref="DocumentoSanitarioOficialService"/> cobrindo upload/download/exclusão via
/// <see cref="IFileStorageService"/>, cálculo de validade e checklist consolidado para GTA (exames de AIE e Mormo em equinos).
/// </summary>
[TestFixture]
public sealed class DocumentoSanitarioOficialServiceNUnitTests
{
    private SqliteConnection _connection = null!;
    private AnimaisDbContext _dbContext = null!;
    private FakeFileStorageService _storage = null!;
    private FakeAcessoModuleApi _acessoApi = null!;
    private FakeIdentidadeModuleApi _identidadeApi = null!;
    private FakeVacinacaoModuleApi _vacinacaoApi = null!;
    private DocumentoSanitarioOficialService _service = null!;
    private Guid _proprietarioId;
    private Guid _vetEdicaoId;
    private Guid _vetLeituraId;
    private Guid _equinoId;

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
        _vetEdicaoId = Guid.NewGuid();
        _vetLeituraId = Guid.NewGuid();
        _equinoId = Guid.NewGuid();

        _dbContext.Animais.Add(new Animal
        {
            Id = _equinoId,
            ProprietarioId = _proprietarioId,
            Nome = "Trovão",
            Especie = EspecieAnimal.Equino,
            Raca = "Quarto de Milha",
            Ativo = true,
            DataCadastroUtc = DateTime.UtcNow,
            DataAtualizacaoUtc = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync();

        _storage = new FakeFileStorageService();
        _acessoApi = new FakeAcessoModuleApi();
        _acessoApi.Conceder(_vetEdicaoId, _equinoId, edicao: true);
        _acessoApi.Conceder(_vetLeituraId, _equinoId, edicao: false);
        _identidadeApi = new FakeIdentidadeModuleApi(_proprietarioId);
        _vacinacaoApi = new FakeVacinacaoModuleApi();

        var rastreabilidade = new RastreabilidadeService(_dbContext, _acessoApi, TimeProvider.System);
        _service = new DocumentoSanitarioOficialService(
            _dbContext,
            rastreabilidade,
            _storage,
            _identidadeApi,
            _vacinacaoApi,
            TimeProvider.System);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task AnexarBaixarEExcluirDocumentoAsync_DeveIntegrarComFileStorageService()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var bytesPdf = "%PDF-1.4 mock"u8.ToArray();

        var uploadResult = await _service.AnexarDocumentoAsync(
            _equinoId,
            _vetEdicaoId,
            VetAppRoles.Veterinario,
            new CriarDocumentoSanitarioOficialRequest(
                TipoDocumentoSanitarioOficial.ExameAie,
                "AIE-2026-001",
                "LabEqui Oficial",
                hoje.AddDays(-5),
                hoje.AddDays(55),
                ResultadoExameOficial.Negativo),
            bytesPdf,
            "exame-aie.pdf",
            "application/pdf");

        Assert.That(uploadResult.IsSuccess, Is.True);
        Assert.That(uploadResult.Value.StatusValidade, Is.EqualTo(StatusValidadeDocumentoOficial.Valido));
        Assert.That(_storage.Arquivos.Count, Is.EqualTo(1));

        var downloadResult = await _service.BaixarDocumentoAsync(
            _equinoId,
            uploadResult.Value.Id,
            _proprietarioId,
            VetAppRoles.Proprietario);

        Assert.That(downloadResult.IsSuccess, Is.True);
        Assert.That(downloadResult.Value.Arquivo.Conteudo, Is.EqualTo(bytesPdf));

        var deleteResult = await _service.ExcluirDocumentoAsync(
            _equinoId,
            uploadResult.Value.Id,
            _proprietarioId,
            VetAppRoles.Proprietario);

        Assert.That(deleteResult.IsSuccess, Is.True);
        Assert.That(_storage.Arquivos.Count, Is.EqualTo(0));
    }

    [Test]
    public async Task AnexarDocumentoAsync_QuandoVeterinarioSomenteLeitura_DeveRetornarForbidden()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await _service.AnexarDocumentoAsync(
            _equinoId,
            _vetLeituraId,
            VetAppRoles.Veterinario,
            new CriarDocumentoSanitarioOficialRequest(
                TipoDocumentoSanitarioOficial.ExameMormo,
                "MORMO-1",
                "Lab",
                hoje,
                hoje.AddDays(60),
                ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(),
            "mormo.pdf",
            "application/pdf");

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    [Test]
    public async Task ObterResumoGtaAsync_ParaEquinoComAieVencidoESemMormo_DeveSinalizarPendenciasImpeditivas()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        // AIE vencido há 2 dias
        await _service.AnexarDocumentoAsync(
            _equinoId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(
                TipoDocumentoSanitarioOficial.ExameAie,
                "AIE-OLD",
                "Lab",
                hoje.AddDays(-62),
                hoje.AddDays(-2),
                ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(),
            "aie-old.pdf",
            "application/pdf");

        var resumoPendente = await _service.ObterResumoGtaAsync(_equinoId, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(resumoPendente.IsSuccess, Is.True);
        Assert.That(resumoPendente.Value.AptoParaTransito, Is.False);
        Assert.That(resumoPendente.Value.Pendencias.Any(p => p.Codigo == "GTA.AieAusenteOuVencido" && p.Impeditiva), Is.True);
        Assert.That(resumoPendente.Value.Pendencias.Any(p => p.Codigo == "GTA.MormoAusenteOuVencido" && p.Impeditiva), Is.True);

        // Agora anexa AIE e Mormo negativos e válidos
        await _service.AnexarDocumentoAsync(
            _equinoId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(
                TipoDocumentoSanitarioOficial.ExameAie,
                "AIE-VALIDO",
                "Lab",
                hoje,
                hoje.AddDays(60),
                ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(),
            "aie-ok.pdf",
            "application/pdf");

        await _service.AnexarDocumentoAsync(
            _equinoId,
            _proprietarioId,
            VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(
                TipoDocumentoSanitarioOficial.ExameMormo,
                "MORMO-VALIDO",
                "Lab",
                hoje,
                hoje.AddDays(60),
                ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(),
            "mormo-ok.pdf",
            "application/pdf");

        var resumoApto = await _service.ObterResumoGtaAsync(_equinoId, _proprietarioId, VetAppRoles.Proprietario);
        Assert.That(resumoApto.IsSuccess, Is.True);
        Assert.That(resumoApto.Value.AptoParaTransito, Is.True);
        Assert.That(resumoApto.Value.Pendencias.Any(p => p.Impeditiva), Is.False);
    }

    [Test]
    public async Task ObterResumoGtaAsync_ComExamePositivo_DeveSinalizarPendenciaImpeditiva()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        await _service.AnexarDocumentoAsync(
            _equinoId, _proprietarioId, VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(TipoDocumentoSanitarioOficial.ExameAie, "AIE-POS", "Lab", hoje, hoje.AddDays(60), ResultadoExameOficial.Positivo),
            "%PDF-1.4"u8.ToArray(), "aie-pos.pdf", "application/pdf");
        await _service.AnexarDocumentoAsync(
            _equinoId, _proprietarioId, VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(TipoDocumentoSanitarioOficial.ExameMormo, "MORMO-OK", "Lab", hoje, hoje.AddDays(60), ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(), "mormo-ok.pdf", "application/pdf");

        var resumo = await _service.ObterResumoGtaAsync(_equinoId, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(resumo.IsSuccess, Is.True);
        Assert.That(resumo.Value.AptoParaTransito, Is.False);
        Assert.That(resumo.Value.Pendencias.Any(p => p.Codigo == "GTA.ExamePositivoRegistrado" && p.Impeditiva), Is.True);
    }

    [Test]
    public async Task ObterResumoGtaAsync_ComCarenciaMedicamentosaAtiva_DeveSinalizarAvisoNaoImpeditivo()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        _vacinacaoApi.AdicionarCarencia(new CarenciaAtivaDto(
            Origem: "Medicamento",
            RegistroId: Guid.NewGuid(),
            AnimalId: _equinoId,
            NomeProduto: "Oxitetraciclina LA",
            PrincipioAtivo: "Oxitetraciclina",
            DataAplicacao: hoje.AddDays(-2),
            CarenciaCarneDias: 14,
            DataLiberacaoCarne: hoje.AddDays(12),
            DiasRestantesCarne: 12,
            CarenciaLeiteDias: 7,
            DataLiberacaoLeite: hoje.AddDays(5),
            DiasRestantesLeite: 5));

        await _service.AnexarDocumentoAsync(
            _equinoId, _proprietarioId, VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(TipoDocumentoSanitarioOficial.ExameAie, "AIE-OK", "Lab", hoje, hoje.AddDays(60), ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(), "aie.pdf", "application/pdf");
        await _service.AnexarDocumentoAsync(
            _equinoId, _proprietarioId, VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(TipoDocumentoSanitarioOficial.ExameMormo, "MORMO-OK", "Lab", hoje, hoje.AddDays(60), ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(), "mormo.pdf", "application/pdf");

        var resumo = await _service.ObterResumoGtaAsync(_equinoId, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(resumo.IsSuccess, Is.True);
        Assert.That(resumo.Value.AptoParaTransito, Is.True);
        Assert.That(resumo.Value.Pendencias.Any(p => p.Codigo == "GTA.CarenciaMedicamentosaAtiva" && !p.Impeditiva), Is.True);
    }

    [Test]
    public async Task VeterinarioSomenteLeitura_DevePoderListarBaixarEConsultarGta_MasNaoExcluir()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var upload = await _service.AnexarDocumentoAsync(
            _equinoId, _proprietarioId, VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(TipoDocumentoSanitarioOficial.ExameAie, "AIE-RO", "Lab", hoje, hoje.AddDays(60), ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(), "aie-ro.pdf", "application/pdf");
        Assert.That(upload.IsSuccess, Is.True);

        var listar = await _service.ListarDocumentosAsync(_equinoId, _vetLeituraId, VetAppRoles.Veterinario);
        var baixar = await _service.BaixarDocumentoAsync(_equinoId, upload.Value.Id, _vetLeituraId, VetAppRoles.Veterinario);
        var gta = await _service.ObterResumoGtaAsync(_equinoId, _vetLeituraId, VetAppRoles.Veterinario);
        var excluir = await _service.ExcluirDocumentoAsync(_equinoId, upload.Value.Id, _vetLeituraId, VetAppRoles.Veterinario);

        Assert.That(listar.IsSuccess, Is.True);
        Assert.That(baixar.IsSuccess, Is.True);
        Assert.That(gta.IsSuccess, Is.True);
        Assert.That(excluir.IsFailure, Is.True);
        Assert.That(excluir.Error.Type, Is.EqualTo(ErrorType.Forbidden));
    }

    [Test]
    public async Task GerarResumoGtaPdfAsync_DeveGerarArquivoPdfValido()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        await _service.AnexarDocumentoAsync(
            _equinoId, _proprietarioId, VetAppRoles.Proprietario,
            new CriarDocumentoSanitarioOficialRequest(TipoDocumentoSanitarioOficial.ExameAie, "AIE-PDF", "Lab", hoje, hoje.AddDays(60), ResultadoExameOficial.Negativo),
            "%PDF-1.4"u8.ToArray(), "aie.pdf", "application/pdf");

        var pdfResult = await _service.GerarResumoGtaPdfAsync(_equinoId, _proprietarioId, VetAppRoles.Proprietario);

        Assert.That(pdfResult.IsSuccess, Is.True);
        Assert.That(pdfResult.Value.ContentType, Is.EqualTo("application/pdf"));
        Assert.That(pdfResult.Value.NomeArquivo, Does.EndWith(".pdf"));
        Assert.That(pdfResult.Value.Conteudo.Length, Is.GreaterThan(100));
        Assert.That(System.Text.Encoding.ASCII.GetString(pdfResult.Value.Conteudo, 0, 5), Is.EqualTo("%PDF-"));
    }

    private sealed class FakeFileStorageService : IFileStorageService
    {
        public Dictionary<string, (byte[] Bytes, string ContentType)> Arquivos { get; } = [];

        public Task<Result<StoredFileResult>> UploadAsync(FileUploadRequest request, CancellationToken cancellationToken = default)
        {
            var validacao = FileStorageValidation.ValidarUpload(request);
            if (validacao.IsFailure)
            {
                return Task.FromResult(Result.Failure<StoredFileResult>(validacao.Error));
            }

            Arquivos[request.StorageKey] = (request.Conteudo, request.ContentType);
            return Task.FromResult(Result.Success(new StoredFileResult(request.StorageKey, request.ContentType, request.Conteudo.Length)));
        }

        public Task<Result<DownloadedFileResult>> DownloadAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            if (!Arquivos.TryGetValue(storageKey, out var item))
            {
                return Task.FromResult(Result.Failure<DownloadedFileResult>(Error.NotFound("Storage.NaoEncontrado", "Arquivo não encontrado.")));
            }

            return Task.FromResult(Result.Success(new DownloadedFileResult(storageKey, item.Bytes, item.ContentType)));
        }

        public Task<Result> DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            Arquivos.Remove(storageKey);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<string>> GetPresignedUrlAsync(string storageKey, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success($"https://minio.local/{storageKey}"));
    }

    private sealed class FakeAcessoModuleApi : IAcessoModuleApi
    {
        private readonly Dictionary<(Guid VetId, Guid AnimalId), bool> _permissoes = [];

        public void Conceder(Guid vetId, Guid animalId, bool edicao) => _permissoes[(vetId, animalId)] = edicao;

        public Task<Result<bool>> VeterinarioPossuiAcessoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_permissoes.ContainsKey((veterinarioId, animalId))));

        public Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(_permissoes.TryGetValue((veterinarioId, animalId), out var ed) && ed));

        public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result> ConcederAcessoAutomaticoAsync(Guid animalId, Guid proprietarioId, Guid veterinarioId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class FakeIdentidadeModuleApi(Guid proprietarioId) : IIdentidadeModuleApi
    {
        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new UsuarioResumoDto(
                proprietarioId,
                "Fazendeiro Teste",
                "fazendeiro@teste.com",
                TipoPerfilUsuario.Proprietario,
                VetAppRoles.Proprietario,
                NomePropriedade: "Fazenda Boa Vista",
                Cidade: "Goiânia",
                Estado: "GO")));

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(new Dictionary<Guid, UsuarioResumoDto>()));

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid veterinarioId, ProprietarioPendenteRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid proprietarioId1, CancellationToken cancellationToken = default) =>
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

    private sealed class FakeVacinacaoModuleApi : IVacinacaoModuleApi
    {
        private readonly List<CarenciaAtivaDto> _carencias = [];

        public void AdicionarCarencia(CarenciaAtivaDto carencia) => _carencias.Add(carencia);

        public Task<Result<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>> ObterResumosSanitariosAnimaisAsync(IReadOnlyCollection<Guid> animalIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>(new Dictionary<Guid, ResumoSanitarioAnimalDto>()));

        public Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CarenciaAtivaDto>>(_carencias.Where(c => c.AnimalId == animalId).ToList()));

        public Task<Result<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>> ObterResumosCarenciasAnimaisAsync(IReadOnlyCollection<Guid> animalIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>(new Dictionary<Guid, ResumoCarenciasAnimalDto>()));

        public Task<Result<IReadOnlyList<RegistroVacinaDto>>> RegistrarEmLoteAsync(IReadOnlyCollection<Guid> animalIds, Guid registradoPorUserId, CriarRegistroVacinaRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<RegistroVacinaDto>>([]));

        public Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarVacinasVigentesAsync(Guid animalId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<RegistroVacinaDto>>([]));
    }
}
