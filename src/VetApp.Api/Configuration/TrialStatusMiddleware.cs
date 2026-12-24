using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;

namespace VetApp.Api.Configuration;

/// <summary>
/// Middleware responsável por bloquear operações de escrita (<c>POST</c>, <c>PUT</c>, <c>PATCH</c>, <c>DELETE</c>)
/// para usuários autenticados cujo período de teste gratuito de 14 dias tenha expirado, retornando HTTP <c>402 Payment Required</c>
/// com <c>errorCode = "TRIAL_EXPIRED"</c> e mantendo liberadas consultas de leitura (<c>GET</c>) e rotas públicas de autenticação/saúde.
/// </summary>
public sealed class TrialStatusMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="TrialStatusMiddleware"/>.
    /// </summary>
    /// <param name="next">Próximo delegate do pipeline HTTP.</param>
    public TrialStatusMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Avalia se a requisição exige verificação de trial ativo e bloqueia escritas quando expirado.
    /// </summary>
    /// <param name="context">Contexto HTTP da requisição atual.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo de Identidade para checagem do status efetivo do plano.</param>
    public async Task InvokeAsync(HttpContext context, IIdentidadeModuleApi identidadeModuleApi)
    {
        if (DeveVerificarEscrita(context)
            && context.User.Identity?.IsAuthenticated == true
            && context.User.TryObterUsuarioId(out var userId))
        {
            var statusResult = await identidadeModuleApi.ObterStatusPlanoEfetivoAsync(userId, context.RequestAborted);
            if (statusResult.IsSuccess && statusResult.Value == StatusPlano.Expirado)
            {
                context.Response.StatusCode = StatusCodes.Status402PaymentRequired;
                context.Response.ContentType = "application/problem+json; charset=utf-8";

                var problem = new ProblemDetails
                {
                    Title = "Período de teste expirado",
                    Detail = "Seu período de teste gratuito de 14 dias foi encerrado. Seus dados continuam disponíveis para consulta e exportação; ative seu plano para voltar a registrar novas informações.",
                    Status = StatusCodes.Status402PaymentRequired,
                    Instance = context.Request.Path
                };
                problem.Extensions["errorCode"] = "TRIAL_EXPIRED";
                problem.Extensions["errorType"] = "PaymentRequired";

                await context.Response.WriteAsync(
                    JsonSerializer.Serialize(problem, JsonOptions),
                    context.RequestAborted);
                return;
            }
        }

        await _next(context);
    }

    private static bool DeveVerificarEscrita(HttpContext context)
    {
        var method = context.Request.Method;
        var isWriteMethod = HttpMethods.IsPost(method)
                            || HttpMethods.IsPut(method)
                            || HttpMethods.IsPatch(method)
                            || HttpMethods.IsDelete(method);

        if (!isWriteMethod)
        {
            return false;
        }

        var path = context.Request.Path.Value ?? string.Empty;

        // Mantém sempre acessíveis apenas as rotas públicas de autenticação/cadastro e monitoramento de saúde.
        // Rotas autenticadas de escrita em /api/v1/auth/veterinario/* (assinatura, Pix) são bloqueadas quando o trial expira.
        if (path.Equals("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/v1/auth/registrar-proprietario", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/v1/auth/registrar-veterinario", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/health", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}
