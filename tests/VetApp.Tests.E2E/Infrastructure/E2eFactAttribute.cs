namespace VetApp.Tests.E2E.Infrastructure;

/// <summary>
/// Atributo xUnit para testes E2E Mobile PWA que exige <c>E2E_ENABLED=true</c> (via variável de ambiente ou <c>.env</c>).
/// Quando a stack Docker E2E não está habilitada, o teste é ignorado explicitamente sem quebrar a suíte unitária/integração.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class E2eFactAttribute : FactAttribute
{
    /// <summary>
    /// Inicializa o atributo verificando se o ambiente E2E está habilitado.
    /// </summary>
    public E2eFactAttribute()
    {
        var config = E2eEnvironmentConfig.Load();
        if (!config.IsEnabled)
        {
            Skip = "Teste E2E Mobile PWA desabilitado. Suba `docker compose -f docker-compose.e2e.yml --env-file .env up -d --build` e execute com `E2E_ENABLED=true`.";
        }
    }
}
