using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VetApp.Shared.Database;

namespace VetApp.Modules.Reproducao.Data;

/// <summary>
/// Fábrica de design-time para geração de migrations do <see cref="ReproducaoDbContext"/> via <c>dotnet ef</c>.
/// </summary>
public sealed class ReproducaoDbContextFactory : IDesignTimeDbContextFactory<ReproducaoDbContext>
{
    /// <inheritdoc />
    public ReproducaoDbContext CreateDbContext(string[] args)
    {
        // Lê a string de conexão exclusivamente de variável de ambiente; usa placeholder apenas para scaffolding offline.
        var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=VetAppDesignTime;Trusted_Connection=False;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<ReproducaoDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Reproducao));

        return new ReproducaoDbContext(optionsBuilder.Options);
    }
}
