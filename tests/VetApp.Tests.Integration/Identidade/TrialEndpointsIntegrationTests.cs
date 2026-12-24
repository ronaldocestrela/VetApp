using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetApp.Modules.Identidade.Data;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;
using Xunit;

namespace VetApp.Tests.Integration.Identidade;

/// <summary>
/// Testes de integração ponta a ponta para o período de teste gratuito de 14 dias e bloqueio gracioso via <c>402 Payment Required</c>.
/// </summary>
public sealed class TrialEndpointsIntegrationTests
{
    /// <summary>
    /// Valida que novos usuários recebem 14 dias de trial, que escritas são bloqueadas com <c>402 Payment Required</c>
    /// e <c>TRIAL_EXPIRED</c> após a expiração enquanto leituras (<c>GET</c>) seguem liberadas, que o status <c>Expirado</c>
    /// é persistido no banco de dados e que <c>StatusPlano.Ativo</c> libera escrita.
    /// </summary>
    [Fact]
    public async Task Trial14Dias_QuandoExpirado_DeveBloquearEscritaCom402EManterLeituraLiberada()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Registrar novo proprietário -> 14 dias de trial
        var regResp = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Usuário Trial",
            Email = "trial.user@vetporte.com.br",
            Telefone = "62977770001",
            Senha = "Password123"
        });
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var auth = await regResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.Equal(StatusPlano.Trial, auth!.Usuario.StatusPlano);
        Assert.Equal(14, auth.Usuario.DiasRestantesTrial);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var meAtivo = await client.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me");
        Assert.Equal(StatusPlano.Trial, meAtivo!.StatusPlano);
        Assert.Equal(14, meAtivo.DiasRestantesTrial);

        // 2. Simular expiração do período de 14 dias no banco
        using (var scope = factory.Services.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>();
            var user = await identityDb.Users.FirstAsync(u => u.Id == auth.Usuario.Id);
            user.DataInicioTrialUtc = DateTime.UtcNow.AddDays(-20);
            user.DataFimTrialUtc = DateTime.UtcNow.AddDays(-6);
            await identityDb.SaveChangesAsync();
        }

        // 3. Leitura (GET) continua funcionando normalmente
        var meExpirado = await client.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me");
        Assert.Equal(StatusPlano.Expirado, meExpirado!.StatusPlano);
        Assert.Equal(0, meExpirado.DiasRestantesTrial);

        var getAnimais = await client.GetAsync("/api/v1/animais");
        Assert.Equal(HttpStatusCode.OK, getAnimais.StatusCode);

        // 4. Escrita (POST) é bloqueada com HTTP 402 Payment Required e errorCode = TRIAL_EXPIRED
        var postAnimalBloqueado = await client.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Cavalo Bloqueado",
            Especie: EspecieAnimal.Equino,
            Raca: null,
            IdadeMeses: null,
            TamanhoCm: null,
            PesoKg: null,
            Alimentacao: null,
            AmbienteVive: null));
        Assert.Equal(HttpStatusCode.PaymentRequired, postAnimalBloqueado.StatusCode);
        var bodyTexto = await postAnimalBloqueado.Content.ReadAsStringAsync();
        using var jsonDoc = JsonDocument.Parse(bodyTexto);
        Assert.Equal("TRIAL_EXPIRED", jsonDoc.RootElement.GetProperty("errorCode").GetString());

        // 4.1. Confirmar que StatusPlano foi persistido como Expirado no banco
        using (var scope = factory.Services.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>();
            var user = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == auth.Usuario.Id);
            Assert.Equal(StatusPlano.Expirado, user.StatusPlano);
        }

        // 4.2. Novo login após expiração deve retornar StatusPlano.Expirado e claim plan_status = Expirado
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = "trial.user@vetporte.com.br",
            Senha = "Password123"
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginDto = await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.Equal(StatusPlano.Expirado, loginDto!.Usuario.StatusPlano);
        Assert.Equal(0, loginDto.Usuario.DiasRestantesTrial);
        var jwtExpirado = new JwtSecurityTokenHandler().ReadJwtToken(loginDto.AccessToken);
        Assert.Equal("Expirado", jwtExpirado.Claims.FirstOrDefault(c => c.Type == "plan_status")?.Value);

        // 5. Ativar plano (StatusPlano.Ativo) -> libera operações de escrita novamente
        using (var scope = factory.Services.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>();
            var user = await identityDb.Users.FirstAsync(u => u.Id == auth.Usuario.Id);
            user.StatusPlano = StatusPlano.Ativo;
            await identityDb.SaveChangesAsync();
        }

        var postAnimalLiberado = await client.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Cavalo Liberado",
            Especie: EspecieAnimal.Equino,
            Raca: null,
            IdadeMeses: null,
            TamanhoCm: null,
            PesoKg: null,
            Alimentacao: null,
            AmbienteVive: null));
        Assert.Equal(HttpStatusCode.Created, postAnimalLiberado.StatusCode);
    }

    /// <summary>
    /// Valida que médicos veterinários recebem 14 dias de trial com claims JWT adequadas e que, após a expiração,
    /// também têm bloqueadas rotas de escrita de perfil (<c>PUT /api/v1/auth/veterinario/pix</c>) com HTTP <c>402</c>.
    /// </summary>
    [Fact]
    public async Task Trial14Dias_VeterinarioExpirado_DeveBloquearPutPixCom402()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var regVet = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dra. Trial Vet",
            Email = "vet.trial@vetporte.com.br",
            Telefone = "62988881111",
            Senha = "Password123",
            Crmv = "55443",
            UfCrmv = "GO"
        });
        Assert.Equal(HttpStatusCode.Created, regVet.StatusCode);
        var authVet = await regVet.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.Equal(StatusPlano.Trial, authVet!.Usuario.StatusPlano);
        Assert.Equal(14, authVet.Usuario.DiasRestantesTrial);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(authVet.AccessToken);
        Assert.Equal("Trial", jwt.Claims.FirstOrDefault(c => c.Type == "plan_status")?.Value);
        Assert.NotNull(jwt.Claims.FirstOrDefault(c => c.Type == "trial_ends_at")?.Value);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        // Expirar trial no banco
        using (var scope = factory.Services.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>();
            var user = await identityDb.Users.FirstAsync(u => u.Id == authVet.Usuario.Id);
            user.DataInicioTrialUtc = DateTime.UtcNow.AddDays(-20);
            user.DataFimTrialUtc = DateTime.UtcNow.AddDays(-1);
            await identityDb.SaveChangesAsync();
        }

        // PUT /api/v1/auth/veterinario/pix deve ser bloqueado com 402 TRIAL_EXPIRED
        var putPix = await client.PutAsJsonAsync("/api/v1/auth/veterinario/pix", new AtualizarDadosPixVeterinarioRequest
        {
            ChavePix = "vet.trial@vetporte.com.br",
            NomeBeneficiarioPix = "Dra. Trial Vet",
            CidadePix = "Goiania"
        });
        Assert.Equal(HttpStatusCode.PaymentRequired, putPix.StatusCode);

        // GET /api/v1/auth/me segue acessível
        var meResp = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
    }
}
