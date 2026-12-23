using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VetApp.Shared.Database;

namespace VetApp.Modules.Agenda.Data;

/// <summary>
/// Fábrica em tempo de design utilizada exclusivamente pelo comando <c>dotnet ef migrations</c>
/// para o módulo <c>Agenda</c>, sem hardcode de credenciais reais.
/// </summary>
public sealed class AgendaDbContextFactory : IDesignTimeDbContextFactory<AgendaDbContext>
{
    /// <inheritdoc />
    public AgendaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
            ?? "Server=localhost,1433;Database=VetAppDesignTimeDb;User Id=sa;Password=DesignTimeOnly!2026;TrustServerCertificate=True;Encrypt=True;";

        var optionsBuilder = new DbContextOptionsBuilder<AgendaDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Agenda));

        return new AgendaDbContext(optionsBuilder.Options);
    }
}
