using System.IdentityModel.Tokens.Jwt;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using VetApp.Modules.Identidade.Configuration;
using VetApp.Modules.Identidade.Contracts;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Modules.Identidade.Services;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários em NUnit para o ciclo de vida do período de teste gratuito de 14 dias,
/// persistência da transição para <see cref="StatusPlano.Expirado"/> e emissão de claims JWT.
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

        // 1 segundo antes do encerramento ainda está em trial com 1 dia restante (arredondamento teto).
        var umSegundoAntes = inicio.AddDays(14).AddSeconds(-1);
        Assert.That(user.ObterStatusPlanoEfetivo(umSegundoAntes), Is.EqualTo(StatusPlano.Trial));
        Assert.That(user.ObterDiasRestantesTrial(umSegundoAntes), Is.EqualTo(1));

        // No instante exato de término ainda não ultrapassou DataFimTrialUtc, mas restam 0 dias.
        Assert.That(user.ObterStatusPlanoEfetivo(inicio.AddDays(14)), Is.EqualTo(StatusPlano.Trial));
        Assert.That(user.ObterDiasRestantesTrial(inicio.AddDays(14)), Is.EqualTo(0));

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
    /// Garante que o token JWT inclui as claims <c>plan_status</c> e <c>trial_ends_at</c> para qualquer <see cref="StatusPlano"/>.
    /// </summary>
    [TestCase(StatusPlano.Trial, "Trial")]
    [TestCase(StatusPlano.Ativo, "Ativo")]
    [TestCase(StatusPlano.Expirado, "Expirado")]
    public void JwtTokenService_DeveIncluirClaimsPlanStatusETrialEndsAt(StatusPlano statusPlano, string valorEsperado)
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
            StatusPlano: statusPlano,
            DataFimTrialUtc: fimTrial));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokenResult.AccessToken);
        Assert.That(jwt.Claims.FirstOrDefault(c => c.Type == "plan_status")?.Value, Is.EqualTo(valorEsperado));
        Assert.That(jwt.Claims.FirstOrDefault(c => c.Type == "trial_ends_at")?.Value, Does.StartWith("2027-01-06T15:00:00"));
    }

    /// <summary>
    /// Garante que <see cref="IdentidadeModuleApi.ObterStatusPlanoEfetivoAsync"/> persiste a transição
    /// <see cref="StatusPlano.Trial"/> → <see cref="StatusPlano.Expirado"/> no banco de dados após o 14º dia.
    /// </summary>
    [Test]
    public async Task IdentidadeModuleApi_QuandoTrialVencido_DevePersistirStatusExpiradoNoBanco()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VetAppIdentityDbContext>()
            .UseSqlite(connection)
            .Options;

        var inicio = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();

        await using (var setupDb = new VetAppIdentityDbContext(options))
        {
            await setupDb.Database.EnsureCreatedAsync();
            setupDb.Users.Add(new ApplicationUser
            {
                Id = userId,
                UserName = "expira@vetporte.com.br",
                NormalizedUserName = "EXPIRA@VETPORTE.COM.BR",
                Email = "expira@vetporte.com.br",
                NormalizedEmail = "EXPIRA@VETPORTE.COM.BR",
                NomeCompleto = "Usuário Expirado",
                Telefone = "62999990000",
                TelefoneNormalizado = "62999990000",
                TipoPerfil = TipoPerfilUsuario.Proprietario,
                StatusPlano = StatusPlano.Trial,
                DataInicioTrialUtc = inicio,
                DataFimTrialUtc = inicio.AddDays(14)
            });
            await setupDb.SaveChangesAsync();
        }

        var fakeTime = new FixedTimeProvider(new DateTimeOffset(inicio.AddDays(15), TimeSpan.Zero));
        await using (var db = new VetAppIdentityDbContext(options))
        {
            var api = new IdentidadeModuleApi(db, userManager: null!, roleManager: null!, timeProvider: fakeTime);
            var result = await api.ObterStatusPlanoEfetivoAsync(userId);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.EqualTo(StatusPlano.Expirado));
        }

        await using (var verifyDb = new VetAppIdentityDbContext(options))
        {
            var persisted = await verifyDb.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
            Assert.That(persisted.StatusPlano, Is.EqualTo(StatusPlano.Expirado));
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
