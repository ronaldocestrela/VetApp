using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Reproducao.Contracts;
using VetApp.Modules.Reproducao.Data;
using VetApp.Modules.Reproducao.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.Reproducao;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Reproducao</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class ReproducaoModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="ReproducaoDbContext"/> (schema <c>reproducao</c>), <see cref="IReproducaoService"/>
    /// e o contrato público <see cref="IReproducaoModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddReproducaoModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<ReproducaoDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Reproducao));
        });

        services.AddScoped<IReproducaoService, ReproducaoService>();
        services.AddScoped<IReproducaoModuleApi, ReproducaoModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, ReproducaoDatabaseMigrator>();

        return services;
    }
}
