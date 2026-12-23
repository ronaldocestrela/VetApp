using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Vacinacao.Contracts;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Modules.Vacinacao.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Database;

namespace VetApp.Modules.Vacinacao;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Vacinacao</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class VacinacaoModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="VacinacaoDbContext"/> (schema <c>vacinacao</c>), <see cref="IVacinacaoService"/>,
    /// <see cref="ISugestorRodizioAntiparasitario"/>, <see cref="ICalculadoraDosagemService"/>
    /// e o contrato público <see cref="IVacinacaoModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddVacinacaoModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ISugestorRodizioAntiparasitario, SugestorRodizioAntiparasitario>();
        services.TryAddSingleton<ICalculadoraDosagemService, CalculadoraDosagemService>();

        services.AddDbContext<VacinacaoDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Vacinacao));
        });

        services.AddScoped<IVacinacaoService, VacinacaoService>();
        services.AddScoped<IVacinacaoModuleApi, VacinacaoModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, VacinacaoDatabaseMigrator>();

        return services;
    }
}
