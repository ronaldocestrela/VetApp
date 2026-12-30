using System.Text;
using DotNetEnv;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace VetApp.Api.Configuration;

/// <summary>
/// Métodos de extensão para carregamento de arquivos <c>.env</c> e validação fail-fast de variáveis críticas.
/// </summary>
public static class EnvironmentConfigurationExtensions
{
    /// <summary>
    /// Nome da política padrão de CORS configurada via <c>CORS_ALLOWED_ORIGINS</c>.
    /// </summary>
    public const string DefaultCorsPolicyName = "VetAppCorsPolicy";

    private const int MinimumJwtSecretBytes = 32;

    /// <summary>
    /// Carrega o arquivo <c>.env</c> local (percorrendo diretórios ascendentes até a raiz do repositório), caso exista.
    /// </summary>
    /// <remarks>
    /// Não lança exceção caso o arquivo <c>.env</c> não exista fisicamente, permitindo que variáveis sejam injetadas
    /// diretamente pelo sistema operacional, containers Docker ou pipelines de CI/CD.
    /// </remarks>
    public static void LoadDotEnvIfPresent()
    {
        Env.TraversePath().Load();
    }

    /// <summary>
    /// Valida de forma fail-fast todas as variáveis de ambiente obrigatórias e retorna o objeto <see cref="EnvironmentSettings"/>.
    /// </summary>
    /// <param name="configuration">Provedor de configuração da aplicação ASP.NET Core.</param>
    /// <returns>Instância validada de <see cref="EnvironmentSettings"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Lançada quando uma ou mais variáveis obrigatórias estão ausentes ou possuem formato inválido.
    /// </exception>
    public static EnvironmentSettings ValidateAndBindEnvironmentSettings(this IConfiguration configuration)
    {
        var erros = new List<string>();

        var dbConnectionString = LerObrigatoria(configuration, "DB_CONNECTION_STRING", erros);
        var jwtSecretKey = LerObrigatoria(configuration, "JWT_SECRET_KEY", erros);
        var jwtIssuer = LerObrigatoria(configuration, "JWT_ISSUER", erros);
        var jwtAudience = LerObrigatoria(configuration, "JWT_AUDIENCE", erros);
        var jwtExpirationRaw = LerObrigatoria(configuration, "JWT_EXPIRATION_MINUTES", erros);
        var corsAllowedOriginsRaw = LerObrigatoria(configuration, "CORS_ALLOWED_ORIGINS", erros);
        var minioEndpoint = LerObrigatoria(configuration, "MINIO_ENDPOINT", erros);
        var minioAccessKey = LerObrigatoria(configuration, "MINIO_ACCESS_KEY", erros);
        var minioSecretKey = LerObrigatoria(configuration, "MINIO_SECRET_KEY", erros);
        var minioBucketName = LerObrigatoria(configuration, "MINIO_BUCKET_NAME", erros);
        var minioUseSslRaw = LerObrigatoria(configuration, "MINIO_USE_SSL", erros);

        // Chave HMAC-SHA256 exige no mínimo 256 bits (32 bytes em UTF-8).
        if (!string.IsNullOrWhiteSpace(jwtSecretKey) && Encoding.UTF8.GetByteCount(jwtSecretKey) < MinimumJwtSecretBytes)
        {
            erros.Add($"JWT_SECRET_KEY deve possuir no mínimo {MinimumJwtSecretBytes} bytes (256 bits).");
        }

        var jwtExpirationMinutes = 0;
        if (!string.IsNullOrWhiteSpace(jwtExpirationRaw) &&
            (!int.TryParse(jwtExpirationRaw, out jwtExpirationMinutes) || jwtExpirationMinutes <= 0))
        {
            erros.Add("JWT_EXPIRATION_MINUTES deve ser um número inteiro positivo.");
        }

        var corsOrigins = string.IsNullOrWhiteSpace(corsAllowedOriginsRaw)
            ? []
            : corsAllowedOriginsRaw
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (!string.IsNullOrWhiteSpace(corsAllowedOriginsRaw) && corsOrigins.Length == 0)
        {
            erros.Add("CORS_ALLOWED_ORIGINS deve conter ao menos uma origem válida.");
        }

        var minioUseSsl = false;
        if (!string.IsNullOrWhiteSpace(minioUseSslRaw) && !bool.TryParse(minioUseSslRaw, out minioUseSsl))
        {
            erros.Add("MINIO_USE_SSL deve ser 'true' ou 'false'.");
        }

        // Variáveis opcionais do Google Calendar (validadas apenas quando preenchidas).
        var googleClientId = LerOpcional(configuration, "GOOGLE_OAUTH_CLIENT_ID");
        var googleClientSecret = LerOpcional(configuration, "GOOGLE_OAUTH_CLIENT_SECRET");
        var googleRedirectUri = LerOpcional(configuration, "GOOGLE_OAUTH_REDIRECT_URI");
        var googleTokenEncryptionKey = LerOpcional(configuration, "GOOGLE_TOKEN_ENCRYPTION_KEY");

        if (!string.IsNullOrWhiteSpace(googleTokenEncryptionKey)
            && Encoding.UTF8.GetByteCount(googleTokenEncryptionKey) < MinimumJwtSecretBytes)
        {
            erros.Add($"GOOGLE_TOKEN_ENCRYPTION_KEY deve possuir no mínimo {MinimumJwtSecretBytes} bytes (256 bits) quando informada.");
        }

        if (erros.Count > 0)
        {
            var detalhes = string.Join(" ", erros);
            throw new InvalidOperationException(
                $"Falha na inicialização do VetApp.Api: variáveis de ambiente obrigatórias ausentes ou inválidas. {detalhes}");
        }

        return new EnvironmentSettings(
            DbConnectionString: dbConnectionString,
            JwtSecretKey: jwtSecretKey,
            JwtIssuer: jwtIssuer,
            JwtAudience: jwtAudience,
            JwtExpirationMinutes: jwtExpirationMinutes,
            CorsAllowedOrigins: corsOrigins,
            MinioEndpoint: minioEndpoint,
            MinioAccessKey: minioAccessKey,
            MinioSecretKey: minioSecretKey,
            MinioBucketName: minioBucketName,
            MinioUseSsl: minioUseSsl,
            GoogleOAuthClientId: googleClientId,
            GoogleOAuthClientSecret: googleClientSecret,
            GoogleOAuthRedirectUri: googleRedirectUri,
            GoogleTokenEncryptionKey: googleTokenEncryptionKey);
    }

