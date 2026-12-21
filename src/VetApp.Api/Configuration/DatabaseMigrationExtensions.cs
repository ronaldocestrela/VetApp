using VetApp.Shared.Database;

namespace VetApp.Api.Configuration;

/// <summary>
/// Métodos de extensão para aplicar automaticamente as migrations de todos os módulos
/// do Monólito Modular durante a inicialização da aplicação.
/// </summary>
public static class DatabaseMigrationExtensions
{
    /// <summary>
    /// Aplica sequencialmente as migrations pendentes de todos os módulos registrados via
    /// <see cref="IModuleDatabaseMigrator"/> antes de iniciar o processamento de requisições HTTP.
    /// </summary>
    /// <param name="app">Aplicação web recém-construída.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>A própria <see cref="WebApplication"/> para encadeamento.</returns>
    public static async Task<WebApplication> ApplyDatabaseMigrationsAsync(
        this WebApplication app,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        await app.Services.ApplyDatabaseMigrationsAsync(cancellationToken);
        return app;
    }

    /// <summary>
    /// Resolve todos os <see cref="IModuleDatabaseMigrator"/> em um escopo dedicado e aplica
    /// as migrations pendentes de cada módulo na ordem de registro.
    /// </summary>
    /// <param name="services">Provedor raiz de serviços da aplicação.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>Tarefa assíncrona representando a conclusão de todas as migrations.</returns>
    public static async Task ApplyDatabaseMigrationsAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseMigrationExtensions));

        var migradores = scope.ServiceProvider
            .GetServices<IModuleDatabaseMigrator>()
            .ToArray();

        // A execução sequencial evita condição de corrida na criação inicial do banco de dados
        // e garante diagnóstico claro caso algum módulo falhe durante o arranque.
        foreach (var migrador in migradores)
        {
            logger.LogInformation(
                "Verificando e aplicando migrations pendentes do módulo {ModuleName}...",
                migrador.ModuleName);

            try
            {
                await migrador.MigrateAsync(cancellationToken);

                logger.LogInformation(
                    "Migrations do módulo {ModuleName} verificadas/aplicadas com sucesso.",
                    migrador.ModuleName);
            }
            catch (Exception ex)
            {
                logger.LogCritical(
                    ex,
                    "Falha crítica ao aplicar migrations do módulo {ModuleName} na inicialização.",
                    migrador.ModuleName);
                throw;
            }
        }
    }
}
