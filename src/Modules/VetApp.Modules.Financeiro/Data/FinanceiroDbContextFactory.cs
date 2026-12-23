using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VetApp.Shared.Database;

namespace VetApp.Modules.Financeiro.Data;

/// <summary>
/// Fábrica em tempo de design utilizada exclusivamente pelo comando <c>dotnet ef migrations</c>
/// para o módulo <c>Financeiro</c>, sem hardcode de credenciais reais.
/// </summary>
public sealed class FinanceiroDbContextFactory : IDesignTimeDbContextFactory<FinanceiroDbContext>
{
    /// <inheritdoc />
    public FinanceiroDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=VetAppDesignTimeDb;User Id=sa;Password=DesignTimeOnly!2026;TrustServerCertificate=True;Encrypt=True;";

        var optionsBuilder = new DbContextOptionsBuilder<FinanceiroDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Financeiro));

        return new FinanceiroDbContext(optionsBuilder.Options);
    }
}
