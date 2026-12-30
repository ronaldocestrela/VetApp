using Microsoft.EntityFrameworkCore;
using VetApp.Shared.Database;

namespace VetApp.Modules.Manejo.Data;

internal sealed class ManejoDatabaseMigrator(ManejoDbContext dbContext) : IModuleDatabaseMigrator
{
    public string ModuleName => "Manejo";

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
