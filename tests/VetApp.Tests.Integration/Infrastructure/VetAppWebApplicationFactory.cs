using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Acesso.Data;
using VetApp.Modules.Agenda.Data;
using VetApp.Modules.Agenda.Services;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Modules.Financeiro.Data;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Manejo.Data;
using VetApp.Modules.Reproducao.Data;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Shared.Storage;

namespace VetApp.Tests.Integration.Infrastructure;

/// <summary>
/// Fábrica base de testes de integração que injeta variáveis de ambiente fictícias válidas em memória
/// e configura conexões SQLite In-Memory isoladas por módulo para execução 100% determinística sem depender de Docker.
/// </summary>
public sealed class VetAppWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _identityConnection;
    private readonly SqliteConnection _animaisConnection;
    private readonly SqliteConnection _vacinacaoConnection;
    private readonly SqliteConnection _acessoConnection;
    private readonly SqliteConnection _clinicoConnection;
    private readonly SqliteConnection _manejoConnection;
    private readonly SqliteConnection _reproducaoConnection;
    private readonly SqliteConnection _financeiroConnection;
    private readonly SqliteConnection _agendaConnection;

    /// <summary>
    /// Inicializa uma nova instância isolada de <see cref="VetAppWebApplicationFactory"/> com conexões SQLite em memória dedicadas por módulo.
    /// </summary>
    public VetAppWebApplicationFactory()
    {
        // Usa HTTPS diretamente no TestServer para evitar redirecionamento HTTP->HTTPS (que remove o header Authorization no HttpClient) quando .env define porta HTTPS.
        ClientOptions.BaseAddress = new Uri("https://localhost");

        _identityConnection = CriarConexaoEmMemoria();
        _animaisConnection = CriarConexaoEmMemoria();
        _vacinacaoConnection = CriarConexaoEmMemoria();
        _acessoConnection = CriarConexaoEmMemoria();
        _clinicoConnection = CriarConexaoEmMemoria();
        _manejoConnection = CriarConexaoEmMemoria();
        _reproducaoConnection = CriarConexaoEmMemoria();
        _financeiroConnection = CriarConexaoEmMemoria();
        _agendaConnection = CriarConexaoEmMemoria();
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
                ["CORS_ALLOWED_ORIGINS"] = "https://localhost:5001,http://localhost:5000",
                ["MINIO_ENDPOINT"] = "localhost:9000",
                ["MINIO_ACCESS_KEY"] = "vetapp-test-access",
                ["MINIO_SECRET_KEY"] = "vetapp-test-secret",
                ["MINIO_BUCKET_NAME"] = "vetapp-test-bucket",
                ["MINIO_USE_SSL"] = "false",
                ["GOOGLE_OAUTH_CLIENT_ID"] = "test-google-client-id",
                ["GOOGLE_OAUTH_CLIENT_SECRET"] = "test-google-client-secret",
                ["GOOGLE_OAUTH_REDIRECT_URI"] = "https://localhost/api/v1/agenda/google/callback",
                ["GOOGLE_TOKEN_ENCRYPTION_KEY"] = "chave-aes256-ficticia-para-testes-de-integracao-32bytes"
            });
        });

        builder.ConfigureServices(services =>
        {
            SubstituirDbContextPorSqlite<VetAppIdentityDbContext>(services, _identityConnection);
            SubstituirDbContextPorSqlite<AnimaisDbContext>(services, _animaisConnection);
            SubstituirDbContextPorSqlite<VacinacaoDbContext>(services, _vacinacaoConnection);
            SubstituirDbContextPorSqlite<AcessoDbContext>(services, _acessoConnection);
            SubstituirDbContextPorSqlite<AtendimentoClinicoDbContext>(services, _clinicoConnection);
            SubstituirDbContextPorSqlite<ManejoDbContext>(services, _manejoConnection);
            SubstituirDbContextPorSqlite<ReproducaoDbContext>(services, _reproducaoConnection);
            SubstituirDbContextPorSqlite<FinanceiroDbContext>(services, _financeiroConnection);
            SubstituirDbContextPorSqlite<AgendaDbContext>(services, _agendaConnection);

            // Substitui o storage S3/MinIO por implementação em memória determinística nos testes de integração.
            services.RemoveAll<IFileStorageService>();
            services.AddSingleton<IFileStorageService, InMemoryFileStorageService>();

            // Substitui o cliente Google Calendar por implementação determinística em memória nos testes de integração.
            services.RemoveAll<IGoogleCalendarClient>();
            services.AddSingleton<IGoogleCalendarClient, InMemoryGoogleCalendarClient>();

            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<AnimaisDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<VacinacaoDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<AcessoDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<AtendimentoClinicoDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<ManejoDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<ReproducaoDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<FinanceiroDbContext>().Database.EnsureCreated();
            scope.ServiceProvider.GetRequiredService<AgendaDbContext>().Database.EnsureCreated();
        });
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _identityConnection.Dispose();
            _animaisConnection.Dispose();
            _vacinacaoConnection.Dispose();
            _acessoConnection.Dispose();
            _clinicoConnection.Dispose();
            _manejoConnection.Dispose();
            _reproducaoConnection.Dispose();
            _financeiroConnection.Dispose();
            _agendaConnection.Dispose();
        }
    }

    private static SqliteConnection CriarConexaoEmMemoria()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        return connection;
    }

    private static void SubstituirDbContextPorSqlite<TDbContext>(
        IServiceCollection services,
        SqliteConnection connection)
        where TDbContext : DbContext
    {
        services.RemoveAll<IDbContextOptionsConfiguration<TDbContext>>();
        services.RemoveAll<DbContextOptions<TDbContext>>();
        services.RemoveAll<TDbContext>();

        services.AddDbContext<TDbContext>(options => options.UseSqlite(connection));
    }
}
