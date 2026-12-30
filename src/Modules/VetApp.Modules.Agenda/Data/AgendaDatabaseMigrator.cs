using Microsoft.EntityFrameworkCore;
using VetApp.Shared.Database;

namespace VetApp.Modules.Agenda.Data;

/// <summary>
/// Executa as migrations pendentes do <see cref="AgendaDbContext"/> na inicialização da aplicação.
/// </summary>
public sealed class AgendaDatabaseMigrator : IModuleDatabaseMigrator
{
    private readonly AgendaDbContext _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgendaDatabaseMigrator"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core do módulo Agenda.</param>
    public AgendaDatabaseMigrator(AgendaDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public string ModuleName => "Agenda";

    /// <inheritdoc />
    public int Order => 90;

    /// <inheritdoc />
    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        if (!_dbContext.Database.IsRelational())
        {
            return;
        }

        var providerName = _dbContext.Database.ProviderName ?? string.Empty;
        if (providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            await _dbContext.Database.EnsureCreatedAsync(cancellationToken);
            return;
        }

        await _dbContext.Database.MigrateAsync(cancellationToken);
    }
}
