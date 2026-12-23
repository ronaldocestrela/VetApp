using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.AtendimentoClinico.Services;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de emissão, consulta, geração de PDF e verificação pública de documentos clínicos em <c>/api/v1/documentos-clinicos</c>.
/// </summary>
public static class DocumentoClinicoEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de documentos clínicos (Receitas, Laudos e Atestados) em <c>/api/v1/documentos-clinicos</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapDocumentoClinicoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/documentos-clinicos")
            .WithTags("Documentos Clínicos");

        group.MapPost("/", EmitirAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("EmitirDocumentoClinico")
            .WithSummary("Emite uma nova receita, laudo ou atestado clínico veterinário.")
            .WithDescription("Exclusivo para médicos veterinários com permissão de edição total sobre o animal.")
            .Produces<DocumentoClinicoDetalheDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/animal/{animalId:guid}", ListarPorAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ListarDocumentosClinicosPorAnimal")
            .WithSummary("Lista receitas, laudos e atestados emitidos para um animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou veterinário com acesso ativo.")
            .Produces<IReadOnlyList<DocumentoClinicoResumoDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}", ObterPorIdAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterDocumentoClinicoPorId")
            .WithSummary("Obtém os detalhes estruturados de um documento clínico.")
            .WithDescription("Retorna os metadados e o conteúdo estruturado completo da receita, laudo ou atestado clínico para o proprietário do animal ou veterinário autorizado.")
            .Produces<DocumentoClinicoDetalheDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/pdf", GerarPdfAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("GerarPdfDocumentoClinico")
            .WithSummary("Gera o PDF oficial de uma receita, laudo ou atestado clínico com rubrica e QR Code.")
            .WithDescription("Retorna application/pdf contendo cabeçalho institucional, rubrica do veterinário, bloco CRMV/UF + data/hora UTC e QR Code de verificação.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/verificar/{codigo}", VerificarPorCodigoAsync)
            .AllowAnonymous()
            .WithName("VerificarDocumentoClinicoPorCodigo")
            .WithSummary("Confirma publicamente a autenticidade de um documento clínico pelo código de verificação.")
            .WithDescription("Endpoint público somente-leitura que retorna apenas metadados não sensíveis (tipo, data/hora UTC, veterinário/CRMV e nome/espécie do animal).")
            .Produces<VerificacaoDocumentoPublicoDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> EmitirAsync(
        [FromBody] EmitirDocumentoClinicoRequest request,
        ClaimsPrincipal user,
        IDocumentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.EmitirAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/documentos-clinicos/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarPorAnimalAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IDocumentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.ListarPorAnimalAsync(animalId, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterPorIdAsync(
        Guid id,
        ClaimsPrincipal user,
        IDocumentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.ObterPorIdAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> GerarPdfAsync(
        Guid id,
        ClaimsPrincipal user,
        IDocumentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await service.GerarPdfAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.IsSuccess
            ? Results.File(result.Value.Conteudo, result.Value.ContentType, result.Value.NomeArquivo)
            : result.ToHttpResult();
    }

    private static async Task<IResult> VerificarPorCodigoAsync(
        string codigo,
        IDocumentoClinicoService service,
        CancellationToken cancellationToken)
    {
        var result = await service.VerificarPorCodigoAsync(codigo, cancellationToken);
        return result.ToHttpResult();
    }
}
