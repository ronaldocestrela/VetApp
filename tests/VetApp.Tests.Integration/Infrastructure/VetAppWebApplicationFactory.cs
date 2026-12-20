using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace VetApp.Tests.Integration.Infrastructure;

/// <summary>
/// Fábrica base de testes de integração que injeta variáveis de ambiente fictícias válidas em memória,
/// garantindo execução determinística sem depender de um arquivo <c>.env</c> local.
/// </summary>
public sealed class VetAppWebApplicationFactory : WebApplicationFactory<Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DB_CONNECTION_STRING"] = "Server=localhost,1433;Database=VetAppTestDb;User Id=sa;Password=TestPassword!2026;TrustServerCertificate=True;",
                ["JWT_SECRET_KEY"] = "chave-secreta-ficticia-para-testes-de-integracao-32bytes",
                ["JWT_ISSUER"] = "VetApp.Api.Tests",
                ["JWT_AUDIENCE"] = "VetApp.Client.Tests",
                ["JWT_EXPIRATION_MINUTES"] = "60",
                ["CORS_ALLOWED_ORIGINS"] = "https://localhost:5001,http://localhost:5000"
            });
        });
    }
}
