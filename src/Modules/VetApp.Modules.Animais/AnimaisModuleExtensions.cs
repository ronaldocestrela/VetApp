using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Animais.Contracts;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.Animais;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Animais</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class AnimaisModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="AnimaisDbContext"/> (schema <c>animais</c>), <see cref="IAnimaisService"/>
    /// e o contrato público <see cref="IAnimaisModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddAnimaisModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<AnimaisDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Animais));
        });

        services.AddScoped<IAnimaisService, AnimaisService>();
        services.AddScoped<RastreabilidadeService>();
        services.AddScoped<IRastreabilidadeService>(sp => sp.GetRequiredService<RastreabilidadeService>());
        services.AddScoped<IDocumentoSanitarioOficialService, DocumentoSanitarioOficialService>();
        services.AddScoped<IAnimaisModuleApi, AnimaisModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, AnimaisDatabaseMigrator>();

        return services;
    }
}
