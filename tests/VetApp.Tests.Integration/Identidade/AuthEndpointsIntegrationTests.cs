using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Identidade;

/// <summary>
/// Testes de integração (xUnit) dos endpoints <c>/api/v1/auth</c> executados com <c>WebApplicationFactory</c> e SQLite In-Memory.
/// </summary>
public sealed class AuthEndpointsIntegrationTests
{
    [Fact]
    public async Task RegistrarProprietario_DeveRetornar201ComJwtValido_EFalharCom409EmEmailDuplicado()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var request = new RegistrarProprietarioRequest
        {
            NomeCompleto = "Carlos Fazendeiro",
            Email = "carlos@fazenda.com.br",
            Telefone = "(11) 99999-0001",
            Senha = "SenhaForte!2026",
            NomePropriedade = "Fazenda Boa Esperança",
            EnderecoPropriedade = "Rodovia SP-300, Km 42",
            Cidade = "Botucatu",
            Estado = "SP"
        };

        var response = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.Equal(TipoPerfilUsuario.Proprietario, auth.Usuario.TipoPerfil);
        Assert.Equal(VetAppRoles.Proprietario, auth.Usuario.Role);

        var jwt = new JwtSecurityTokenHandler { MapInboundClaims = false }.ReadJwtToken(auth.AccessToken);
        Assert.Equal(VetAppRoles.Proprietario, jwt.Claims.First(c => c.Type == "role").Value);
        Assert.Equal("carlos@fazenda.com.br", jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);

        // Segunda tentativa com o mesmo e-mail deve retornar 409 Conflict.
        var duplicado = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", request);
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
    }

    [Fact]
    public async Task RegistrarVeterinario_DeveValidarUnicidadeCompostaCrmvUfEFormatoInvalido()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var vetSp = new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dra. Fernanda Campos",
            Email = "fernanda.sp@vetapp.com.br",
            Telefone = "(11) 98888-1111",
            Senha = "SenhaForte!2026",
            Crmv = "12345",
            UfCrmv = "SP"
        };

        var respSp = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", vetSp);
        Assert.Equal(HttpStatusCode.Created, respSp.StatusCode);

        var authSp = await respSp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(authSp);
        Assert.Equal(VetAppRoles.Veterinario, authSp.Usuario.Role);
        Assert.Equal("12345", authSp.Usuario.Crmv);
        Assert.Equal("SP", authSp.Usuario.UfCrmv);

        var jwt = new JwtSecurityTokenHandler { MapInboundClaims = false }.ReadJwtToken(authSp.AccessToken);
        Assert.Equal("12345", jwt.Claims.First(c => c.Type == "crmv").Value);

        // Mesmo CRMV na mesma UF deve falhar com 409 Conflict.
        var vetSpDuplicado = new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dr. Outro Vet",
            Email = "outro.sp@vetapp.com.br",
            Telefone = "(11) 97777-2222",
            Senha = "SenhaForte!2026",
            Crmv = " 12345 ",
            UfCrmv = "sp"
        };

        var respDuplicado = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", vetSpDuplicado);
        Assert.Equal(HttpStatusCode.Conflict, respDuplicado.StatusCode);

        // Mesmo número de CRMV em UF diferente deve ser aceito (unicidade composta CRMV + UF_CRMV).
        var vetMg = new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dr. Lucas Minas",
            Email = "lucas.mg@vetapp.com.br",
            Telefone = "(31) 96666-3333",
            Senha = "SenhaForte!2026",
            Crmv = "12345",
            UfCrmv = "MG"
        };

        var respMg = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", vetMg);
        Assert.Equal(HttpStatusCode.Created, respMg.StatusCode);

        // CRMV ou UF inválido deve retornar 400 Bad Request.
        var vetInvalido = new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dr. Inválido",
            Email = "invalido@vetapp.com.br",
            Telefone = "(31) 95555-4444",
            Senha = "SenhaForte!2026",
            Crmv = "@@",
            UfCrmv = "ZZ"
        };

        var respInvalido = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", vetInvalido);
        Assert.Equal(HttpStatusCode.BadRequest, respInvalido.StatusCode);
    }

    [Fact]
    public async Task Login_DeveRetornar200ComJwtValido_E401QuandoSenhaInvalida()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Marina Criadora",
            Email = "marina@haras.com.br",
            Telefone = "(19) 99999-5555",
            Senha = "SenhaForte!2026"
        });

        // Senha válida -> 200 OK com JWT contendo as claims esperadas.
        var loginOk = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = "marina@haras.com.br",
            Senha = "SenhaForte!2026"
        });

        Assert.Equal(HttpStatusCode.OK, loginOk.StatusCode);
        var auth = await loginOk.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        Assert.Equal("marina@haras.com.br", auth.Usuario.Email);

        // Senha inválida -> 401 Unauthorized com errorType = Unauthorized.
        var loginFalha = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            Email = "marina@haras.com.br",
            Senha = "SenhaErrada!9999"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, loginFalha.StatusCode);
        var problemJson = await loginFalha.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(problemJson);
        Assert.Equal("Unauthorized", doc.RootElement.GetProperty("errorType").GetString());
    }

    [Fact]
    public async Task Me_DeveRetornar401SemToken_E200ComPerfilCompletoQuandoAutenticado()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        // Sem token -> 401 Unauthorized.
        var semToken = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);

        // Registra veterinário e consulta /me autenticado.
        var registro = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dr. Rafael Equinos",
            Email = "rafael@equinos.com.br",
            Telefone = "(15) 98888-7777",
            Senha = "SenhaForte!2026",
            Crmv = "54321",
            UfCrmv = "PR"
        });

        var auth = await registro.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var meResponse = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var me = await meResponse.Content.ReadFromJsonAsync<UsuarioMeDto>();
        Assert.NotNull(me);
        Assert.Equal("Dr. Rafael Equinos", me.NomeCompleto);
        Assert.Equal(VetAppRoles.Veterinario, me.Role);
        Assert.NotNull(me.Veterinario);
        Assert.Equal("54321", me.Veterinario.Crmv);
        Assert.Equal("PR", me.Veterinario.UfCrmv);
        Assert.Null(me.Proprietario);
    }
}
