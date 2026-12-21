using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Acesso.Contracts;
using VetApp.Modules.Acesso.Data;
using VetApp.Modules.Acesso.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.Acesso;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Acesso</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class AcessoModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="AcessoDbContext"/> (schema <c>acesso</c>), <see cref="IAcessoService"/>
    /// e a implementação oficial de <see cref="IAcessoModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddAcessoModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<AcessoDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Acesso));
        });

        services.AddScoped<IAcessoService, AcessoService>();
        services.AddScoped<IAcessoModuleApi, AcessoModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, AcessoDatabaseMigrator>();

        return services;
    }
}
