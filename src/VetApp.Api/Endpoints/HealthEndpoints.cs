using VetApp.Shared.Contracts.Sistema;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de verificação de saúde e diagnóstico inicial da API do VetApp.
/// </summary>
public static class HealthEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de saúde em <c>/api/v1/health</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/health")
            .WithTags("Sistema");

        group.MapGet("/", ObterSaudeApi)
            .WithName("ObterSaudeApi")
            .WithSummary("Verifica a disponibilidade da API do VetApp.")
            .WithDescription("Retorna o status operacional atual da API e o horário UTC do servidor.")
            .Produces<ApiHealthResponse>(StatusCodes.Status200OK);

        return app;
    }

    /// <summary>
    /// Retorna o estado atual de disponibilidade da API.
    /// </summary>
    /// <returns>Resposta HTTP 200 OK com <see cref="ApiHealthResponse"/>.</returns>
    private static IResult ObterSaudeApi()
    {
        var response = new ApiHealthResponse(
            Status: "Healthy",
            Aplicacao: "VetApp.Api",
            TimestampUtc: DateTimeOffset.UtcNow);

        return Results.Ok(response);
    }
}
