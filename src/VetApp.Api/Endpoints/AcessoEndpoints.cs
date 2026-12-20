using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Acesso.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de controle de acesso e permissões Proprietário ↔ Veterinário em <c>/api/v1/acessos</c>.
/// </summary>
public static class AcessoEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de convites e permissões de acesso em <c>/api/v1/acessos</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapAcessoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/acessos")
            .WithTags("Acessos");

        group.MapPost("/convites", GerarConviteAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("GerarConviteAcesso")
            .WithSummary("Gera um código de acesso temporário (24h) para um animal do proprietário.")
            .WithDescription("Cria um código alfanumérico único de 8 caracteres em maiúsculo para compartilhamento com um médico veterinário.")
            .Produces<ConviteAcessoDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPost("/resgatar", ResgatarConviteAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ResgatarConviteAcesso")
            .WithSummary("Resgata um código de acesso para vincular o animal ao médico veterinário.")
            .WithDescription("Valida existência, expiração (24h) e uso único do código, criando uma permissão ativa de acesso para o veterinário autenticado.")
            .Produces<AcessoVeterinarioDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapDelete("/{acessoId:guid}", RevogarAcessoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("RevogarAcessoVeterinario")
            .WithSummary("Revoga imediatamente a permissão de acesso de um médico veterinário.")
            .WithDescription("Desativa a permissão (Ativo = false) registrando DataRevogacaoUtc e bloqueando imediatamente novas leituras e escritas.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/animal/{animalId:guid}", ListarAcessosPorAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ListarAcessosPorAnimal")
            .WithSummary("Lista os médicos veterinários com acesso ativo ou revogado para um animal.")
            .WithDescription("Retorna o histórico completo de permissões do animal ordenado por status ativo e data de concessão decrescente.")
            .Produces<IReadOnlyList<AcessoVeterinarioDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/meus-pacientes", ListarMeusPacientesAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ListarMeusPacientes")
            .WithSummary("Lista os animais ativos para os quais o médico veterinário possui acesso vigente.")
            .WithDescription("Retorna apenas animais ativos explicitamente autorizados pelos respectivos proprietários.")
            .Produces<IReadOnlyList<PacienteAutorizadoDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        return app;
    }

    private static async Task<IResult> GerarConviteAsync(
        [FromBody] GerarConviteAcessoRequest request,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.GerarConviteAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/acessos/convites/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ResgatarConviteAsync(
        [FromBody] ResgatarConviteAcessoRequest request,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.ResgatarConviteAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/acessos/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> RevogarAcessoAsync(
        Guid acessoId,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.RevogarAcessoAsync(acessoId, usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarAcessosPorAnimalAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.ListarAcessosPorAnimalAsync(animalId, usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarMeusPacientesAsync(
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.ListarMeusPacientesAsync(usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }
}
