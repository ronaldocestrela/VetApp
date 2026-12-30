using Microsoft.EntityFrameworkCore;
using VetApp.Shared.Database;

namespace VetApp.Modules.Financeiro.Data;

/// <summary>
/// Executa as migrations pendentes do <see cref="FinanceiroDbContext"/> na inicialização da aplicação.
/// </summary>
public sealed class FinanceiroDatabaseMigrator : IModuleDatabaseMigrator
{
    private readonly FinanceiroDbContext _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="FinanceiroDatabaseMigrator"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core do módulo Financeiro.</param>
    public FinanceiroDatabaseMigrator(FinanceiroDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public string ModuleName => "Financeiro";

    /// <inheritdoc />
    public int Order => 80;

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
