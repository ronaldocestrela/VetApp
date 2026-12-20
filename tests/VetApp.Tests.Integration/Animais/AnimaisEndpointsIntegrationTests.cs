using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Animais;

/// <summary>
/// Testes de integração HTTP ponta a ponta para os endpoints do módulo <c>Animais</c> em <c>/api/v1/animais</c>.
/// </summary>
public sealed class AnimaisEndpointsIntegrationTests
{
    /// <summary>
    /// Garante que requisições sem token JWT recebem HTTP 401 Unauthorized.
    /// </summary>
    [Fact]
    public async Task ListarAnimais_SemToken_DeveRetornar401()
    {
        using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/animais");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// Valida o ciclo completo CRUD + soft delete e isolamento estrito entre Proprietário A, Proprietário B e Veterinário não autorizado.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoAnimais_ComIsolamentoEntreUsuarios_DeveRespeitarPermissoes()
    {
        using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var tokenPropA = await RegistrarProprietarioAsync(client, "prop.a@vetapp.test");
        var tokenPropB = await RegistrarProprietarioAsync(client, "prop.b@vetapp.test");
        var tokenVet = await RegistrarVeterinarioAsync(client, "vet.a@vetapp.test", "12345", "SP");

        // 1. Proprietário A cadastra um animal
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenPropA);
        var createResponse = await client.PostAsJsonAsync(
            "/api/v1/animais",
            new CriarAnimalRequest("Estrela", EspecieAnimal.Equino, "Mangalarga", 48, 152m, 430m, "Pasto", "Piquete"));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var criado = await createResponse.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(criado);
        Assert.Equal("Estrela", criado.Nome);

        // 2. Proprietário A lista com filtro de espécie e busca
        var listResponse = await client.GetAsync("/api/v1/animais?especie=Equino&busca=Estr");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var lista = await listResponse.Content.ReadFromJsonAsync<List<AnimalDto>>();
        Assert.NotNull(lista);
        Assert.Single(lista);

        // 3. Proprietário A atualiza o animal
        var updateResponse = await client.PutAsJsonAsync(
            $"/api/v1/animais/{criado.Id}",
            new AtualizarAnimalRequest("Estrela Dalva", EspecieAnimal.Equino, "Mangalarga", 50, 153m, 440m, "Feno", "Baia"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var atualizado = await updateResponse.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(atualizado);
        Assert.Equal("Estrela Dalva", atualizado.Nome);

        // 4. Proprietário B tenta ler, editar e inativar -> 403 Forbidden
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenPropB);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/animais/{criado.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(
                $"/api/v1/animais/{criado.Id}",
                new AtualizarAnimalRequest("Hack", EspecieAnimal.Bovino, null, null, null, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/v1/animais/{criado.Id}")).StatusCode);

        // 5. Veterinário sem autorização tenta ler -> 403 Forbidden (fail-closed)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenVet);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/animais/{criado.Id}")).StatusCode);

        // 6. Proprietário A inativa o animal -> 204 e subsequente GET retorna 404
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenPropA);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/animais/{criado.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/animais/{criado.Id}")).StatusCode);
    }

    private static async Task<string> RegistrarProprietarioAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/registrar-proprietario",
            new RegistrarProprietarioRequest
            {
                NomeCompleto = "Proprietário Teste",
                Email = email,
                Senha = "SenhaForte123",
                Telefone = "11999999999",
                NomePropriedade = "Fazenda Sol",
                EnderecoPropriedade = "Estrada 1",
                Cidade = "Campinas",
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
                NomeCompleto = "Dr. Vet",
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
