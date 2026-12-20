using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VetApp.Shared.Database;

namespace VetApp.Modules.Identidade.Data;

/// <summary>
/// Fábrica de design-time para geração de migrations do <see cref="VetAppIdentityDbContext"/> via <c>dotnet ef</c>.
/// </summary>
public sealed class VetAppIdentityDbContextFactory : IDesignTimeDbContextFactory<VetAppIdentityDbContext>
{
    /// <inheritdoc />
    public VetAppIdentityDbContext CreateDbContext(string[] args)
    {
        // Lê a string de conexão exclusivamente de variável de ambiente; usa placeholder apenas para scaffolding offline.
        var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=VetAppDesignTime;Trusted_Connection=False;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<VetAppIdentityDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Identity));

        return new VetAppIdentityDbContext(optionsBuilder.Options);
    }
}
