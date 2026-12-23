using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Reproducao.Services;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Reproducao;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints do módulo de ciclo reprodutivo em <c>/api/v1/reproducao</c>.
/// </summary>
public static class ReproducaoEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de reprodução em <c>/api/v1/reproducao</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapReproducaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/reproducao")
            .WithTags("Reproducao")
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        group.MapPost("/eventos", RegistrarEventoAsync)
            .WithName("RegistrarEventoReprodutivo")
            .WithSummary("Registra um evento do ciclo reprodutivo (Cobertura, IA, Diagnóstico, Parto ou Aborto).")
            .WithDescription("Calcula automaticamente a previsão de parto conforme a espécie em coberturas/IA e vincula a filiação da cria ao registrar parto.")
            .Produces<EventoReprodutivoDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/animal/{animalId:guid}", ListarEventosPorAnimalAsync)
            .WithName("ListarEventosReprodutivosAnimal")
            .WithSummary("Lista a linha do tempo reprodutiva de uma fêmea autorizada.")
            .WithDescription("Retorna os eventos reprodutivos da fêmea ordenados por data decrescente para o proprietário dono ou veterinário autorizado.")
            .Produces<IReadOnlyList<EventoReprodutivoDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/eventos/{eventoId:guid}", ExcluirEventoAsync)
            .WithName("ExcluirEventoReprodutivo")
            .WithSummary("Remove um evento reprodutivo mediante permissão de escrita sobre a fêmea.")
            .WithDescription("Exclui um evento do histórico reprodutivo quando solicitado pelo proprietário ou veterinário com permissão de edição total.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/partos-previstos", ListarPartosPrevistosAsync)
            .WithName("ListarPartosPrevistos")
            .WithSummary("Lista a agenda de partos previstos ativos para o rebanho do proprietário ou pacientes do veterinário.")
            .WithDescription("Retorna gestações ativas ainda não encerradas por parto, aborto ou diagnóstico negativo, com filtro opcional de horizonte em dias.")
            .Produces<IReadOnlyList<PartoPrevistoDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> RegistrarEventoAsync(
        [FromBody] CriarEventoReprodutivoRequest request,
        ClaimsPrincipal user,
        IReproducaoService reproducaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await reproducaoService.RegistrarEventoAsync(
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/reproducao/animal/{result.Value.AnimalFemeaId}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarEventosPorAnimalAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IReproducaoService reproducaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await reproducaoService.ListarEventosPorAnimalAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirEventoAsync(
        Guid eventoId,
        ClaimsPrincipal user,
        IReproducaoService reproducaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await reproducaoService.ExcluirEventoAsync(
            eventoId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarPartosPrevistosAsync(
        [FromQuery] int? dias,
        ClaimsPrincipal user,
        IReproducaoService reproducaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await reproducaoService.ListarPartosPrevistosAsync(
            usuario.Value.UserId,
            usuario.Value.Role,
            dias,
            cancellationToken);

        return result.ToHttpResult();
    }
}
