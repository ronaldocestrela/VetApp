using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using VetApp.Modules.Identidade.Configuration;

namespace VetApp.Modules.Identidade.Services;

/// <summary>
/// Implementação padrão de <see cref="IJwtTokenService"/> utilizando assinatura simétrica <c>HmacSha256</c>.
/// </summary>
public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _settings;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="JwtTokenService"/>.
    /// </summary>
    /// <param name="settings">Configurações JWT carregadas exclusivamente do ambiente (<c>.env</c>).</param>
    public JwtTokenService(JwtSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <inheritdoc />
    public JwtTokenResult GerarToken(JwtTokenUserData userData)
    {
        ArgumentNullException.ThrowIfNull(userData);

        var agora = DateTimeOffset.UtcNow;
        var expiraEm = agora.AddMinutes(_settings.ExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userData.UserId.ToString()),
            new(JwtRegisteredClaimNames.Email, userData.Email),
            new("name", userData.NomeCompleto),
            new("role", userData.Role),
            new("plan_status", userData.StatusPlano.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (userData.DataFimTrialUtc.HasValue)
        {
            var trialFimUtc = DateTime.SpecifyKind(userData.DataFimTrialUtc.Value, DateTimeKind.Utc);
            claims.Add(new Claim("trial_ends_at", trialFimUtc.ToString("O")));
        }

        if (!string.IsNullOrWhiteSpace(userData.Crmv))
        {
            claims.Add(new Claim("crmv", userData.Crmv));
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SecretKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var descriptor = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: agora.UtcDateTime,
            expires: expiraEm.UtcDateTime,
            signingCredentials: credentials);

        var token = new JwtSecurityTokenHandler().WriteToken(descriptor);
        return new JwtTokenResult(token, expiraEm);
    }
}
