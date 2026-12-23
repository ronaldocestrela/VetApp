using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.AtendimentoClinico.Contracts;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Modules.AtendimentoClinico.Services;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.AtendimentoClinico;

/// <summary>
/// Métodos de extensão para registro do módulo <c>AtendimentoClinico</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class AtendimentoClinicoModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="AtendimentoClinicoDbContext"/> (schema <c>clinico</c>), <see cref="IAtendimentoClinicoService"/>
    /// e o contrato público <see cref="IAtendimentoClinicoModuleApi"/>.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddAtendimentoClinicoModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<AtendimentoClinicoDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Clinico));
        });

        services.TryAddSingleton<IClassificadorFuncoesVitais, ClassificadorFuncoesVitais>();
        services.TryAddSingleton<IAtendimentoClinicoPdfGenerator, QuestPdfAtendimentoClinicoGenerator>();
        services.TryAddSingleton<IDocumentoClinicoPdfGenerator, QuestPdfDocumentoClinicoGenerator>();
        services.AddScoped<IAtendimentoClinicoService, AtendimentoClinicoService>();
        services.AddScoped<IDocumentoClinicoService, DocumentoClinicoService>();
        services.AddScoped<IAtendimentoClinicoModuleApi, AtendimentoClinicoModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, AtendimentoClinicoDatabaseMigrator>();

        return services;
    }
}
