using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Identidade.Data;

namespace VetApp.Tests.Integration.Infrastructure;

/// <summary>
/// Fábrica base de testes de integração que injeta variáveis de ambiente fictícias válidas em memória
/// e configura o banco SQLite In-Memory para execução 100% determinística sem depender de Docker.
/// </summary>
public sealed class VetAppWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _sqliteConnection;

    /// <summary>
    /// Inicializa uma nova instância isolada de <see cref="VetAppWebApplicationFactory"/> com sua própria conexão SQLite em memória.
    /// </summary>
    public VetAppWebApplicationFactory()
    {
        _sqliteConnection = new SqliteConnection("DataSource=:memory:");
        _sqliteConnection.Open();
    }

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

        builder.ConfigureServices(services =>
        {
            // Substitui o DbContext SQL Server por SQLite In-Memory isolado para a instância de teste.
            services.RemoveAll<IDbContextOptionsConfiguration<VetAppIdentityDbContext>>();
            services.RemoveAll<DbContextOptions<VetAppIdentityDbContext>>();
            services.RemoveAll<VetAppIdentityDbContext>();

            services.AddDbContext<VetAppIdentityDbContext>(options =>
                options.UseSqlite(_sqliteConnection));

            using var scope = services.BuildServiceProvider().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>();
            db.Database.EnsureCreated();
        });
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _sqliteConnection.Dispose();
        }
    }
}
