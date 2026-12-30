using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Modules.Agenda.Data;
using VetApp.Modules.Agenda.Services;
using VetApp.Shared.Database;

namespace VetApp.Modules.Agenda;

/// <summary>
/// Métodos de extensão para registro do módulo <c>Agenda</c> na Injeção de Dependência padrão do .NET.
/// </summary>
public static class AgendaModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="AgendaDbContext"/> (schema <c>agenda</c>), <see cref="IAgendaService"/>,
    /// <see cref="IIcsCalendarGenerator"/> e a integração opcional com Google Calendar (OAuth 2.0).
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 via DI.</param>
    /// <param name="googleSettingsFactory">Função que resolve as configurações opcionais de OAuth 2.0 do Google Calendar.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddAgendaModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory,
        Func<IServiceProvider, GoogleCalendarSettings> googleSettingsFactory)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(googleSettingsFactory);

        services.AddDbContext<AgendaDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Agenda));
        });

        services.AddSingleton<ITokenCryptoService, AesGcmTokenCryptoService>();
        services.AddSingleton<IIcsCalendarGenerator, IcsCalendarGenerator>();
        services.AddHttpClient<IGoogleCalendarClient, GoogleCalendarClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddScoped<IAgendaService, AgendaService>();
        services.AddScoped<IModuleDatabaseMigrator, AgendaDatabaseMigrator>();

        return services;
    }
}
