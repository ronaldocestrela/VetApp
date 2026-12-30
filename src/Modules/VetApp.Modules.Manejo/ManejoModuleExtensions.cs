using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Manejo.Contracts;
using VetApp.Modules.Manejo.Data;
using VetApp.Modules.Manejo.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.Manejo;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Manejo</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class ManejoModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="ManejoDbContext"/> (schema <c>manejo</c>), <see cref="IManejoService"/>,
    /// <see cref="ICalculadoraGmdService"/> e o contrato público <see cref="IManejoModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddManejoModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICalculadoraGmdService, CalculadoraGmdService>();

        services.AddDbContext<ManejoDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Manejo));
        });

        services.AddScoped<IManejoService, ManejoService>();
        services.AddScoped<IManejoModuleApi, ManejoModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, ManejoDatabaseMigrator>();

        return services;
    }
}
