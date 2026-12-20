using Scalar.AspNetCore;
using VetApp.Api.Configuration;
using VetApp.Api.Endpoints;
using VetApp.Api.OpenApi;

EnvironmentConfigurationExtensions.LoadDotEnvIfPresent();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddVetAppEnvironmentConfiguration();

// OpenAPI nativo do .NET 10 com esquema de segurança Bearer JWT para o Scalar.
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

var app = builder.Build();

// Falha imediatamente na inicialização se qualquer variável crítica do .env estiver ausente ou inválida.
app.ValidateEnvironmentOnStartup();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("VetApp API")
            .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
    });
}

app.UseHttpsRedirection();
app.UseCors(EnvironmentConfigurationExtensions.DefaultCorsPolicyName);

app.MapHealthEndpoints();

app.Run();

/// <summary>
/// Ponto de entrada parcial da API exposto para testes de integração com <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program;
