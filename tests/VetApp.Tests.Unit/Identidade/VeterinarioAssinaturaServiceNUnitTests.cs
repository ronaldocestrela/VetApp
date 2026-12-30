using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Modules.Identidade.Services;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários em NUnit para <see cref="VeterinarioAssinaturaService"/> validando regras de upload,
/// verificação de magic bytes PNG, limite de tamanho, substituição e remoção da rubrica.
/// </summary>
[TestFixture]
public sealed class VeterinarioAssinaturaServiceNUnitTests
{
    private static readonly byte[] PngValido =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private SqliteConnection _connection = null!;
    private VetAppIdentityDbContext _dbContext = null!;
    private FakeFileStorageService _storage = null!;
    private VeterinarioAssinaturaService _service = null!;
    private Guid _vetId;

    /// <summary>
    /// Inicializa um banco SQLite em memória isolado com um perfil veterinário para cada teste.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<VetAppIdentityDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new VetAppIdentityDbContext(options);
        _dbContext.Database.EnsureCreated();

        _vetId = Guid.NewGuid();
        var user = new ApplicationUser
        {
            Id = _vetId,
            UserName = "dra.rubrica@vetapp.test",
            Email = "dra.rubrica@vetapp.test",
            NomeCompleto = "Dra. Helena Silva",
            Telefone = "11999998888",
            TelefoneNormalizado = "11999998888",
            TipoPerfil = TipoPerfilUsuario.Veterinario,
            DataCriacaoUtc = DateTimeOffset.UtcNow,
            Ativo = true
        };

        _dbContext.Users.Add(user);
        _dbContext.VeterinariosPerfis.Add(new VeterinarioPerfil
        {
            UserId = _vetId,
            Crmv = "54321",
            UfCrmv = "SP"
        });
        _dbContext.SaveChanges();

        _storage = new FakeFileStorageService();
        _service = new VeterinarioAssinaturaService(_dbContext, _storage);
    }

    /// <summary>
    /// Libera os recursos do banco em memória ao término de cada teste.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// Garante que um arquivo PNG válido é salvo no storage e persistido em <see cref="VeterinarioPerfil.AssinaturaStorageKey"/>.
    /// </summary>
    [Test]
    public async Task SalvarAssinaturaAsync_PngValido_DevePersistirNoStorageENoPerfil()
    {
        var result = await _service.SalvarAssinaturaAsync(_vetId, PngValido, "image/png");

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.PossuiAssinaturaVisual, Is.True);
        Assert.That(result.Value.TamanhoBytes, Is.EqualTo(PngValido.Length));

        var perfil = await _dbContext.VeterinariosPerfis.AsNoTracking().SingleAsync(v => v.UserId == _vetId);
        Assert.That(perfil.AssinaturaStorageKey, Does.StartWith($"assinaturas/veterinarios/{_vetId:D}/"));
        Assert.That(_storage.Arquivos.ContainsKey(perfil.AssinaturaStorageKey!), Is.True);
    }

    /// <summary>
    /// Garante que arquivos que não são PNG ou possuem magic bytes corrompidos são rejeitados.
    /// </summary>
    [Test]
    public async Task SalvarAssinaturaAsync_TipoOuMagicBytesInvalidos_DeveRetornarErroValidation()
    {
        var tipoInvalido = await _service.SalvarAssinaturaAsync(_vetId, PngValido, "image/jpeg");
        Assert.That(tipoInvalido.IsFailure, Is.True);
        Assert.That(tipoInvalido.Error.Code, Is.EqualTo("Identidade.AssinaturaTipoInvalido"));

        var bytesInvalidos = await _service.SalvarAssinaturaAsync(_vetId, [0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08], "image/png");
        Assert.That(bytesInvalidos.IsFailure, Is.True);
        Assert.That(bytesInvalidos.Error.Code, Is.EqualTo("Identidade.AssinaturaPngCorrompido"));
    }

    /// <summary>
    /// Garante que arquivos acima de 2 MB são rejeitados antes de chamar o storage.
    /// </summary>
    [Test]
    public async Task SalvarAssinaturaAsync_ArquivoMaiorQue2Mb_DeveRetornarErroValidation()
    {
        var grande = new byte[FileStorageValidation.MaxAssinaturaVisualBytes + 1];
        Array.Copy(PngValido, grande, 8);

        var result = await _service.SalvarAssinaturaAsync(_vetId, grande, "image/png");

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Code, Is.EqualTo("Identidade.AssinaturaMuitoGrande"));
        Assert.That(_storage.Arquivos, Is.Empty);
    }

    /// <summary>
    /// Garante que substituir e remover a assinatura limpa os objetos antigos do storage.
    /// </summary>
    [Test]
    public async Task SubstituirERemoverAssinatura_DeveRemoverChaveAnteriorELimparPerfil()
    {
        var primeiro = await _service.SalvarAssinaturaAsync(_vetId, PngValido, "image/png");
        Assert.That(primeiro.IsSuccess, Is.True);
        var chaveAntiga = (await _dbContext.VeterinariosPerfis.AsNoTracking().SingleAsync(v => v.UserId == _vetId)).AssinaturaStorageKey!;

        var segundo = await _service.SalvarAssinaturaAsync(_vetId, PngValido, "image/png");
        Assert.That(segundo.IsSuccess, Is.True);
        Assert.That(_storage.Arquivos.ContainsKey(chaveAntiga), Is.False);
        Assert.That(_storage.Arquivos.Count, Is.EqualTo(1));

        var remocao = await _service.RemoverAssinaturaAsync(_vetId);
        Assert.That(remocao.IsSuccess, Is.True);
        Assert.That(_storage.Arquivos, Is.Empty);

        var perfil = await _dbContext.VeterinariosPerfis.AsNoTracking().SingleAsync(v => v.UserId == _vetId);
        Assert.That(perfil.AssinaturaStorageKey, Is.Null);
    }

    private sealed class FakeFileStorageService : IFileStorageService
    {
        public Dictionary<string, byte[]> Arquivos { get; } = new(StringComparer.Ordinal);

        public Task<Result<StoredFileResult>> UploadAsync(FileUploadRequest request, CancellationToken cancellationToken = default)
        {
            Arquivos[request.StorageKey] = request.Conteudo.ToArray();
            return Task.FromResult(Result.Success(new StoredFileResult(request.StorageKey, request.ContentType, request.Conteudo.LongLength)));
        }

        public Task<Result<DownloadedFileResult>> DownloadAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            return Arquivos.TryGetValue(storageKey, out var bytes)
                ? Task.FromResult(Result.Success(new DownloadedFileResult(storageKey, bytes, "image/png")))
                : Task.FromResult(Result.Failure<DownloadedFileResult>(Error.NotFound("Storage.NaoEncontrado", "Não encontrado.")));
        }

        public Task<Result> DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            Arquivos.Remove(storageKey);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<string>> GetPresignedUrlAsync(string storageKey, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success($"https://fake.local/{storageKey}"));
    }
}
