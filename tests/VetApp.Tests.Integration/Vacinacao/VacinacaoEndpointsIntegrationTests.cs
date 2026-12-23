using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Vacinacao;

/// <summary>
/// Testes de integração HTTP ponta a ponta para o módulo <c>Vacinacao</c> em <c>/api/v1/animais/{animalId}/vacinas</c>.
/// </summary>
public sealed class VacinacaoEndpointsIntegrationTests
{
    /// <summary>
    /// Valida cadastro, listagem ordenada, rejeição de datas inválidas e bloqueio por autorização em vacinas/vermífugos.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoVacinacao_DeveValidarRegrasEAutorizacao()
    {
        using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var tokenDono = await RegistrarProprietarioAsync(client, "dono.vac@vetapp.test");
        var tokenOutro = await RegistrarProprietarioAsync(client, "outro.vac@vetapp.test");
        var tokenVet = await RegistrarVeterinarioAsync(client, "vet.vac@vetapp.test", "54321", "MG");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenDono);
        var animalResp = await client.PostAsJsonAsync(
            "/api/v1/animais",
            new CriarAnimalRequest("Mimosa", EspecieAnimal.Bovino, "Nelore", 36, 140m, 450m, null, null));
        animalResp.EnsureSuccessStatusCode();
        var animal = (await animalResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Rejeição quando ProximaDose < DataAplicacao -> 400 Bad Request
        var invalidoResp = await client.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas",
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Febre Aftosa",
                hoje.AddDays(-5),
                hoje.AddDays(-10),
                null));
        Assert.Equal(HttpStatusCode.BadRequest, invalidoResp.StatusCode);

        // 2. Registro de vacina vencida e vermífugo mais recente
        var vacinaResp = await client.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas",
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vacina,
                "Febre Aftosa",
                hoje.AddDays(-60),
                hoje.AddDays(-2),
                "Campanha"));
        Assert.Equal(HttpStatusCode.Created, vacinaResp.StatusCode);

        var vermifugoResp = await client.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas",
            new CriarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Ivermectina",
                hoje.AddDays(-1),
                hoje.AddDays(15),
                "Dose reforço"));
        Assert.Equal(HttpStatusCode.Created, vermifugoResp.StatusCode);
        var vermifugo = (await vermifugoResp.Content.ReadFromJsonAsync<RegistroVacinaDto>())!;

        // 3. Listagem ordenada por DataAplicacao decrescente com flags calculadas
        var listResp = await client.GetAsync($"/api/v1/animais/{animal.Id}/vacinas");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var lista = (await listResp.Content.ReadFromJsonAsync<List<RegistroVacinaDto>>())!;
        Assert.Equal(2, lista.Count);
        Assert.Equal("Ivermectina", lista[0].NomeProduto);
        Assert.True(lista[0].ProximaDoVencimento);
        Assert.Equal("Febre Aftosa", lista[1].NomeProduto);
        Assert.True(lista[1].Vencida);

        // 4. Outro proprietário e veterinário sem acesso recebem 403 Forbidden
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenOutro);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/animais/{animal.Id}/vacinas")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenVet);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/animais/{animal.Id}/vacinas")).StatusCode);

        // 5. Dono atualiza e remove o registro de vermífugo
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenDono);
        var updateResp = await client.PutAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas/{vermifugo.Id}",
            new AtualizarRegistroVacinaRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Ivermectina 3.15%",
                hoje.AddDays(-1),
                hoje.AddDays(60),
                "Atualizado"));
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var atualizado = (await updateResp.Content.ReadFromJsonAsync<RegistroVacinaDto>())!;
        Assert.Equal(StatusSanitario.EmDia, atualizado.Status);

        var deleteResp = await client.DeleteAsync($"/api/v1/animais/{animal.Id}/vacinas/{vermifugo.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);
    }

    /// <summary>
    /// Garante idempotência no endpoint de registro de vacinas via <c>ClientRequestId</c>,
    /// evitando duplicação em retentativas de sincronização offline.
    /// </summary>
    [Fact]
    public async Task RegistrarVacina_ComMesmoClientRequestId_DeveSerIdempotenteSemDuplicar()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var token = await RegistrarProprietarioAsync(client, "prop.idempotencia@vetapp.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var animalResp = await client.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Estrela", EspecieAnimal.Bovino, "Nelore", 36, 140m, 410m, "Pasto", "Piquete"));
        animalResp.EnsureSuccessStatusCode();
        var animal = (await animalResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var clientRequestId = Guid.NewGuid();
        var payload = new CriarRegistroVacinaRequest(
            TipoAplicacaoSanitaria.Vacina,
            "Raiva Bovina",
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(180),
            "Sincronizado offline",
            ClientRequestId: clientRequestId);

        var resp1 = await client.PostAsJsonAsync($"/api/v1/animais/{animal.Id}/vacinas", payload);
        Assert.Equal(HttpStatusCode.Created, resp1.StatusCode);
        var vacina1 = (await resp1.Content.ReadFromJsonAsync<RegistroVacinaDto>())!;

        var resp2 = await client.PostAsJsonAsync($"/api/v1/animais/{animal.Id}/vacinas", payload);
        Assert.Equal(HttpStatusCode.Created, resp2.StatusCode);
        var vacina2 = (await resp2.Content.ReadFromJsonAsync<RegistroVacinaDto>())!;

        Assert.Equal(vacina1.Id, vacina2.Id);

        var lista = await client.GetFromJsonAsync<List<RegistroVacinaDto>>($"/api/v1/animais/{animal.Id}/vacinas");
        Assert.NotNull(lista);
        Assert.Single(lista!);
    }

    private static async Task<string> RegistrarProprietarioAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/registrar-proprietario",
            new RegistrarProprietarioRequest
            {
                NomeCompleto = "Proprietário Vac",
                Email = email,
                Senha = "SenhaForte123",
                Telefone = "11999999999",
                NomePropriedade = "Sítio Verde",
                EnderecoPropriedade = "Estrada 2",
                Cidade = "Ribeirão",
                Estado = "SP"
            });
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        return auth!.AccessToken;
    }

    private static async Task<string> RegistrarVeterinarioAsync(HttpClient client, string email, string crmv, string uf)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/registrar-veterinario",
            new RegistrarVeterinarioRequest
            {
                NomeCompleto = "Dra. Vet",
                Email = email,
                Senha = "SenhaForte123",
                Telefone = "11988888888",
                Crmv = crmv,
                UfCrmv = uf
            });
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        return auth!.AccessToken;
    }
}
