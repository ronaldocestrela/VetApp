using Amazon.Runtime;
using Amazon.S3;
using VetApp.Api.Configuration;
using VetApp.Shared.Storage;

namespace VetApp.Api.Infrastructure.Storage;

/// <summary>
/// Métodos de extensão para registrar o serviço de armazenamento S3/MinIO (<see cref="IFileStorageService"/>) na DI.
/// </summary>
public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Registra o cliente <see cref="IAmazonS3"/> apontando para o MinIO configurado em <see cref="EnvironmentSettings"/>
    /// e expõe <see cref="IFileStorageService"/> para todos os módulos do Monólito Modular.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddVetAppFileStorage(this IServiceCollection services)
    {
        services.AddSingleton<IAmazonS3>(sp =>
        {
            var env = sp.GetRequiredService<EnvironmentSettings>();
            var serviceUrl = MontarServiceUrl(env.MinioEndpoint, env.MinioUseSsl);

            var config = new AmazonS3Config
            {
                ServiceURL = serviceUrl,
                ForcePathStyle = true,
                UseHttp = !env.MinioUseSsl
            };

            var credentials = new BasicAWSCredentials(env.MinioAccessKey, env.MinioSecretKey);
            return new AmazonS3Client(credentials, config);
        });

        services.AddSingleton<IFileStorageService, MinioFileStorageService>();

        return services;
    }

    private static string MontarServiceUrl(string endpoint, bool useSsl)
    {
        if (endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            endpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return endpoint;
        }

        var esquema = useSsl ? "https" : "http";
        return $"{esquema}://{endpoint}";
    }
}
