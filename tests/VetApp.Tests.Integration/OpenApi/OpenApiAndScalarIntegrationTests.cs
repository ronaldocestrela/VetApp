using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using VetApp.Shared.Contracts.Sistema;

namespace VetApp.Tests.Integration.OpenApi;

/// <summary>
/// Testes de integração validando o endpoint de saúde, o documento OpenAPI nativo e a interface do Scalar.
/// </summary>
public sealed class OpenApiAndScalarIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    /// <summary>
    /// Inicializa o cliente HTTP de integração no ambiente de desenvolvimento para expor OpenAPI e Scalar.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação ASP.NET Core para testes de integração.</param>
    public OpenApiAndScalarIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"))
            .CreateClient();
    }

    /// <summary>
    /// Garante que o endpoint de saúde responde 200 OK com o contrato <see cref="ApiHealthResponse"/>.
    /// </summary>
    [Fact]
    public async Task GetHealth_DeveRetornarOkComPayloadValido()
    {
        var response = await _client.GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiHealthResponse>();
        Assert.NotNull(payload);
        Assert.Equal("Healthy", payload.Status);
        Assert.Equal("VetApp.Api", payload.Aplicacao);
    }

    /// <summary>
    /// Garante que o documento OpenAPI inclui o endpoint de saúde, documentação XML e esquema Bearer JWT.
    /// </summary>
    [Fact]
    public async Task GetOpenApiDocument_DeveConterEndpointHealthDocumentacaoXmlEEsquemaBearerJwt()
    {
        var response = await _client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.True(root.TryGetProperty("paths", out var paths));
        Assert.True(paths.TryGetProperty("/api/v1/health", out var healthPath));
        Assert.True(healthPath.TryGetProperty("get", out var getOperation));
        Assert.True(getOperation.TryGetProperty("summary", out var summary));
        Assert.False(string.IsNullOrWhiteSpace(summary.GetString()));

        Assert.True(root.TryGetProperty("components", out var components));
        Assert.True(components.TryGetProperty("securitySchemes", out var schemes));
        Assert.True(schemes.TryGetProperty("Bearer", out var bearerScheme));
        Assert.Equal("http", bearerScheme.GetProperty("type").GetString());
        Assert.Equal("bearer", bearerScheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", bearerScheme.GetProperty("bearerFormat").GetString());
    }

    /// <summary>
    /// Garante que a interface visual do Scalar está acessível em /scalar/v1.
    /// </summary>
    [Fact]
    public async Task GetScalarReference_DeveRetornarOk()
    {
        var response = await _client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
