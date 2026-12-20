using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VetApp.Shared.Database;

namespace VetApp.Modules.Animais.Data;

/// <summary>
/// Fábrica de design-time para geração de migrations do <see cref="AnimaisDbContext"/> via <c>dotnet ef</c>.
/// </summary>
public sealed class AnimaisDbContextFactory : IDesignTimeDbContextFactory<AnimaisDbContext>
{
    /// <inheritdoc />
    public AnimaisDbContext CreateDbContext(string[] args)
    {
        // Lê a string de conexão exclusivamente de variável de ambiente; usa placeholder apenas para scaffolding offline.
        var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=VetAppDesignTime;Trusted_Connection=False;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<AnimaisDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Animais));

        return new AnimaisDbContext(optionsBuilder.Options);
    }
}
