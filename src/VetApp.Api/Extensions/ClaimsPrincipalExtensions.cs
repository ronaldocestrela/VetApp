using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using VetApp.Shared.Results;

namespace VetApp.Api.Extensions;

/// <summary>
/// Métodos auxiliares para extração segura de identidade e perfil a partir do <see cref="ClaimsPrincipal"/> JWT.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Extrai o identificador único (<c>sub</c> ou <c>NameIdentifier</c>) e a role principal do usuário autenticado.
    /// </summary>
    /// <param name="user">Principal autenticado da requisição HTTP.</param>
    /// <returns><see cref="Result{T}"/> com a tupla <c>(UserId, Role)</c> ou <see cref="ErrorType.Unauthorized"/>.</returns>
    public static Result<(Guid UserId, string Role)> ExtrairUsuarioAutenticado(this ClaimsPrincipal user)
    {
        var subject = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(subject, out var userId))
        {
            return Result.Failure<(Guid, string)>(
                Error.Unauthorized("Identidade.TokenInvalido", "Não foi possível identificar o usuário a partir do token JWT."));
        }

        var role = user.FindFirstValue("role")
            ?? user.FindFirstValue(ClaimTypes.Role)
            ?? string.Empty;

        return Result.Success((userId, role));
    }

    /// <summary>
    /// Tenta extrair o identificador único (<c>sub</c> ou <c>NameIdentifier</c>) do usuário autenticado.
    /// </summary>
    /// <param name="user">Principal autenticado da requisição HTTP.</param>
    /// <param name="userId">Identificador extraído quando a operação for bem-sucedida.</param>
    /// <returns><see langword="true"/> quando o identificador GUID é válido; caso contrário, <see langword="false"/>.</returns>
    public static bool TryObterUsuarioId(this ClaimsPrincipal user, out Guid userId)
    {
        var subject = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(subject, out userId);
    }
}
