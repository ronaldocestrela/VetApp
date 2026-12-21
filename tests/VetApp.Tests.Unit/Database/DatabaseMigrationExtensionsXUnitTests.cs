using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Api.Configuration;
using VetApp.Modules.Acesso;
using VetApp.Modules.Acesso.Data;
using VetApp.Modules.Animais;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.AtendimentoClinico;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Modules.Identidade;
using VetApp.Modules.Identidade.Configuration;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Vacinacao;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Shared.Database;
using Xunit;

namespace VetApp.Tests.Unit.Database;

/// <summary>
/// Testes unitários em xUnit para a aplicação automática de migrations dos módulos no arranque da aplicação.
/// </summary>
public sealed class DatabaseMigrationExtensionsXUnitTests
{
    private const string DummyConnectionString =
        "Server=localhost,1433;Database=VetAppTestDb;User Id=sa;Password=TestPassword!2026;TrustServerCertificate=True;";

    /// <summary>
    /// Garante que <see cref="DatabaseMigrationExtensions.ApplyDatabaseMigrationsAsync(IServiceProvider, CancellationToken)"/>
    /// executa sequencialmente todos os migradores registrados na ordem de registro e propaga o <see cref="CancellationToken"/>.
    /// </summary>
    [Fact]
    public async Task ApplyDatabaseMigrationsAsync_DeveExecutarTodosOsMigradoresNaOrdemDeRegistro()
    {
        var ordemExecucao = new List<string>();
        using var cts = new CancellationTokenSource();
        var tokensRecebidos = new List<CancellationToken>();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IModuleDatabaseMigrator>(_ => new FakeModuleDatabaseMigrator("Identidade", ct =>
        {
            ordemExecucao.Add("Identidade");
            tokensRecebidos.Add(ct);
            return Task.CompletedTask;
        }));
        services.AddScoped<IModuleDatabaseMigrator>(_ => new FakeModuleDatabaseMigrator("Animais", ct =>
        {
            ordemExecucao.Add("Animais");
            tokensRecebidos.Add(ct);
            return Task.CompletedTask;
        }));

        await using var provider = services.BuildServiceProvider();

        await provider.ApplyDatabaseMigrationsAsync(cts.Token);

        Assert.Equal(["Identidade", "Animais"], ordemExecucao);
        Assert.All(tokensRecebidos, token => Assert.Equal(cts.Token, token));
    }

    /// <summary>
    /// Garante comportamento fail-fast: se um migrador lançar exceção, ela é propagada e os migradores seguintes não executam.
    /// </summary>
    [Fact]
    public async Task ApplyDatabaseMigrationsAsync_QuandoUmMigradorFalha_DevePropagarExcecaoEInterromperExecucao()
    {
        var segundoExecutou = false;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IModuleDatabaseMigrator>(_ => new FakeModuleDatabaseMigrator(
            "Identidade",
            _ => throw new InvalidOperationException("Falha simulada de conexão com o banco.")));
        services.AddScoped<IModuleDatabaseMigrator>(_ => new FakeModuleDatabaseMigrator(
            "Animais",
            _ =>
            {
                segundoExecutou = true;
                return Task.CompletedTask;
            }));

        await using var provider = services.BuildServiceProvider();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.ApplyDatabaseMigrationsAsync());

        Assert.Contains("Falha simulada", ex.Message);
        Assert.False(segundoExecutou);
    }

    /// <summary>
    /// Garante que o registro dos cinco módulos do Monólito Modular expõe exatamente os cinco migradores esperados via DI.
    /// </summary>
    [Fact]
    public void RegistroDosModulos_DeveRegistrarOsCincoMigradoresDeBancoDeDados()
    {
        var services = CriarServiceCollectionComTodosOsModulos();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var migradores = scope.ServiceProvider
            .GetServices<IModuleDatabaseMigrator>()
            .Select(m => m.ModuleName)
            .ToArray();

        Assert.Equal(
            ["Identidade", "Animais", "Vacinacao", "Acesso", "AtendimentoClinico"],
            migradores);
    }

    /// <summary>
    /// Garante que os migradores dos módulos ignoram migrations SQL Server quando o provedor configurado não é SQL Server
    /// (por exemplo, SQLite In-Memory utilizado na suíte de testes de integração).
    /// </summary>
    [Fact]
    public async Task ApplyDatabaseMigrationsAsync_ComProvedorSqlite_DeveIgnorarMigrationsSqlServerSemErro()
    {
        using var identityConn = CriarConexaoSqliteEmMemoria();
        using var animaisConn = CriarConexaoSqliteEmMemoria();
        using var vacinacaoConn = CriarConexaoSqliteEmMemoria();
        using var acessoConn = CriarConexaoSqliteEmMemoria();
        using var clinicoConn = CriarConexaoSqliteEmMemoria();

        var services = CriarServiceCollectionComTodosOsModulos();
        SubstituirDbContextPorSqlite<VetAppIdentityDbContext>(services, identityConn);
        SubstituirDbContextPorSqlite<AnimaisDbContext>(services, animaisConn);
        SubstituirDbContextPorSqlite<VacinacaoDbContext>(services, vacinacaoConn);
        SubstituirDbContextPorSqlite<AcessoDbContext>(services, acessoConn);
        SubstituirDbContextPorSqlite<AtendimentoClinicoDbContext>(services, clinicoConn);

        await using var provider = services.BuildServiceProvider();

        var ex = await Record.ExceptionAsync(() => provider.ApplyDatabaseMigrationsAsync());

        Assert.Null(ex);
    }

    private static ServiceCollection CriarServiceCollectionComTodosOsModulos()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddIdentidadeModule(
            connectionStringFactory: _ => DummyConnectionString,
            jwtSettingsFactory: _ => new JwtSettings(
                SecretKey: "chave-secreta-ficticia-para-testes-unitarios-32bytes",
                Issuer: "VetApp.Api.Tests",
                Audience: "VetApp.Client.Tests",
                ExpirationMinutes: 60));

        services.AddAnimaisModule(_ => DummyConnectionString);
        services.AddVacinacaoModule(_ => DummyConnectionString);
        services.AddAcessoModule(_ => DummyConnectionString);
        services.AddAtendimentoClinicoModule(_ => DummyConnectionString);

        return services;
    }

    private static SqliteConnection CriarConexaoSqliteEmMemoria()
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

    private sealed class FakeModuleDatabaseMigrator(
        string moduleName,
        Func<CancellationToken, Task> onMigrate) : IModuleDatabaseMigrator
    {
        public string ModuleName { get; } = moduleName;

        public Task MigrateAsync(CancellationToken cancellationToken = default) =>
            onMigrate(cancellationToken);
    }
}
