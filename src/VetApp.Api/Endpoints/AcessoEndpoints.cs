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

        group.MapGet("/meus-pacientes/por-propriedade", ListarMeusPacientesPorPropriedadeAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ListarMeusPacientesPorPropriedade")
            .WithSummary("Lista os pacientes autorizados do médico veterinário agrupados por propriedade.")
            .WithDescription("Agrupa animais ativos autorizados por proprietário/propriedade rural (cidade/UF), retornando contadores de animais, pendências sanitárias (vacinas vencidas e próximas) e data do último atendimento clínico.")
            .Produces<IReadOnlyList<PropriedadePacientesDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPatch("/{acessoId:guid}/permissao", AtualizarPermissaoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("AtualizarPermissaoAcesso")
            .WithSummary("Atualiza o nível de permissão (SomenteLeitura ou EdicaoTotal) de um acesso ativo.")
            .WithDescription("Permite ao proprietário promover ou restringir imediatamente o nível de acesso de um médico veterinário.")
            .Produces<AcessoVeterinarioDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapGet("/buscar-veterinario", BuscarVeterinariosAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("BuscarVeterinariosAcesso")
            .WithSummary("Busca médicos veterinários ativos por e-mail ou CRMV/UF.")
            .WithDescription("Permite ao proprietário localizar um médico veterinário para conceder acesso direto sem código temporário.")
            .Produces<IReadOnlyList<VeterinarioBuscaDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapPost("/conceder-direto", ConcederAcessoDiretoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ConcederAcessoDireto")
            .WithSummary("Concede acesso direto a um médico veterinário selecionado.")
            .WithDescription("Cria uma permissão ativa imediata para o veterinário no nível de permissão informado, sem necessidade de código temporário.")
            .Produces<AcessoVeterinarioDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/solicitacoes", CriarSolicitacaoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("CriarSolicitacaoAcesso")
            .WithSummary("Abre uma solicitação rápida de acesso junto a um proprietário via e-mail ou telefone.")
            .WithDescription("Permite que o veterinário solicite acesso a um animal específico ou à propriedade, aguardando aprovação do proprietário.")
            .Produces<SolicitacaoAcessoDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapGet("/solicitacoes/pendentes", ListarSolicitacoesPendentesAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ListarSolicitacoesAcessoPendentes")
            .WithSummary("Lista as solicitações de acesso pendentes recebidas pelo proprietário.")
            .WithDescription("Retorna todas as solicitações abertas por médicos veterinários que aguardam aprovação ou recusa.")
            .Produces<IReadOnlyList<SolicitacaoAcessoDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapPost("/solicitacoes/{id:guid}/aprovar", AprovarSolicitacaoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("AprovarSolicitacaoAcesso")
            .WithSummary("Aprova uma solicitação de acesso pendente e ativa automaticamente as permissões.")
            .WithDescription("Quando a solicitação não especifica animal, o proprietário escolhe quais animais liberar (ou todos) e pode ajustar o nível de permissão.")
            .Produces<IReadOnlyList<AcessoVeterinarioDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/solicitacoes/{id:guid}/recusar", RecusarSolicitacaoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("RecusarSolicitacaoAcesso")
            .WithSummary("Recusa uma solicitação de acesso pendente.")
            .WithDescription("Encerra a solicitação como recusada sem conceder acesso ao médico veterinário.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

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

    private static async Task<IResult> ListarMeusPacientesPorPropriedadeAsync(
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.ListarMeusPacientesPorPropriedadeAsync(usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarPermissaoAsync(
        Guid acessoId,
        [FromBody] AtualizarPermissaoAcessoRequest request,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.AtualizarPermissaoAsync(acessoId, usuario.Value.UserId, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> BuscarVeterinariosAsync(
        [FromQuery] string termo,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var result = await acessoService.BuscarVeterinariosAsync(termo, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ConcederAcessoDiretoAsync(
        [FromBody] ConcederAcessoDiretoRequest request,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.ConcederAcessoDiretoAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/acessos/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> CriarSolicitacaoAsync(
        [FromBody] CriarSolicitacaoAcessoRequest request,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.CriarSolicitacaoAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/acessos/solicitacoes/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarSolicitacoesPendentesAsync(
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.ListarSolicitacoesPendentesAsync(usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AprovarSolicitacaoAsync(
        Guid id,
        [FromBody] AprovarSolicitacaoAcessoRequest request,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.AprovarSolicitacaoAsync(id, usuario.Value.UserId, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> RecusarSolicitacaoAsync(
        Guid id,
        ClaimsPrincipal user,
        IAcessoService acessoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await acessoService.RecusarSolicitacaoAsync(id, usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }
}
