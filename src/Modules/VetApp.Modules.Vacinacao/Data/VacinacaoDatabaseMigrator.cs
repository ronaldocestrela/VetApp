using Microsoft.EntityFrameworkCore;
using VetApp.Shared.Database;

namespace VetApp.Modules.Vacinacao.Data;

internal sealed class VacinacaoDatabaseMigrator(VacinacaoDbContext dbContext) : IModuleDatabaseMigrator
{
    public string ModuleName => "Vacinacao";

    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        // As migrations geradas neste módulo são específicas para SQL Server (schemas e tipos T-SQL).
        // Em testes de integração com SQLite In-Memory o esquema é criado via EnsureCreated().
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
