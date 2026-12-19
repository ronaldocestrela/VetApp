using Scalar.AspNetCore;
using VetApp.Api.Endpoints;
using VetApp.Api.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// OpenAPI nativo do .NET 10 com esquema de segurança Bearer JWT para o Scalar.
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

var app = builder.Build();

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

app.MapHealthEndpoints();

app.Run();

/// <summary>
/// Ponto de entrada parcial da API exposto para testes de integração com <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program;
