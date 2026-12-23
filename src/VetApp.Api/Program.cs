using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;
using VetApp.Api.Configuration;
using VetApp.Api.Endpoints;
using VetApp.Api.Infrastructure.Storage;
using VetApp.Api.OpenApi;
using VetApp.Modules.Acesso;
using VetApp.Modules.Agenda;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Modules.Animais;
using VetApp.Modules.AtendimentoClinico;
using VetApp.Modules.Financeiro;
using VetApp.Modules.Identidade;
using VetApp.Modules.Identidade.Configuration;
using VetApp.Modules.Manejo;
using VetApp.Modules.Reproducao;
using VetApp.Modules.Vacinacao;

EnvironmentConfigurationExtensions.LoadDotEnvIfPresent();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddVetAppEnvironmentConfiguration();
builder.Services.AddVetAppFileStorage();

// Permite que a API reconheça o esquema HTTPS e o IP real encaminhados pelo Caddy/Cloudflare
// na rede interna do Docker, evitando redirecionamentos HTTP->HTTPS indevidos em produção.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // O container da API fica isolado em rede interna (vetapp_prod_internal) acessível apenas pelo Caddy.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Composição dos módulos do Monólito Modular via DI padrão do .NET.
builder.Services.AddIdentidadeModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString,
    jwtSettingsFactory: sp =>
    {
        var env = sp.GetRequiredService<EnvironmentSettings>();
        return new JwtSettings(
            SecretKey: env.JwtSecretKey,
            Issuer: env.JwtIssuer,
            Audience: env.JwtAudience,
            ExpirationMinutes: env.JwtExpirationMinutes);
    });

builder.Services.AddAnimaisModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddVacinacaoModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddAcessoModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddAtendimentoClinicoModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddManejoModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddReproducaoModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddFinanceiroModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString);

builder.Services.AddAgendaModule(
    connectionStringFactory: sp => sp.GetRequiredService<EnvironmentSettings>().DbConnectionString,
    googleSettingsFactory: sp =>
    {
        var env = sp.GetRequiredService<EnvironmentSettings>();
        return new GoogleCalendarSettings(
            ClientId: env.GoogleOAuthClientId,
            ClientSecret: env.GoogleOAuthClientSecret,
            RedirectUri: env.GoogleOAuthRedirectUri,
            TokenEncryptionKey: env.GoogleTokenEncryptionKey);
    });

// OpenAPI nativo do .NET 10 com esquema de segurança Bearer JWT e exemplos de payload para o Scalar.
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddSchemaTransformer<PayloadExamplesSchemaTransformer>();
});

var app = builder.Build();

// Falha imediatamente na inicialização se qualquer variável crítica do .env estiver ausente ou inválida.
app.ValidateEnvironmentOnStartup();

// Aplica automaticamente as migrations pendentes de todos os módulos do Monólito Modular no arranque.
await app.ApplyDatabaseMigrationsAsync();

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

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseCors(EnvironmentConfigurationExtensions.DefaultCorsPolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<TrialStatusMiddleware>();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapAnimaisEndpoints();
app.MapVacinacaoEndpoints();
app.MapAcessoEndpoints();
app.MapAtendimentoClinicoEndpoints();
app.MapDocumentoClinicoEndpoints();
app.MapManejoEndpoints();
app.MapReproducaoEndpoints();
app.MapFinanceiroEndpoints();
app.MapAgendaEndpoints();

app.Run();

/// <summary>
/// Ponto de entrada parcial da API exposto para testes de integração com <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program;
