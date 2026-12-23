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
/// <param name="MinioEndpoint">Host e porta do servidor MinIO/S3 (ex.: <c>localhost:9000</c> ou <c>minio:9000</c>).</param>
/// <param name="MinioAccessKey">Chave de acesso (Access Key) do MinIO/S3.</param>
/// <param name="MinioSecretKey">Chave secreta (Secret Key) do MinIO/S3.</param>
/// <param name="MinioBucketName">Nome do bucket padrão no MinIO/S3 para arquivos do VetApp.</param>
/// <param name="MinioUseSsl">Indica se a comunicação com o MinIO/S3 utiliza HTTPS/TLS.</param>
public sealed record EnvironmentSettings(
    string DbConnectionString,
    string JwtSecretKey,
    string JwtIssuer,
    string JwtAudience,
    int JwtExpirationMinutes,
    IReadOnlyList<string> CorsAllowedOrigins,
    string MinioEndpoint,
    string MinioAccessKey,
    string MinioSecretKey,
    string MinioBucketName,
    bool MinioUseSsl);
