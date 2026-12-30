using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VetApp.Shared.Contracts.Sistema;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.OpenApi;

/// <summary>
/// Testes de integração validando o endpoint de saúde, o documento OpenAPI nativo e a interface do Scalar.
/// </summary>
public sealed class OpenApiAndScalarIntegrationTests : IClassFixture<VetAppWebApplicationFactory>
{
    private readonly HttpClient _client;

    /// <summary>
    /// Inicializa o cliente HTTP de integração no ambiente de desenvolvimento para expor OpenAPI e Scalar.
    /// </summary>
    /// <param name="factory">Fábrica de aplicação ASP.NET Core configurada para testes de integração.</param>
    public OpenApiAndScalarIntegrationTests(VetAppWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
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

    /// <summary>
    /// Audita todos os endpoints expostos no documento OpenAPI para garantir descrição,
    /// respostas HTTP documentadas e exemplos de payload nos contratos de entrada e saída.
    /// </summary>
    [Fact]
    public async Task GetOpenApiDocument_TodosOsEndpointsDevemPossuirDescricaoRespostasEExemplosDePayload()
    {
        var response = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var paths = root.GetProperty("paths");
        var schemas = root.GetProperty("components").GetProperty("schemas");
        var metodosHttp = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "get", "post", "put", "delete", "patch"
        };

        var totalOperacoes = 0;

        foreach (var path in paths.EnumerateObject())
        {
            foreach (var operacao in path.Value.EnumerateObject())
            {
                if (!metodosHttp.Contains(operacao.Name))
                {
                    continue;
                }

                totalOperacoes++;

                Assert.True(
                    operacao.Value.TryGetProperty("summary", out var summary) && !string.IsNullOrWhiteSpace(summary.GetString()),
                    $"Endpoint {operacao.Name.ToUpperInvariant()} {path.Name} não possui summary no OpenAPI.");

                Assert.True(
                    operacao.Value.TryGetProperty("description", out var description) && !string.IsNullOrWhiteSpace(description.GetString()),
                    $"Endpoint {operacao.Name.ToUpperInvariant()} {path.Name} não possui description no OpenAPI.");

                Assert.True(
                    operacao.Value.TryGetProperty("responses", out var responses) && responses.EnumerateObject().Any(),
                    $"Endpoint {operacao.Name.ToUpperInvariant()} {path.Name} não possui respostas HTTP documentadas.");

                if (operacao.Value.TryGetProperty("requestBody", out var requestBody)
                    && requestBody.TryGetProperty("content", out var content)
                    && content.TryGetProperty("application/json", out var jsonMedia)
                    && jsonMedia.TryGetProperty("schema", out var requestSchema))
                {
                    Assert.True(
                        SchemaPossuiExemplo(requestSchema, schemas),
                        $"Endpoint {operacao.Name.ToUpperInvariant()} {path.Name} não possui exemplo de payload no requestBody.");
                }
            }
        }

        Assert.True(totalOperacoes >= 19, $"Esperava-se ao menos 19 operações documentadas no OpenAPI, encontrado: {totalOperacoes}.");

        string[] schemasRespostaEsperados =
        [
            "ApiHealthResponse",
            "AuthResponseDto",
            "UsuarioMeDto",
            "AnimalDto",
            "RegistroVacinaDto",
            "ConviteAcessoDto",
            "AcessoVeterinarioDto",
            "PacienteAutorizadoDto",
            "AtendimentoClinicoResumoDto",
            "AtendimentoClinicoDetalheDto",
            // Schemas de resposta introduzidos na V2
            "SolicitacaoAcessoDto",
            "DocumentoClinicoDetalheDto",
            "CarenciaAtivaDto",
            "RodizioAntiparasitarioDto",
            "CalendarioRegionalResponseDto",
            "LoteDto",
            "CurvaGmdResponseDto",
            "DocumentoSanitarioOficialDto",
            "ResumoGtaAnimalDto",
            "EventoReprodutivoDto",
            "PedigreeAnimalDto",
            "LancamentoCustoDto",
            "ResumoFinanceiroVisitaDto",
            "AgendamentoVisitaDto",
            "StatusIntegracaoGoogleDto"
        ];

        foreach (var schemaName in schemasRespostaEsperados)
        {
            Assert.True(
                schemas.TryGetProperty(schemaName, out var schemaElement) && PossuiPropriedadeExemplo(schemaElement),
                $"Schema de resposta '{schemaName}' não possui exemplo de payload no OpenAPI.");
        }
    }

    /// <summary>
    /// Audita especificamente que todos os grupos de endpoints introduzidos na V2
    /// (<c>/lotes</c>, <c>/reproducao</c>, <c>/financeiro</c>, <c>/agenda</c>,
    /// <c>/documentos-clinicos</c>, <c>/documentos-oficiais</c> e <c>/calendario-regional</c>)
    /// constam no documento OpenAPI exposto pelo Scalar.
    /// </summary>
    [Fact]
    public async Task GetOpenApiDocument_DeveConterTodosOsGruposDeEndpointsDaV2()
    {
        var response = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var paths = document.RootElement.GetProperty("paths")
            .EnumerateObject()
            .Select(p => p.Name)
            .ToArray();

        string[] fragmentosRotasV2Obrigatorios =
        [
            "/api/v1/lotes",
            "/api/v1/reproducao",
            "/api/v1/financeiro",
            "/api/v1/agenda",
            "/api/v1/documentos-clinicos",
            "/documentos-oficiais",
            "/api/v1/vacinacao/calendario-regional"
        ];

        foreach (var fragmento in fragmentosRotasV2Obrigatorios)
        {
            Assert.True(
                paths.Any(p => p.Contains(fragmento, StringComparison.OrdinalIgnoreCase)),
                $"Nenhum endpoint contendo '{fragmento}' foi encontrado no documento OpenAPI (/openapi/v1.json).");
        }
    }

    private static bool SchemaPossuiExemplo(JsonElement schemaElement, JsonElement componentsSchemas)
    {
        if (PossuiPropriedadeExemplo(schemaElement))
        {
            return true;
        }

        if (schemaElement.TryGetProperty("$ref", out var refProp))
        {
            var refValue = refProp.GetString();
            const string prefix = "#/components/schemas/";
            if (!string.IsNullOrEmpty(refValue) && refValue.StartsWith(prefix, StringComparison.Ordinal))
            {
                var targetName = refValue[prefix.Length..];
                if (componentsSchemas.TryGetProperty(targetName, out var targetSchema))
                {
                    return PossuiPropriedadeExemplo(targetSchema);
                }
            }
        }

        return false;
    }

    private static bool PossuiPropriedadeExemplo(JsonElement schemaElement)
    {
        if (schemaElement.TryGetProperty("example", out _))
        {
            return true;
        }

        return schemaElement.TryGetProperty("examples", out var examples)
            && examples.ValueKind == JsonValueKind.Array
            && examples.GetArrayLength() > 0;
    }
}
