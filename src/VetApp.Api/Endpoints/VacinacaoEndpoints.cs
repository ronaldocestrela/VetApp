using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Vacinacao.Services;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints do cartão de vacinação e vermifugação em <c>/api/v1/animais/{animalId}/vacinas</c>.
/// </summary>
public static class VacinacaoEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de vacinação e vermifugação em <c>/api/v1/animais/{animalId:guid}/vacinas</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapVacinacaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/animais/{animalId:guid}/vacinas")
            .WithTags("Vacinação")
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        group.MapPost("/", RegistrarVacinaAsync)
            .WithName("RegistrarVacina")
            .WithSummary("Registra uma aplicação de vacina ou vermífugo para o animal.")
            .WithDescription("Valida acesso ao animal (proprietário dono ou veterinário autorizado) e persiste o registro sanitário.")
            .Produces<RegistroVacinaDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/", ListarVacinasAsync)
            .WithName("ListarVacinas")
            .WithSummary("Lista o cartão de vacinação e vermifugação do animal.")
            .WithDescription("Retorna o histórico ordenado por DataAplicacao decrescente com flags calculadas Vencida e ProximaDoVencimento.")
            .Produces<IReadOnlyList<RegistroVacinaDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}", AtualizarVacinaAsync)
            .WithName("AtualizarVacina")
            .WithSummary("Atualiza um registro existente de vacina ou vermífugo.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do lançamento sanitário.")
            .Produces<RegistroVacinaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", ExcluirVacinaAsync)
            .WithName("ExcluirVacina")
            .WithSummary("Remove um registro de vacina ou vermífugo do cartão do animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do lançamento sanitário.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> RegistrarVacinaAsync(
        Guid animalId,
        [FromBody] CriarRegistroVacinaRequest request,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.RegistrarAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{animalId}/vacinas/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarVacinasAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ListarPorAnimalAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarVacinaAsync(
        Guid animalId,
        Guid id,
        [FromBody] AtualizarRegistroVacinaRequest request,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.AtualizarAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirVacinaAsync(
        Guid animalId,
        Guid id,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ExcluirAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }
}
