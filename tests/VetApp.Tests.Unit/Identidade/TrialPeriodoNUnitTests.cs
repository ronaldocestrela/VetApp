using System.IdentityModel.Tokens.Jwt;
using NUnit.Framework;
using VetApp.Modules.Identidade.Configuration;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Modules.Identidade.Services;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários em NUnit para o ciclo de vida do período de teste gratuito de 14 dias e emissão de claims JWT.
/// </summary>
[TestFixture]
public sealed class TrialPeriodoNUnitTests
{
    /// <summary>
    /// Garante que um usuário recém-criado possui exatamente 14 dias de trial e transita para <see cref="StatusPlano.Expirado"/> após o 14º dia.
    /// </summary>
    [Test]
    public void ApplicationUser_Trial14Dias_DeveCalcularDiasRestantesEExpirarApos14Dias()
    {
        var inicio = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var user = new ApplicationUser
        {
            StatusPlano = StatusPlano.Trial,
            DataInicioTrialUtc = inicio,
            DataFimTrialUtc = inicio.AddDays(14)
        };

        Assert.That(user.ObterStatusPlanoEfetivo(inicio), Is.EqualTo(StatusPlano.Trial));
        Assert.That(user.ObterDiasRestantesTrial(inicio), Is.EqualTo(14));

        Assert.That(user.ObterStatusPlanoEfetivo(inicio.AddDays(11)), Is.EqualTo(StatusPlano.Trial));
        Assert.That(user.ObterDiasRestantesTrial(inicio.AddDays(11)), Is.EqualTo(3));

        var apos14Dias = inicio.AddDays(14).AddSeconds(1);
        Assert.That(user.ObterStatusPlanoEfetivo(apos14Dias), Is.EqualTo(StatusPlano.Expirado));
        Assert.That(user.ObterDiasRestantesTrial(apos14Dias), Is.EqualTo(0));
    }

    /// <summary>
    /// Garante que um usuário com <see cref="StatusPlano.Ativo"/> nunca expira mesmo após a data de fim do trial.
    /// </summary>
    [Test]
    public void ApplicationUser_PlanoAtivo_DevePermanecerAtivoAposDataFimTrial()
    {
        var inicio = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var user = new ApplicationUser
        {
            StatusPlano = StatusPlano.Ativo,
            DataInicioTrialUtc = inicio,
            DataFimTrialUtc = inicio.AddDays(14)
        };

        Assert.That(user.ObterStatusPlanoEfetivo(inicio.AddDays(60)), Is.EqualTo(StatusPlano.Ativo));
        Assert.That(user.ObterDiasRestantesTrial(inicio.AddDays(60)), Is.EqualTo(0));
    }

    /// <summary>
    /// Garante que o token JWT inclui as claims <c>plan_status</c> e <c>trial_ends_at</c>.
    /// </summary>
    [Test]
    public void JwtTokenService_DeveIncluirClaimsPlanStatusETrialEndsAt()
    {
        var settings = new JwtSettings(
            SecretKey: "chave-secreta-teste-jwt-trial-32bytes-minimo",
            Issuer: "VetApp.Tests",
            Audience: "VetApp.Client",
            ExpirationMinutes: 60);

        var service = new JwtTokenService(settings);
        var fimTrial = new DateTime(2027, 1, 6, 15, 0, 0, DateTimeKind.Utc);

        var tokenResult = service.GerarToken(new JwtTokenUserData(
            UserId: Guid.NewGuid(),
            Email: "trial@vetporte.com.br",
            NomeCompleto: "Produtor Trial",
            Role: VetAppRoles.Proprietario,
            StatusPlano: StatusPlano.Trial,
            DataFimTrialUtc: fimTrial));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokenResult.AccessToken);
        Assert.That(jwt.Claims.FirstOrDefault(c => c.Type == "plan_status")?.Value, Is.EqualTo("Trial"));
        Assert.That(jwt.Claims.FirstOrDefault(c => c.Type == "trial_ends_at")?.Value, Does.StartWith("2027-01-06T15:00:00"));
    }
}
