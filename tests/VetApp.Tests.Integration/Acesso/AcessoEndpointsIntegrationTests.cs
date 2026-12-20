using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Tests.Integration.Infrastructure;
using Xunit;

namespace VetApp.Tests.Integration.Acesso;

/// <summary>
/// Testes de integração ponta a ponta do módulo <c>Acesso</c> validando geração de convites,
/// resgate por veterinário, acesso cruzado real em <c>Animais</c>/<c>Vacinacao</c> e bloqueio imediato após revogação.
/// </summary>
public sealed class AcessoEndpointsIntegrationTests
{
    /// <summary>
    /// Valida o ciclo completo Proprietário ↔ Veterinário: bloqueio antes do convite,
    /// liberação após resgate (leitura de animal + leitura/escrita de vacinas) e bloqueio imediato após revogação.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoAcesso_DeveLiberarAposResgateEBloquearImediatamenteAposRevogacao()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProprietario = factory.CreateClient();
        using var clientVeterinario = factory.CreateClient();

        // 1. Cadastra proprietário e veterinário.
        var authProp = await RegistrarProprietarioAsync(clientProprietario, "prop.acesso@vetapp.com", "Carlos Proprietário");
        clientProprietario.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);

        var authVet = await RegistrarVeterinarioAsync(clientVeterinario, "vet.acesso@vetapp.com", "Dra. Beatriz Vet", "55443", "SP");
        clientVeterinario.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        // 2. Proprietário cadastra um animal.
        var animalResp = await clientProprietario.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Trovão",
            Especie: EspecieAnimal.Equino,
            Raca: "Mangalarga",
            IdadeMeses: 48,
            TamanhoCm: 155m,
            PesoKg: 480m,
            Alimentacao: "Pasto e ração",
            AmbienteVive: "Baia e piquete"));

        Assert.Equal(HttpStatusCode.Created, animalResp.StatusCode);
        var animal = await animalResp.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(animal);

        // 3. Antes do convite, veterinário é bloqueado em Animais e Vacinação (403 Forbidden).
        var leituraAnimalAntes = await clientVeterinario.GetAsync($"/api/v1/animais/{animal!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, leituraAnimalAntes.StatusCode);

        var leituraVacinasAntes = await clientVeterinario.GetAsync($"/api/v1/animais/{animal.Id}/vacinas");
        Assert.Equal(HttpStatusCode.Forbidden, leituraVacinasAntes.StatusCode);

        // 4. Proprietário gera convite de acesso (24h).
        var conviteResp = await clientProprietario.PostAsJsonAsync(
            "/api/v1/acessos/convites",
            new GerarConviteAcessoRequest(animal.Id));

        Assert.Equal(HttpStatusCode.Created, conviteResp.StatusCode);
        var convite = await conviteResp.Content.ReadFromJsonAsync<ConviteAcessoDto>();
        Assert.NotNull(convite);
        Assert.Equal(8, convite!.CodigoAcesso.Length);

        // 5. Veterinário resgata o código de acesso.
        var resgateResp = await clientVeterinario.PostAsJsonAsync(
            "/api/v1/acessos/resgatar",
            new ResgatarConviteAcessoRequest(convite.CodigoAcesso));

        Assert.Equal(HttpStatusCode.Created, resgateResp.StatusCode);
        var acesso = await resgateResp.Content.ReadFromJsonAsync<AcessoVeterinarioDto>();
        Assert.NotNull(acesso);
        Assert.True(acesso!.Ativo);
        Assert.Equal("55443", acesso.Crmv);

        // 6. Tentativa de reutilizar o mesmo código falha com 409 Conflict.
        var reutilizacaoResp = await clientVeterinario.PostAsJsonAsync(
            "/api/v1/acessos/resgatar",
            new ResgatarConviteAcessoRequest(convite.CodigoAcesso));
        Assert.Equal(HttpStatusCode.Conflict, reutilizacaoResp.StatusCode);

        // 7. Veterinário agora lista o paciente, lê o animal e registra uma vacina com sucesso.
        var pacientes = await clientVeterinario.GetFromJsonAsync<List<PacienteAutorizadoDto>>("/api/v1/acessos/meus-pacientes");
        Assert.NotNull(pacientes);
        Assert.Single(pacientes!);
        Assert.Equal(animal.Id, pacientes[0].AnimalId);
        Assert.Equal("Carlos Proprietário", pacientes[0].NomeProprietario);

        var leituraAnimalDepois = await clientVeterinario.GetAsync($"/api/v1/animais/{animal.Id}");
        Assert.Equal(HttpStatusCode.OK, leituraAnimalDepois.StatusCode);

        var criarVacinaVet = await clientVeterinario.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas",
            new CriarRegistroVacinaRequest(
                Tipo: TipoAplicacaoSanitaria.Vacina,
                NomeProduto: "Influenza Equina",
                DataAplicacao: new DateOnly(2026, 12, 20),
                ProximaDose: new DateOnly(2027, 6, 20),
                Observacoes: "Aplicação realizada em consulta."));
        Assert.Equal(HttpStatusCode.Created, criarVacinaVet.StatusCode);

        // 8. Proprietário lista acessos do animal e revoga o acesso imediatamente.
        var acessosAnimal = await clientProprietario.GetFromJsonAsync<List<AcessoVeterinarioDto>>($"/api/v1/acessos/animal/{animal.Id}");
        Assert.NotNull(acessosAnimal);
        Assert.Single(acessosAnimal!);
        Assert.True(acessosAnimal[0].Ativo);

        var revogacaoResp = await clientProprietario.DeleteAsync($"/api/v1/acessos/{acesso.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revogacaoResp.StatusCode);

        // 9. Imediatamente após a revogação, veterinário volta a receber 403 Forbidden e perde o animal da lista de pacientes.
        var leituraAnimalPosRevogacao = await clientVeterinario.GetAsync($"/api/v1/animais/{animal.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, leituraAnimalPosRevogacao.StatusCode);

        var escritaVacinaPosRevogacao = await clientVeterinario.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas",
            new CriarRegistroVacinaRequest(
                Tipo: TipoAplicacaoSanitaria.Vermifugo,
                NomeProduto: "Ivermectina",
                DataAplicacao: new DateOnly(2026, 12, 20),
                ProximaDose: null,
                Observacoes: null));
        Assert.Equal(HttpStatusCode.Forbidden, escritaVacinaPosRevogacao.StatusCode);

        var pacientesPosRevogacao = await clientVeterinario.GetFromJsonAsync<List<PacienteAutorizadoDto>>("/api/v1/acessos/meus-pacientes");
        Assert.NotNull(pacientesPosRevogacao);
        Assert.Empty(pacientesPosRevogacao!);
    }

    private static async Task<AuthResponseDto> RegistrarProprietarioAsync(HttpClient client, string email, string nome)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = nome,
            Email = email,
            Telefone = "11999990001",
            Senha = "Password123",
            NomePropriedade = "Haras Teste"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private static async Task<AuthResponseDto> RegistrarVeterinarioAsync(
        HttpClient client,
        string email,
        string nome,
        string crmv,
        string uf)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = nome,
            Email = email,
            Telefone = "11988880002",
            Senha = "Password123",
            Crmv = crmv,
            UfCrmv = uf
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }
}
