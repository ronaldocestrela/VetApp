namespace VetApp.Api.Configuration;

/// <summary>
/// Configurações críticas da aplicação carregadas exclusivamente a partir de variáveis de ambiente (<c>.env</c>).
/// </summary>
/// <param name="DbConnectionString">String de conexão com o banco SQL Server 2025.</param>
/// <param name="JwtSecretKey">Chave simétrica para assinatura de tokens JWT (mínimo 256 bits / 32 bytes UTF-8).</param>
/// <param name="JwtIssuer">Emissor (<c>iss</c>) dos tokens JWT.</param>
/// <param name="JwtAudience">Audiência (<c>aud</c>) dos tokens JWT.</param>
/// <param name="JwtExpirationMinutes">Tempo de expiração do token JWT em minutos.</param>
/// <param name="CorsAllowedOrigins">Lista de origens autorizadas na política de CORS.</param>
public sealed record EnvironmentSettings(
    string DbConnectionString,
    string JwtSecretKey,
    string JwtIssuer,
    string JwtAudience,
    int JwtExpirationMinutes,
    IReadOnlyList<string> CorsAllowedOrigins);
