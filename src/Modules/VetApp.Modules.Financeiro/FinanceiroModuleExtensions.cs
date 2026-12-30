using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Financeiro.Contracts;
using VetApp.Modules.Financeiro.Data;
using VetApp.Modules.Financeiro.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.Financeiro;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Financeiro</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class FinanceiroModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="FinanceiroDbContext"/> (schema <c>financeiro</c>), <see cref="IFinanceiroService"/>
    /// e o contrato público <see cref="IFinanceiroModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddFinanceiroModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<FinanceiroDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Financeiro));
        });

        services.AddScoped<IFinanceiroService, FinanceiroService>();
        services.AddScoped<IFinanceiroModuleApi, FinanceiroModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, FinanceiroDatabaseMigrator>();

        return services;
    }
}
