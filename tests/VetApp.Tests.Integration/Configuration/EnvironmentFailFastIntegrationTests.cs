using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace VetApp.Tests.Integration.Configuration;

/// <summary>
/// Testes de integração garantindo que a API aplica validação fail-fast quando variáveis obrigatórias estão ausentes.
/// </summary>
public sealed class EnvironmentFailFastIntegrationTests
{
    /// <summary>
    /// Garante que a inicialização da aplicação falha imediatamente quando variáveis críticas do <c>.env</c> estão vazias.
    /// </summary>
    [Fact]
    public void Startup_SemVariaveisObrigatorias_DeveFalharComInvalidOperationException()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    // Sobrescreve explicitamente todas as variáveis críticas com vazio para isolar do ambiente local.
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["DB_CONNECTION_STRING"] = string.Empty,
                        ["JWT_SECRET_KEY"] = string.Empty,
                        ["JWT_ISSUER"] = string.Empty,
                        ["JWT_AUDIENCE"] = string.Empty,
                        ["JWT_EXPIRATION_MINUTES"] = string.Empty,
                        ["CORS_ALLOWED_ORIGINS"] = string.Empty,
                        ["MINIO_ENDPOINT"] = string.Empty,
                        ["MINIO_ACCESS_KEY"] = string.Empty,
                        ["MINIO_SECRET_KEY"] = string.Empty,
                        ["MINIO_BUCKET_NAME"] = string.Empty,
                        ["MINIO_USE_SSL"] = string.Empty
                    });
                });
            });

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("DB_CONNECTION_STRING", exception.Message);
        Assert.Contains("JWT_SECRET_KEY", exception.Message);
        Assert.Contains("MINIO_ENDPOINT", exception.Message);
    }
}
