using Microsoft.Playwright;

namespace VetApp.Tests.E2E.Infrastructure;

/// <summary>
/// Fixture xUnit responsável por gerenciar o ciclo de vida do Playwright em modo mobile PWA
/// (viewport <c>390x844</c>, eventos de toque, idioma <c>pt-BR</c>) e verificar a prontidão da stack Docker E2E.
/// </summary>
public sealed class MobilePwaBrowserFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    /// <summary>
    /// Configuração efetiva carregada do ambiente/<c>.env</c>.
    /// </summary>
    public E2eEnvironmentConfig Config { get; } = E2eEnvironmentConfig.Load();

    /// <summary>
    /// Instância do navegador Chromium compartilhada pelos testes da classe.
    /// </summary>
    public IBrowser Browser => _browser
        ?? throw new InvalidOperationException("O navegador Playwright não foi inicializado. Confirme E2E_ENABLED=true.");

    /// <summary>
    /// Inicializa o Playwright e valida se a API e o frontend Blazor WASM estão respondendo antes da execução.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (!Config.IsEnabled)
        {
            return;
        }

        await VerificarSaudeAmbienteAsync();

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = Config.Headless
        });
    }

    /// <summary>
    /// Encerra o navegador e libera os recursos do Playwright.
    /// </summary>
    public async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
    }

    /// <summary>
    /// Cria um contexto isolado simulando um smartphone moderno em português do Brasil,
    /// com suporte a toque, downloads e aceitação de certificado TLS local.
    /// </summary>
    /// <returns>Novo <see cref="IBrowserContext"/> configurado para perfil mobile PWA.</returns>
    public async Task<IBrowserContext> CreateMobileContextAsync()
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = Config.BaseUrl,
            ViewportSize = new ViewportSize { Width = 390, Height = 844 },
            IsMobile = true,
            HasTouch = true,
            Locale = "pt-BR",
            TimezoneId = "America/Sao_Paulo",
            IgnoreHTTPSErrors = true,
            AcceptDownloads = true
        });

        context.SetDefaultTimeout(30_000);
        context.SetDefaultNavigationTimeout(45_000);
        return context;
    }

    /// <summary>
    /// Salva uma captura de tela diagnóstica em <c>TestResults/e2e</c> para facilitar a análise de falhas.
    /// </summary>
    /// <param name="page">Página ativa do Playwright.</param>
    /// <param name="nomeArquivo">Nome descritivo do arquivo PNG.</param>
    public static async Task SalvarScreenshotDiagnosticoAsync(IPage page, string nomeArquivo)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults", "e2e");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{nomeArquivo}.png");
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = path,
            FullPage = true
        });
    }

    private async Task VerificarSaudeAmbienteAsync()
    {
        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        using var http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        var healthUrl = $"{Config.ApiBaseUrl}/api/v1/health";
        HttpResponseMessage? healthResponse = null;
        Exception? lastError = null;

        for (var tentativa = 1; tentativa <= 6; tentativa++)
        {
            try
            {
                healthResponse = await http.GetAsync(healthUrl);
                if (healthResponse.IsSuccessStatusCode)
                {
                    break;
                }
            }
            catch (Exception ex)
            {
                lastError = ex;
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        if (healthResponse is null || !healthResponse.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"A stack E2E não respondeu em '{healthUrl}'. Suba os containers com `docker compose -f docker-compose.e2e.yml --env-file .env up -d --build`.",
                lastError);
        }

        var clientResponse = await http.GetAsync(Config.BaseUrl);
        if (!clientResponse.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"O frontend PWA não respondeu com sucesso em '{Config.BaseUrl}' (HTTP {(int)clientResponse.StatusCode}).");
        }
    }
}
