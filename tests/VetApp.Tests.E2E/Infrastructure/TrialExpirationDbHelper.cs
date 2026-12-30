using Microsoft.Data.SqlClient;

namespace VetApp.Tests.E2E.Infrastructure;

/// <summary>
/// Utilitário isolado de banco para simular a expiração do período de teste gratuito de 14 dias
/// na Etapa 8 da jornada de campo, operando diretamente sobre o banco E2E (<c>VetAppE2eDb</c>)
/// sem acoplar o projeto de testes a <c>DbContext</c> internos dos módulos.
/// </summary>
public sealed class TrialExpirationDbHelper
{
    private readonly string _connectionString;

    /// <summary>
    /// Inicializa o helper com a string de conexão carregada do <c>.env</c>.
    /// </summary>
    /// <param name="connectionString">String de conexão do SQL Server 2025 do ambiente E2E.</param>
    public TrialExpirationDbHelper(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "String de conexão do SQL Server E2E não configurada. Verifique SQLSERVER_SA_PASSWORD e E2E_SQLSERVER_PORT no arquivo .env.");
        }

        _connectionString = connectionString;
    }

    /// <summary>
    /// Retrocede <c>DataInicioTrialUtc</c> e <c>DataFimTrialUtc</c> do usuário informado,
    /// mantendo <c>StatusPlano = 1 (Trial)</c> para validar o bloqueio automático por expiração.
    /// </summary>
    /// <param name="email">E-mail cadastrado do usuário a ter o trial expirado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação assíncrona.</param>
    public async Task ExpirarTrialPorEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            UPDATE [identity].[AspNetUsers]
            SET DataInicioTrialUtc = DATEADD(DAY, -20, SYSUTCDATETIME()),
                DataFimTrialUtc    = DATEADD(DAY, -6, SYSUTCDATETIME()),
                StatusPlano        = 1
            WHERE NormalizedEmail = @NormalizedEmail;
            """;

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@NormalizedEmail", email.Trim().ToUpperInvariant());

        var rows = await command.ExecuteNonQueryAsync(cancellationToken);
        if (rows != 1)
        {
            throw new InvalidOperationException(
                $"Esperava-se atualizar 1 usuário para expiração de trial, mas foram afetadas {rows} linha(s) para o e-mail '{email}'.");
        }
    }
}
