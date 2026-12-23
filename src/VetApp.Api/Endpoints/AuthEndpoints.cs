using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Identidade.Services;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de autenticação, registro de perfis e consulta de sessão em <c>/api/v1/auth</c>.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de autenticação em <c>/api/v1/auth</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/auth")
            .WithTags("Autenticação");

        group.MapPost("/registrar-proprietario", RegistrarProprietarioAsync)
            .AllowAnonymous()
            .WithName("RegistrarProprietario")
            .WithSummary("Registra um novo usuário com perfil de proprietário.")
            .WithDescription("Cria a conta no ASP.NET Core Identity, atribui a role Proprietario, persiste o ProprietarioPerfil e retorna um token JWT.")
            .Produces<AuthResponseDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/registrar-veterinario", RegistrarVeterinarioAsync)
            .AllowAnonymous()
            .WithName("RegistrarVeterinario")
            .WithSummary("Registra um novo usuário com perfil de médico veterinário.")
            .WithDescription("Valida o formato e a unicidade composta (CRMV + UF), cria a conta, atribui a role Veterinario, persiste o VeterinarioPerfil e retorna um token JWT.")
            .Produces<AuthResponseDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("Autentica um usuário cadastrado via e-mail e senha.")
            .WithDescription("Valida as credenciais informadas e retorna um token JWT Bearer junto aos dados básicos do perfil.")
            .Produces<AuthResponseDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized);

        group.MapGet("/me", ObterPerfilAtualAsync)
            .RequireAuthorization()
            .WithName("ObterPerfilAtual")
            .WithSummary("Retorna o perfil completo do usuário autenticado.")
            .WithDescription("Requer um token JWT Bearer válido e retorna os dados básicos da conta junto ao perfil complementar (Proprietário ou Veterinário).")
            .Produces<UsuarioMeDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPut("/veterinario/assinatura", SalvarAssinaturaVeterinarioAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .DisableAntiforgery()
            .WithName("SalvarAssinaturaVeterinario")
            .WithSummary("Cadastra ou substitui a assinatura visual (rubrica PNG) do médico veterinário.")
            .WithDescription("Recebe um arquivo PNG (multipart/form-data, até 2 MB) e armazena no MinIO/S3 para uso em receitas, laudos, atestados e fichas clínicas em PDF.")
            .Produces<VeterinarioAssinaturaStatusDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapGet("/veterinario/assinatura", ObterAssinaturaVeterinarioAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ObterAssinaturaVeterinario")
            .WithSummary("Retorna a imagem PNG da assinatura visual cadastrada do médico veterinário.")
            .WithDescription("Proxy autenticado para pré-visualização segura da rubrica no PWA sem expor o servidor MinIO publicamente.")
            .Produces(StatusCodes.Status200OK, contentType: "image/png")
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/veterinario/assinatura", RemoverAssinaturaVeterinarioAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("RemoverAssinaturaVeterinario")
            .WithSummary("Remove a assinatura visual (rubrica) cadastrada do médico veterinário.")
            .WithDescription("Exclui a imagem PNG do MinIO/S3 e limpa a referência no perfil do veterinário.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPut("/veterinario/pix", AtualizarDadosPixVeterinarioAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("AtualizarDadosPixVeterinario")
            .WithSummary("Cadastra ou atualiza os dados Pix (chave, beneficiário e cidade) do médico veterinário.")
            .WithDescription("Os dados Pix são utilizados para exibir chave, Pix Copia e Cola e QR Code na seção de Resumo Financeiro da Visita do PDF.")
            .Produces<VeterinarioPerfilDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        return app;
    }

    private static async Task<IResult> RegistrarProprietarioAsync(
        [FromBody] RegistrarProprietarioRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.RegistrarProprietarioAsync(request, cancellationToken);
        return result.ToCreatedHttpResult("/api/v1/auth/me");
    }

    private static async Task<IResult> RegistrarVeterinarioAsync(
        [FromBody] RegistrarVeterinarioRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.RegistrarVeterinarioAsync(request, cancellationToken);
        return result.ToCreatedHttpResult("/api/v1/auth/me");
    }

    private static async Task<IResult> LoginAsync(
        [FromBody] LoginRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterPerfilAtualAsync(
        ClaimsPrincipal user,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var subject = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(subject, out var userId))
        {
            return Result.Failure<UsuarioMeDto>(
                Error.Unauthorized("Identidade.TokenInvalido", "Não foi possível identificar o usuário a partir do token JWT."))
                .ToHttpResult();
        }

        var result = await authService.ObterPerfilAtualAsync(userId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> SalvarAssinaturaVeterinarioAsync(
        IFormFile? arquivo,
        ClaimsPrincipal user,
        IVeterinarioAssinaturaService assinaturaService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        if (arquivo is null || arquivo.Length == 0)
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(
                Error.Validation("Identidade.AssinaturaObrigatoria", "Envie o arquivo PNG no campo 'arquivo'."))
                .ToHttpResult();
        }

        await using var memoryStream = new MemoryStream();
        await arquivo.CopyToAsync(memoryStream, cancellationToken);

        var result = await assinaturaService.SalvarAssinaturaAsync(
            usuario.Value.UserId,
            memoryStream.ToArray(),
            arquivo.ContentType ?? string.Empty,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterAssinaturaVeterinarioAsync(
        ClaimsPrincipal user,
        IVeterinarioAssinaturaService assinaturaService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await assinaturaService.ObterAssinaturaAsync(usuario.Value.UserId, cancellationToken);
        return result.IsSuccess
            ? Results.File(result.Value.Conteudo, result.Value.ContentType)
            : result.ToHttpResult();
    }

    private static async Task<IResult> RemoverAssinaturaVeterinarioAsync(
        ClaimsPrincipal user,
        IVeterinarioAssinaturaService assinaturaService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await assinaturaService.RemoverAssinaturaAsync(usuario.Value.UserId, cancellationToken);
        return result.IsSuccess
            ? Results.NoContent()
            : result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarDadosPixVeterinarioAsync(
        ClaimsPrincipal user,
        AtualizarDadosPixVeterinarioRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await authService.AtualizarDadosPixVeterinarioAsync(
            usuario.Value.UserId,
            request,
            cancellationToken);

        return result.ToHttpResult();
    }
}
