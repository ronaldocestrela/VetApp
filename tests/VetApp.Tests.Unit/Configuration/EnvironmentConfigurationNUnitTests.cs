using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using VetApp.Api.Configuration;

namespace VetApp.Tests.Unit.Configuration;

/// <summary>
/// Testes unitários em NUnit para o carregamento e validação fail-fast das variáveis de ambiente da API.
/// </summary>
[TestFixture]
public sealed class EnvironmentConfigurationNUnitTests
{
    private static Dictionary<string, string?> CriarConfiguracaoValida() => new()
    {
        ["DB_CONNECTION_STRING"] = "Server=localhost,1433;Database=VetAppDb;User Id=sa;Password=Teste!2026;TrustServerCertificate=True;",
        ["JWT_SECRET_KEY"] = "chave-secreta-de-teste-com-mais-de-32-bytes-utf8",
        ["JWT_ISSUER"] = "VetApp.Api",
        ["JWT_AUDIENCE"] = "VetApp.Client",
        ["JWT_EXPIRATION_MINUTES"] = "60",
        ["CORS_ALLOWED_ORIGINS"] = "https://localhost:5001, http://localhost:5000",
        ["MINIO_ENDPOINT"] = "localhost:9000",
        ["MINIO_ACCESS_KEY"] = "vetapp-minio-admin",
        ["MINIO_SECRET_KEY"] = "TroqueEstaChaveMinio!2026",
        ["MINIO_BUCKET_NAME"] = "vetapp-arquivos",
        ["MINIO_USE_SSL"] = "false"
    };

    /// <summary>
    /// Garante que uma configuração completa e válida produz <see cref="EnvironmentSettings"/> corretamente populado.
    /// </summary>
    [Test]
    public void ValidateAndBindEnvironmentSettings_ConfiguracaoValida_DeveRetornarSettingsPreenchido()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(CriarConfiguracaoValida())
            .Build();

        var settings = configuration.ValidateAndBindEnvironmentSettings();

        Assert.That(settings.DbConnectionString, Does.Contain("Database=VetAppDb"));
        Assert.That(settings.JwtSecretKey, Is.EqualTo("chave-secreta-de-teste-com-mais-de-32-bytes-utf8"));
        Assert.That(settings.JwtIssuer, Is.EqualTo("VetApp.Api"));
        Assert.That(settings.JwtAudience, Is.EqualTo("VetApp.Client"));
        Assert.That(settings.JwtExpirationMinutes, Is.EqualTo(60));
        Assert.That(settings.CorsAllowedOrigins, Is.EquivalentTo(new[] { "https://localhost:5001", "http://localhost:5000" }));
        Assert.That(settings.MinioEndpoint, Is.EqualTo("localhost:9000"));
        Assert.That(settings.MinioAccessKey, Is.EqualTo("vetapp-minio-admin"));
        Assert.That(settings.MinioSecretKey, Is.EqualTo("TroqueEstaChaveMinio!2026"));
        Assert.That(settings.MinioBucketName, Is.EqualTo("vetapp-arquivos"));
        Assert.That(settings.MinioUseSsl, Is.False);
    }

    /// <summary>
    /// Garante falha fail-fast listando a variável obrigatória ausente.
    /// </summary>
    [TestCase("DB_CONNECTION_STRING")]
    [TestCase("JWT_SECRET_KEY")]
    [TestCase("JWT_ISSUER")]
    [TestCase("JWT_AUDIENCE")]
    [TestCase("JWT_EXPIRATION_MINUTES")]
    [TestCase("CORS_ALLOWED_ORIGINS")]
    [TestCase("MINIO_ENDPOINT")]
    [TestCase("MINIO_ACCESS_KEY")]
    [TestCase("MINIO_SECRET_KEY")]
    [TestCase("MINIO_BUCKET_NAME")]
    [TestCase("MINIO_USE_SSL")]
    public void ValidateAndBindEnvironmentSettings_VariavelObrigatoriaAusente_DeveLancarInvalidOperationException(
        string variavelAusente)
    {
        var dados = CriarConfiguracaoValida();
        dados.Remove(variavelAusente);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(dados)
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            configuration.ValidateAndBindEnvironmentSettings());

        Assert.That(ex!.Message, Does.Contain(variavelAusente));
    }

    /// <summary>
    /// Garante falha fail-fast quando <c>JWT_SECRET_KEY</c> possui menos de 32 bytes (256 bits).
    /// </summary>
    [Test]
    public void ValidateAndBindEnvironmentSettings_JwtSecretCurta_DeveLancarInvalidOperationException()
    {
        var dados = CriarConfiguracaoValida();
        dados["JWT_SECRET_KEY"] = "chave-curta-demais";

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(dados)
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            configuration.ValidateAndBindEnvironmentSettings());

        Assert.That(ex!.Message, Does.Contain("JWT_SECRET_KEY"));
    }

    /// <summary>
    /// Garante falha fail-fast quando <c>JWT_EXPIRATION_MINUTES</c> não é um inteiro positivo.
    /// </summary>
    [TestCase("0")]
    [TestCase("-15")]
    [TestCase("abc")]
    public void ValidateAndBindEnvironmentSettings_JwtExpirationInvalido_DeveLancarInvalidOperationException(
        string valorInvalido)
    {
        var dados = CriarConfiguracaoValida();
        dados["JWT_EXPIRATION_MINUTES"] = valorInvalido;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(dados)
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            configuration.ValidateAndBindEnvironmentSettings());

        Assert.That(ex!.Message, Does.Contain("JWT_EXPIRATION_MINUTES"));
    }

    /// <summary>
    /// Garante falha fail-fast quando <c>MINIO_USE_SSL</c> não é um valor booleano válido.
    /// </summary>
    [TestCase("sim")]
    [TestCase("1")]
    [TestCase("invalido")]
    public void ValidateAndBindEnvironmentSettings_MinioUseSslInvalido_DeveLancarInvalidOperationException(
        string valorInvalido)
    {
        var dados = CriarConfiguracaoValida();
        dados["MINIO_USE_SSL"] = valorInvalido;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(dados)
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            configuration.ValidateAndBindEnvironmentSettings());

        Assert.That(ex!.Message, Does.Contain("MINIO_USE_SSL"));
    }
}
