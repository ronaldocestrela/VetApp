using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace VetApp.Api.OpenApi;

/// <summary>
/// Transformador de documento OpenAPI responsável por registrar o esquema de segurança
/// HTTP Bearer (JWT) para permitir testes autenticados diretamente pelo Scalar.
/// </summary>
public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    /// <summary>
    /// Nome identificador do esquema de segurança Bearer no documento OpenAPI.
    /// </summary>
    public const string SchemeName = "Bearer";

    /// <summary>
    /// Adiciona o esquema de autenticação Bearer JWT aos componentes do documento OpenAPI.
    /// </summary>
    /// <param name="document">Documento OpenAPI em construção.</param>
    /// <param name="context">Contexto de transformação do documento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>Tarefa concluída após a aplicação da transformação.</returns>
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        // Registra o esquema Bearer JWT padrão para que o Scalar exiba o campo de autorização.
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Informe o token JWT no formato: Bearer {seu_token}."
        };

        return Task.CompletedTask;
    }
}
