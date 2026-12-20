using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using NUnit.Framework;
using VetApp.Modules.Identidade.Configuration;
using VetApp.Modules.Identidade.Services;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários (NUnit) para o serviço de geração de tokens JWT (<see cref="JwtTokenService"/>).
/// </summary>
[TestFixture]
public sealed class JwtTokenServiceNUnitTests
{
    private const string SecretKey = "chave-secreta-de-teste-com-mais-de-32-bytes-utf8";
    private const string Issuer = "VetApp.Api.Tests";
    private const string Audience = "VetApp.Client.Tests";

    private JwtTokenService _service = null!;

    [SetUp]
    public void SetUp()
    {
        var settings = new JwtSettings(
            SecretKey: SecretKey,
            Issuer: Issuer,
            Audience: Audience,
            ExpirationMinutes: 60);

        _service = new JwtTokenService(settings);
    }

    [Test]
    public void GerarToken_DeveAssinarComHmacSha256EConterClaimsObrigatoriasParaProprietario()
    {
        var userId = Guid.NewGuid();
        var dados = new JwtTokenUserData(
            UserId: userId,
            Email: "dono@fazenda.com.br",
            NomeCompleto: "João da Silva",
            Role: VetAppRoles.Proprietario,
            Crmv: null);

        var resultado = _service.GerarToken(dados);

        Assert.That(resultado.AccessToken, Is.Not.Null.And.Not.Empty);
        Assert.That(resultado.ExpiraEmUtc, Is.GreaterThan(DateTimeOffset.UtcNow.AddMinutes(55)));

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var validationParams = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,
            ValidateAudience = true,
            ValidAudience = Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        var principal = handler.ValidateToken(resultado.AccessToken, validationParams, out var validatedToken);
        var jwt = validatedToken as JwtSecurityToken;

        Assert.That(jwt, Is.Not.Null);
        Assert.That(jwt!.Header.Alg, Is.EqualTo(SecurityAlgorithms.HmacSha256));
        Assert.That(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, Is.EqualTo(userId.ToString()));
        Assert.That(principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value, Is.EqualTo("dono@fazenda.com.br"));
        Assert.That(principal.FindFirst("name")?.Value, Is.EqualTo("João da Silva"));
        Assert.That(principal.FindFirst("role")?.Value, Is.EqualTo(VetAppRoles.Proprietario));
        Assert.That(principal.FindFirst(JwtRegisteredClaimNames.Jti)?.Value, Is.Not.Null.And.Not.Empty);
        Assert.That(principal.FindFirst("crmv"), Is.Null);
    }

    [Test]
    public void GerarToken_DeveIncluirClaimCrmv_QuandoUsuarioForVeterinario()
    {
        var userId = Guid.NewGuid();
        var dados = new JwtTokenUserData(
            UserId: userId,
            Email: "dra.maria@clinica.com.br",
            NomeCompleto: "Dra. Maria Oliveira",
            Role: VetAppRoles.Veterinario,
            Crmv: "12345");

        var resultado = _service.GerarToken(dados);

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var jwt = handler.ReadJwtToken(resultado.AccessToken);

        Assert.That(jwt.Claims.FirstOrDefault(c => c.Type == "role")?.Value, Is.EqualTo(VetAppRoles.Veterinario));
        Assert.That(jwt.Claims.FirstOrDefault(c => c.Type == "crmv")?.Value, Is.EqualTo("12345"));
    }
}
