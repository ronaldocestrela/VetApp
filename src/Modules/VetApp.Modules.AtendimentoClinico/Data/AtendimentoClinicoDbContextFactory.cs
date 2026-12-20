using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VetApp.Shared.Database;

namespace VetApp.Modules.AtendimentoClinico.Data;

/// <summary>
/// Fábrica de design-time para geração de migrations do <see cref="AtendimentoClinicoDbContext"/> via <c>dotnet ef</c>.
/// </summary>
public sealed class AtendimentoClinicoDbContextFactory : IDesignTimeDbContextFactory<AtendimentoClinicoDbContext>
{
    /// <inheritdoc />
    public AtendimentoClinicoDbContext CreateDbContext(string[] args)
    {
        // Lê a string de conexão exclusivamente de variável de ambiente; usa placeholder apenas para scaffolding offline.
        var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=VetAppDesignTime;Trusted_Connection=False;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<AtendimentoClinicoDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Clinico));

        return new AtendimentoClinicoDbContext(optionsBuilder.Options);
    }
}
