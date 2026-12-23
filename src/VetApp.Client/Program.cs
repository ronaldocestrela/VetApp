using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Radzen;
using VetApp.Client;
using VetApp.Client.Auth;
using VetApp.Client.Services;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Vacinacao;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? builder.HostEnvironment.BaseAddress;

builder.Services.AddRadzenComponents();
builder.Services.AddAuthorizationCore();

builder.Services.AddScoped<ILocalStorageService, BrowserLocalStorageService>();
builder.Services.AddScoped<PreferenciasLocalStorageService>();
builder.Services.AddScoped<IOfflineDatabaseService, SqliteWasmOfflineDatabaseService>();
builder.Services.AddScoped<IConnectivityService, BrowserConnectivityService>();

builder.Services.AddScoped<JwtAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<JwtAuthenticationStateProvider>());
builder.Services.AddScoped<AuthorizationMessageHandler>();

builder.Services.AddHttpClient("VetApp.Api", client =>
    {
        client.BaseAddress = new Uri(apiBaseUrl);
    })
    .AddHttpMessageHandler<AuthorizationMessageHandler>();

builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("VetApp.Api"));
builder.Services.AddScoped<AuthApiClient>();
builder.Services.AddScoped<AnimaisApiClient>();
builder.Services.AddScoped<IAnimaisApiClient>(sp => sp.GetRequiredService<AnimaisApiClient>());
builder.Services.AddScoped<VacinacaoApiClient>();
builder.Services.AddScoped<IVacinacaoApiClient>(sp => sp.GetRequiredService<VacinacaoApiClient>());
builder.Services.AddScoped<ManejoApiClient>();
builder.Services.AddScoped<IManejoApiClient>(sp => sp.GetRequiredService<ManejoApiClient>());
builder.Services.AddScoped<IPesagemOfflineSyncClient>(sp => sp.GetRequiredService<ManejoApiClient>());
builder.Services.AddScoped<ReproducaoApiClient>();
builder.Services.AddScoped<IReproducaoApiClient>(sp => sp.GetRequiredService<ReproducaoApiClient>());
builder.Services.AddScoped<AcessoApiClient>();
builder.Services.AddScoped<AtendimentoClinicoApiClient>();
builder.Services.AddScoped<IAtendimentoClinicoApiClient>(sp => sp.GetRequiredService<AtendimentoClinicoApiClient>());
builder.Services.AddScoped<DocumentoClinicoApiClient>();
builder.Services.AddScoped<FinanceiroApiClient>();
builder.Services.AddScoped<AgendaApiClient>();
builder.Services.AddScoped<IOfflineSyncService, OfflineSyncService>();
builder.Services.AddScoped<PdfDownloadService>();
builder.Services.AddSingleton<IClassificadorFuncoesVitais, ClassificadorFuncoesVitais>();
builder.Services.AddSingleton<ICalculadoraDosagemService, CalculadoraDosagemService>();
builder.Services.AddScoped<ISpeechRecognitionService, BrowserSpeechRecognitionService>();

await builder.Build().RunAsync();
