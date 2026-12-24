using Microsoft.Data.SqlClient;

namespace VetApp.Tests.E2E.Infrastructure;

/// <summary>
/// Configuração carregada a partir de variáveis de ambiente e do arquivo <c>.env</c> na raiz do repositório
/// para execução da suíte E2E Mobile PWA contra a stack real Docker Compose (SQL Server 2025 + MinIO).
/// </summary>
public sealed class E2eEnvironmentConfig
{
    private const string DefaultBaseUrl = "http://localhost:8088";
    private const int DefaultSqlServerPort = 1434;
    private const string DefaultSqlServerDatabase = "VetAppE2eDb";

    /// <summary>
    /// Indica se a execução dos testes E2E está habilitada (<c>E2E_ENABLED=true</c>).
    /// </summary>
    public bool IsEnabled { get; init; }

    /// <summary>
    /// URL base do frontend Blazor WebAssembly PWA (Caddy/HTTPS ou HTTP local).
    /// </summary>
    public string BaseUrl { get; init; } = DefaultBaseUrl;

    /// <summary>
    /// URL base da API HTTP (normalmente a mesma origem do Caddy via proxy <c>/api/*</c>).
    /// </summary>
    public string ApiBaseUrl { get; init; } = DefaultBaseUrl;

    /// <summary>
    /// Define se o navegador Playwright executa em modo headless (<c>true</c> por padrão).
    /// </summary>
    public bool Headless { get; init; } = true;

    /// <summary>
    /// String de conexão com o SQL Server 2025 do ambiente E2E, usada exclusivamente para
    /// simulação controlada da expiração do período de teste de 14 dias (Etapa 8).
    /// </summary>
    public string SqlServerConnectionString { get; init; } = string.Empty;

    /// <summary>
    /// Carrega a configuração combinando variáveis de ambiente do processo (prioritárias)
    /// com o arquivo <c>.env</c> localizado na raiz do repositório.
    /// </summary>
    /// <returns>Instância preenchida de <see cref="E2eEnvironmentConfig"/>.</returns>
    public static E2eEnvironmentConfig Load()
    {
        var dotenvValues = LoadDotEnvFromRepositoryRoot();

        string Get(string key, string fallback = "")
        {
            var processValue = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrWhiteSpace(processValue))
            {
                return processValue.Trim();
            }

            return dotenvValues.TryGetValue(key, out var fileValue) && !string.IsNullOrWhiteSpace(fileValue)
                ? fileValue.Trim()
                : fallback;
        }

        var enabledRaw = Get("E2E_ENABLED", "false");
        var isEnabled = enabledRaw.Equals("true", StringComparison.OrdinalIgnoreCase)
            || enabledRaw.Equals("1", StringComparison.OrdinalIgnoreCase);

        var baseUrl = Get("E2E_BASE_URL", DefaultBaseUrl).TrimEnd('/');
        var apiUrl = Get("E2E_API_URL", baseUrl).TrimEnd('/');
        var headlessRaw = Get("E2E_HEADLESS", "true");
        var headless = !headlessRaw.Equals("false", StringComparison.OrdinalIgnoreCase)
            && !headlessRaw.Equals("0", StringComparison.OrdinalIgnoreCase);

        var explicitE2eConn = Get("E2E_DB_CONNECTION_STRING");
        var sqlConnectionString = explicitE2eConn;

        if (string.IsNullOrWhiteSpace(sqlConnectionString))
        {
            var saPassword = Get("SQLSERVER_SA_PASSWORD");
            var portRaw = Get("E2E_SQLSERVER_PORT", DefaultSqlServerPort.ToString());
            var database = Get("E2E_SQLSERVER_DATABASE", DefaultSqlServerDatabase);
            if (!string.IsNullOrWhiteSpace(saPassword))
            {
                var builder = new SqlConnectionStringBuilder
                {
                    DataSource = $"127.0.0.1,{portRaw}",
                    InitialCatalog = database,
                    UserID = "sa",
                    Password = saPassword,
                    TrustServerCertificate = true,
                    Encrypt = true,
                    ConnectTimeout = 15
                };
                sqlConnectionString = builder.ConnectionString;
            }
        }

        return new E2eEnvironmentConfig
        {
            IsEnabled = isEnabled,
            BaseUrl = baseUrl,
            ApiBaseUrl = apiUrl,
            Headless = headless,
            SqlServerConnectionString = sqlConnectionString
        };
    }

    private static Dictionary<string, string> LoadDotEnvFromRepositoryRoot()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            var slnPath = Path.Combine(current.FullName, "VetApp.sln");
            var envPath = Path.Combine(current.FullName, ".env");
            if (File.Exists(slnPath))
            {
                if (File.Exists(envPath))
                {
                    foreach (var rawLine in File.ReadAllLines(envPath))
                    {
                        var line = rawLine.Trim();
                        if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                        {
                            continue;
                        }

                        var separatorIndex = line.IndexOf('=');
                        if (separatorIndex <= 0)
                        {
                            continue;
                        }

                        var key = line[..separatorIndex].Trim();
                        var value = line[(separatorIndex + 1)..].Trim().Trim('"', '\'');
                        values[key] = value;
                    }
                }

                break;
            }

            current = current.Parent;
        }

        return values;
    }
}
