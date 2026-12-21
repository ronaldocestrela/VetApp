namespace VetApp.Shared.Database;

/// <summary>
/// Contrato público implementado por cada módulo do Monólito Modular para aplicar
/// automaticamente suas migrations do Entity Framework Core na inicialização da aplicação.
/// </summary>
public interface IModuleDatabaseMigrator
{
    /// <summary>
    /// Nome amigável do módulo proprietário do <c>DbContext</c> (ex.: <c>Identidade</c>, <c>Animais</c>).
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Aplica as migrations pendentes do módulo no banco de dados configurado.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>Tarefa assíncrona representando a conclusão da aplicação de migrations.</returns>
    Task MigrateAsync(CancellationToken cancellationToken = default);
}