    /// <summary>
    /// Registra <see cref="EnvironmentSettings"/> e a política de CORS no contêiner de Injeção de Dependência.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddVetAppEnvironmentConfiguration(this IServiceCollection services)
    {
        services.AddSingleton(sp =>
            sp.GetRequiredService<IConfiguration>().ValidateAndBindEnvironmentSettings());

        services.AddCors();
        services.AddSingleton<IConfigureOptions<CorsOptions>, VetAppCorsOptionsSetup>();

        return services;
    }

    /// <summary>
    /// Executa a validação fail-fast das variáveis de ambiente imediatamente após a construção da aplicação.
    /// </summary>
    /// <param name="app">Aplicação web recém-construída.</param>
    /// <returns>A própria <see cref="WebApplication"/> para encadeamento.</returns>
    public static WebApplication ValidateEnvironmentOnStartup(this WebApplication app)
    {
        _ = app.Services.GetRequiredService<EnvironmentSettings>();
        return app;
    }

    private static string LerObrigatoria(IConfiguration configuration, string chave, List<string> erros)
    {
        var valor = configuration[chave];
        if (string.IsNullOrWhiteSpace(valor))
        {
            erros.Add($"Variável obrigatória '{chave}' não foi configurada.");
            return string.Empty;
        }

        return valor.Trim();
    }

    private static string? LerOpcional(IConfiguration configuration, string chave)
    {
        var valor = configuration[chave];
        return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }

    private sealed class VetAppCorsOptionsSetup(EnvironmentSettings settings) : IConfigureOptions<CorsOptions>
    {
        public void Configure(CorsOptions options)
        {
            options.AddPolicy(DefaultCorsPolicyName, policy =>
            {
                policy
                    .WithOrigins([.. settings.CorsAllowedOrigins])
                    .AllowAnyHeader()
                    .AllowAnyMethod();
            });
        }
    }
}
