using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.AtendimentoClinico.Services;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints do módulo de Atendimento Clínico em <c>/api/v1/atendimentos</c>.
/// </summary>
public static class AtendimentoClinicoEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de fichas clínicas de grandes animais em <c>/api/v1/atendimentos</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapAtendimentoClinicoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/atendimentos")
            .WithTags("Atendimento Clínico");

        group.MapPost("/", CriarAtendimentoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("CriarAtendimentoClinico")
            .WithSummary("Registra uma nova Ficha de Atendimento Clínico de Grandes Animais.")
            .WithDescription("Exclusivo para médicos veterinários com permissão ativa concedida pelo proprietário do animal.")
            .Produces<AtendimentoClinicoDetalheDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/animal/{animalId:guid}", ListarPorAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ListarAtendimentosPorAnimal")
            .WithSummary("Lista o histórico cronológico de atendimentos clínicos de um animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou a médico veterinário com acesso ativo. Ordenado do mais recente ao mais antigo.")
            .Produces<IReadOnlyList<AtendimentoClinicoResumoDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}", ObterPorIdAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterAtendimentoClinicoPorId")
            .WithSummary("Obtém os detalhes completos de uma ficha de atendimento clínico.")
            .WithDescription("Inclui anamnese, avaliação geral, funções vitais, exames físicos por sistemas avaliados e conclusão/prescrição.")
            .Produces<AtendimentoClinicoDetalheDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/pdf", GerarPdfAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("GerarPdfAtendimentoClinico")
            .WithSummary("Exporta a ficha de atendimento clínico em formato PDF.")
            .WithDescription("Gera documento application/pdf contendo cabeçalho do animal/proprietário, anamnese, avaliação geral, funções vitais, exames por sistema preenchidos, suspeita clínica, prognóstico, prescrição e assinatura/CRMV do veterinário.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CriarAtendimentoAsync(
        [FromBody] CriarAtendimentoClinicoRequest request,
        ClaimsPrincipal user,
        IAtendimentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.CriarAsync(usuario.Value.UserId, request, cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/atendimentos/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarPorAnimalAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IAtendimentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.ListarPorAnimalAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterPorIdAsync(
        Guid id,
        ClaimsPrincipal user,
        IAtendimentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.ObterPorIdAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> GerarPdfAsync(
        Guid id,
        ClaimsPrincipal user,
        IAtendimentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.GerarPdfAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.IsSuccess
            ? Results.File(result.Value.Conteudo, result.Value.ContentType, result.Value.NomeArquivo)
            : result.ToHttpResult();
    }
}
