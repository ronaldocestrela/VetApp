using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Agenda.Services;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints do módulo <c>Agenda</c> em <c>/api/v1/agenda</c> (visitas, exportação <c>.ics</c> e Google Calendar OAuth 2.0).
/// </summary>
public static class AgendaEndpoints
{
    /// <summary>
    /// Mapeia as rotas do módulo <c>Agenda</c> em <c>/api/v1/agenda</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapAgendaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/agenda")
            .WithTags("Agenda");

        group.MapPost("/visitas", CriarVisitaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("CriarAgendamentoVisita")
            .WithSummary("Agenda uma nova visita ou retorno veterinário e sincroniza com o Google Calendar quando conectado.")
            .WithDescription("Persiste o agendamento no módulo Agenda e, caso o veterinário possua integração ativa com Google Calendar, tenta criar o evento externo de forma resiliente.")
            .Produces<AgendamentoVisitaDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status402PaymentRequired)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapGet("/visitas", ListarVisitasAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ListarAgendamentosVisitas")
            .WithSummary("Lista as visitas agendadas do usuário autenticado (veterinário ou proprietário).")
            .WithDescription("Retorna a agenda de visitas e retornos filtrável por janela temporal UTC, isolada ao usuário autenticado.")
            .Produces<IReadOnlyList<AgendamentoVisitaDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapGet("/visitas/{id:guid}", ObterVisitaPorIdAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterAgendamentoVisitaPorId")
            .WithSummary("Obtém detalhes de uma visita agendada específica.")
            .WithDescription("Retorna os metadados completos da visita, validando que o solicitante é o veterinário ou proprietário participante.")
            .Produces<AgendamentoVisitaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPut("/visitas/{id:guid}", AtualizarVisitaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("AtualizarAgendamentoVisita")
            .WithSummary("Atualiza título, descrição, local ou horário de uma visita agendada.")
            .WithDescription("Atualiza os dados locais do agendamento e sincroniza a alteração com o evento no Google Calendar quando conectado.")
            .Produces<AgendamentoVisitaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status402PaymentRequired)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPatch("/visitas/{id:guid}/status", AtualizarStatusVisitaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("AtualizarStatusAgendamentoVisita")
            .WithSummary("Atualiza o status de uma visita (veterinário: qualquer status; proprietário: confirmar ou cancelar).")
            .WithDescription("Transiciona o status da visita no ciclo Agendada/Confirmada/Concluida/Cancelada, removendo o evento do Google Calendar em caso de cancelamento.")
            .Produces<AgendamentoVisitaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status402PaymentRequired)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/visitas/{id:guid}", ExcluirVisitaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ExcluirAgendamentoVisita")
            .WithSummary("Remove uma visita agendada e seu evento sincronizado no Google Calendar.")
            .WithDescription("Exclui permanentemente o agendamento do veterinário titular e remove o evento correspondente no Google Calendar se sincronizado.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status402PaymentRequired)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/visitas/{id:guid}/ics", ExportarIcsAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ExportarAgendamentoVisitaIcs")
            .WithSummary("Exporta uma visita agendada em arquivo padrão iCalendar (.ics, RFC 5545).")
            .WithDescription("Gera e retorna um arquivo text/calendar (.ics) compatível com Google Calendar, Apple Calendar e Outlook.")
            .Produces(StatusCodes.Status200OK, contentType: "text/calendar")
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPost("/visitas/{id:guid}/sincronizar-google", SincronizarVisitaGoogleAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("SincronizarVisitaGoogleCalendar")
            .WithSummary("Reexecuta a sincronização de uma visita específica com o Google Calendar.")
            .WithDescription("Permite tentar novamente a criação ou atualização do evento na Google Calendar API após eventual indisponibilidade temporária.")
            .Produces<AgendamentoVisitaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/google/status", ObterStatusGoogleAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ObterStatusGoogleCalendar")
            .WithSummary("Consulta o estado da integração opcional com o Google Calendar.")
            .WithDescription("Informa se o ambiente possui credenciais OAuth configuradas e se o médico veterinário autenticado está conectado.")
            .Produces<StatusIntegracaoGoogleDto>(StatusCodes.Status200OK);

        group.MapGet("/google/conectar", ConectarGoogleAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ConectarGoogleCalendar")
            .WithSummary("Gera a URL de consentimento OAuth 2.0 do Google Calendar com state assinado.")
            .WithDescription("Retorna a URL oficial do Google OAuth 2.0 contendo parâmetro state assinado com HMAC-SHA256 válido por 15 minutos.")
            .Produces<GoogleConectarResponseDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapGet("/google/callback", CallbackGoogleAsync)
            .AllowAnonymous()
            .WithName("CallbackGoogleCalendar")
            .WithSummary("Recebe o redirecionamento OAuth 2.0 do Google, valida o state assinado e armazena os tokens criptografados.")
            .WithDescription("Valida o state HMAC-SHA256, troca o código OAuth pelos tokens do Google e os persiste criptografados com AES-256-GCM.")
            .Produces<StatusIntegracaoGoogleDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized);

        group.MapDelete("/google/desconectar", DesconectarGoogleAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("DesconectarGoogleCalendar")
            .WithSummary("Desconecta a conta do Google Calendar removendo os tokens criptografados armazenados.")
            .WithDescription("Remove a integração OAuth do usuário autenticado sem apagar os agendamentos locais.")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }

    private static async Task<IResult> CriarVisitaAsync(
        ClaimsPrincipal user,
        CriarAgendamentoVisitaRequest request,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var veterinarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.CriarVisitaAsync(veterinarioId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/agenda/visitas/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarVisitasAsync(
        ClaimsPrincipal user,
        DateTime? inicioUtc,
        DateTime? fimUtc,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var isVeterinario = user.IsInRole(VetAppRoles.Veterinario);
        var result = await service.ListarVisitasAsync(userId, isVeterinario, inicioUtc, fimUtc, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterVisitaPorIdAsync(
        Guid id,
        ClaimsPrincipal user,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var isVeterinario = user.IsInRole(VetAppRoles.Veterinario);
        var result = await service.ObterVisitaPorIdAsync(userId, isVeterinario, id, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarVisitaAsync(
        Guid id,
        ClaimsPrincipal user,
        AtualizarAgendamentoVisitaRequest request,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var veterinarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.AtualizarVisitaAsync(veterinarioId, id, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarStatusVisitaAsync(
        Guid id,
        ClaimsPrincipal user,
        AtualizarStatusVisitaRequest request,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var isVeterinario = user.IsInRole(VetAppRoles.Veterinario);
        var result = await service.AtualizarStatusVisitaAsync(userId, isVeterinario, id, request.Status, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirVisitaAsync(
        Guid id,
        ClaimsPrincipal user,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var veterinarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.ExcluirVisitaAsync(veterinarioId, id, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ExportarIcsAsync(
        Guid id,
        ClaimsPrincipal user,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var isVeterinario = user.IsInRole(VetAppRoles.Veterinario);
        var result = await service.ExportarIcsAsync(userId, isVeterinario, id, cancellationToken);
        if (result.IsFailure)
        {
            return result.ToHttpResult();
        }

        var bytes = Encoding.UTF8.GetBytes(result.Value.ConteudoIcs);
        return Results.File(bytes, "text/calendar; charset=utf-8", result.Value.NomeArquivo);
    }

    private static async Task<IResult> SincronizarVisitaGoogleAsync(
        Guid id,
        ClaimsPrincipal user,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var veterinarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.SincronizarVisitaGoogleAsync(veterinarioId, id, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterStatusGoogleAsync(
        ClaimsPrincipal user,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var result = await service.ObterStatusGoogleAsync(userId, cancellationToken);
        return result.ToHttpResult();
    }

    private static IResult ConectarGoogleAsync(
        ClaimsPrincipal user,
        IAgendaService service)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var result = service.GerarUrlConexaoGoogle(userId);
        return result.ToHttpResult();
    }

    private static async Task<IResult> CallbackGoogleAsync(
        HttpRequest httpRequest,
        string? code,
        string? state,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ProcessarCallbackGoogleAsync(code ?? string.Empty, state ?? string.Empty, cancellationToken);

        // Quando o callback é aberto por um navegador (redirecionamento OAuth do Google), redireciona de volta para /agenda.
        var acceptHeader = httpRequest.Headers.Accept.ToString();
        var isNavegador = acceptHeader.Contains("text/html", StringComparison.OrdinalIgnoreCase)
            && !acceptHeader.Contains("application/json", StringComparison.OrdinalIgnoreCase);

        if (isNavegador)
        {
            return result.IsSuccess
                ? Results.Redirect("/agenda?google=conectado")
                : Results.Redirect($"/agenda?google=erro&mensagem={Uri.EscapeDataString(result.Error.Message)}");
        }

        return result.ToHttpResult();
    }

    private static async Task<IResult> DesconectarGoogleAsync(
        ClaimsPrincipal user,
        IAgendaService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var result = await service.DesconectarGoogleAsync(userId, cancellationToken);
        return result.ToHttpResult();
    }
}
