using System.Security.Claims;
using System.Text;
using System.Text.Json;
using VetApp.Shared.Auth;
using VetApp.Shared.Contracts.Identidade;
using Xunit;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários (xUnit) para a decodificação e validação de expiração de payload JWT no cliente.
/// </summary>
public sealed class JwtPayloadParserXUnitTests
{
    [Fact]
    public void TryParseClaims_DeveExtrairClaimsPrincipaisERole_QuandoTokenValidoENaoExpirado()
    {
        var agora = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var exp = agora.AddMinutes(60).ToUnixTimeSeconds();
        var userId = Guid.NewGuid().ToString();

        var token = CriarJwtFalso(new Dictionary<string, object>
        {
            ["sub"] = userId,
            ["email"] = "vet@vetapp.com.br",
            ["name"] = "Dra. Ana Vet",
            ["role"] = VetAppRoles.Veterinario,
            ["crmv"] = "12345",
            ["jti"] = Guid.NewGuid().ToString(),
            ["exp"] = exp
        });

        var sucesso = JwtPayloadParser.TryParseClaims(token, agora, out var claims);

        Assert.True(sucesso);
        Assert.Contains(claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == userId);
        Assert.Contains(claims, c => c.Type == ClaimTypes.Email && c.Value == "vet@vetapp.com.br");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Name && c.Value == "Dra. Ana Vet");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == VetAppRoles.Veterinario);
        Assert.Contains(claims, c => c.Type == "crmv" && c.Value == "12345");
    }

    [Fact]
    public void TryParseClaims_DeveRetornarFalso_QuandoTokenExpirado()
    {
        var agora = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var expPassado = agora.AddMinutes(-1).ToUnixTimeSeconds();

        var token = CriarJwtFalso(new Dictionary<string, object>
        {
            ["sub"] = Guid.NewGuid().ToString(),
            ["role"] = VetAppRoles.Proprietario,
            ["exp"] = expPassado
        });

        var sucesso = JwtPayloadParser.TryParseClaims(token, agora, out var claims);

        Assert.False(sucesso);
        Assert.Empty(claims);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("token-invalido-sem-pontos")]
    [InlineData("header.payload-nao-base64.signature")]
    public void TryParseClaims_DeveRetornarFalso_QuandoTokenMalformado(string? token)
    {
        var sucesso = JwtPayloadParser.TryParseClaims(token, DateTimeOffset.UtcNow, out var claims);

        Assert.False(sucesso);
        Assert.Empty(claims);
    }

    private static string CriarJwtFalso(Dictionary<string, object> payload)
    {
        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payloadJson = JsonSerializer.Serialize(payload);
        return $"{Base64UrlEncode(headerJson)}.{Base64UrlEncode(payloadJson)}.assinatura-ficticia";
    }

    private static string Base64UrlEncode(string input) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(input))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
