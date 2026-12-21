using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de gestão de animais de grande porte em <c>/api/v1/animais</c>.
/// </summary>
public static class AnimaisEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de animais em <c>/api/v1/animais</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapAnimaisEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/animais")
            .WithTags("Animais");

        group.MapPost("/", CriarAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("CriarAnimal")
            .WithSummary("Cadastra um novo animal para o proprietário autenticado.")
            .WithDescription("Cria um registro ativo no schema animais vinculado ao proprietário autenticado via JWT.")
            .Produces<AnimalDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/veterinario", CriarAnimalPeloVeterinarioAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("CriarAnimalPeloVeterinario")
            .WithSummary("Cadastra um novo animal pelo veterinário vinculado a um proprietário pendente.")
            .WithDescription("Pré-cadastra ou reutiliza um proprietário pendente de ativação, cria o animal e concede acesso clínico automático ao veterinário autor.")
            .Produces<AnimalDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapGet("/proprietarios-pendentes", ListarProprietariosPendentesAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ListarProprietariosPendentes")
            .WithSummary("Lista os proprietários pré-cadastrados (pendentes) pelo veterinário autenticado.")
            .WithDescription("Permite reutilizar proprietários pendentes ao cadastrar múltiplos animais da mesma propriedade.")
            .Produces<IReadOnlyList<ProprietarioPendenteDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPut("/{id:guid}", AtualizarAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("AtualizarAnimal")
            .WithSummary("Atualiza os dados cadastrais de um animal.")
            .WithDescription("Permite ao proprietário dono atualizar os dados do animal, ou ao veterinário autor enquanto o proprietário estiver com cadastro pendente.")
            .Produces<AnimalDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", InativarAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("InativarAnimal")
            .WithSummary("Inativa logicamente (soft delete) um animal.")
            .WithDescription("Marca o animal como inativo. Permitido ao proprietário dono ou ao veterinário autor enquanto o proprietário estiver com cadastro pendente.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/", ListarAnimaisAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ListarAnimais")
            .WithSummary("Lista os animais ativos do proprietário autenticado.")
            .WithDescription("Retorna os animais ativos ordenados por nome, com filtros opcionais por espécie e busca parcial por nome.")
            .Produces<IReadOnlyList<AnimalDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", ObterAnimalPorIdAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterAnimalPorId")
            .WithSummary("Obtém os detalhes de um animal específico.")
            .WithDescription("Acessível pelo proprietário dono do animal ou por um médico veterinário com autorização ativa.")
            .Produces<AnimalDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CriarAnimalAsync(
        [FromBody] CriarAnimalRequest request,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.CriarAnimalAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> CriarAnimalPeloVeterinarioAsync(
        [FromBody] CriarAnimalPeloVeterinarioRequest request,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.CriarAnimalPeloVeterinarioAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarProprietariosPendentesAsync(
        ClaimsPrincipal user,
        IIdentidadeModuleApi identidadeModuleApi,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await identidadeModuleApi.ListarProprietariosPendentesPorVeterinarioAsync(
            usuario.Value.UserId,
            cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarAnimalAsync(
        Guid id,
        [FromBody] AtualizarAnimalRequest request,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.AtualizarAnimalAsync(
            id,
            usuario.Value.UserId,
            request,
            usuario.Value.Role,
            cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> InativarAnimalAsync(
        Guid id,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.InativarAnimalAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarAnimaisAsync(
        [FromQuery] EspecieAnimal? especie,
        [FromQuery] string? busca,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.ListarPorProprietarioAsync(usuario.Value.UserId, especie, busca, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterAnimalPorIdAsync(
        Guid id,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.ObterPorIdAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }
}
