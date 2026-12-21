using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Animais;

/// <summary>
/// Testes de integração ponta a ponta para o fluxo de cadastro de animal pelo veterinário
/// com proprietário pré-cadastrado (pendente) e reivindicação automática no cadastro futuro do proprietário.
/// </summary>
public sealed class CadastroAnimalPeloVeterinarioIntegrationTests
{
    /// <summary>
    /// Valida todo o ciclo de vida: pré-cadastro pelo veterinário (sem e-mail), reutilização do vínculo pendente,
    /// permissão de edição temporária, ativação automática pelo proprietário via telefone normalizado,
    /// bloqueio de edição pelo veterinário após ativação e conflito (409) ao tentar pré-cadastrar proprietário já ativo.
    /// </summary>
    [Fact]
    public async Task FluxoCompleto_VeterinarioCadastraAnimalEProprietarioReivindicaDepois_DeveFuncionarPontaAPonta()
    {
        using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Registra o médico veterinário
        var vetAuth = await RegistrarVeterinarioAsync(client, "vet.campo@vetapp.test", "54321", "GO");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", vetAuth.AccessToken);

        // 2. Veterinário cadastra o 1º animal para um proprietário que não quer se cadastrar (apenas nome + telefone)
        var criarAnimal1Resp = await client.PostAsJsonAsync(
            "/api/v1/animais/veterinario",
            new CriarAnimalPeloVeterinarioRequest(
                Nome: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Quarto de Milha",
                IdadeMeses: 48,
                TamanhoCm: 155m,
                PesoKg: 470m,
                Alimentacao: "Feno e ração",
                AmbienteVive: "Baia",
                Proprietario: new ProprietarioPendenteRequest(
                    NomeCompleto: "Seu João da Fazenda",
                    Telefone: "(62) 99988-7766",
                    Email: null,
                    NomePropriedade: "Fazenda Santa Luzia",
                    Cidade: "Anápolis",
                    Estado: "GO")));

        Assert.Equal(HttpStatusCode.Created, criarAnimal1Resp.StatusCode);
        var animal1 = await criarAnimal1Resp.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(animal1);
        Assert.Equal(vetAuth.Usuario.Id, animal1.CadastradoPorVeterinarioId);
        Assert.True(animal1.ProprietarioCadastroPendente);

        // 3. Animal já aparece automaticamente em /api/v1/acessos/meus-pacientes com flags corretas
        var pacientesResp = await client.GetAsync("/api/v1/acessos/meus-pacientes");
        Assert.Equal(HttpStatusCode.OK, pacientesResp.StatusCode);
        var pacientes = await pacientesResp.Content.ReadFromJsonAsync<List<PacienteAutorizadoDto>>();
        Assert.NotNull(pacientes);
        Assert.Single(pacientes);
        Assert.Equal(animal1.Id, pacientes[0].AnimalId);
        Assert.True(pacientes[0].ProprietarioCadastroPendente);
        Assert.True(pacientes[0].PodeEditarAnimal);

        // 4. Proprietário pendente aparece na listagem de pré-cadastros do veterinário
        var pendentesResp = await client.GetAsync("/api/v1/animais/proprietarios-pendentes");
        Assert.Equal(HttpStatusCode.OK, pendentesResp.StatusCode);
        var pendentes = await pendentesResp.Content.ReadFromJsonAsync<List<ProprietarioPendenteDto>>();
        Assert.NotNull(pendentes);
        Assert.Single(pendentes);
        Assert.Equal(animal1.ProprietarioId, pendentes[0].Id);

        // 5. Veterinário cadastra o 2º animal reutilizando o mesmo proprietário via telefone com outra formatação
        var criarAnimal2Resp = await client.PostAsJsonAsync(
            "/api/v1/animais/veterinario",
            new CriarAnimalPeloVeterinarioRequest(
                Nome: "Mimosa",
                Especie: EspecieAnimal.Bovino,
                Raca: "Nelore",
                IdadeMeses: 36,
                TamanhoCm: 140m,
                PesoKg: 490m,
                Alimentacao: "Pasto",
                AmbienteVive: "Pasto",
                Proprietario: new ProprietarioPendenteRequest(
                    NomeCompleto: "Seu João",
                    Telefone: "62999887766")));

        Assert.Equal(HttpStatusCode.Created, criarAnimal2Resp.StatusCode);
        var animal2 = await criarAnimal2Resp.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(animal2);
        Assert.Equal(animal1.ProprietarioId, animal2.ProprietarioId);

        // 6. Enquanto pendente, o veterinário autor consegue editar o animal
        var editarVetResp = await client.PutAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}",
            new AtualizarAnimalRequest("Trovão Negro", EspecieAnimal.Equino, "Quarto de Milha", 49, 155m, 475m, "Feno", "Baia"));
        Assert.Equal(HttpStatusCode.OK, editarVetResp.StatusCode);

        // 7. Proprietário muda de ideia e cria conta no VetApp usando o mesmo telefone (com máscara diferente)
        client.DefaultRequestHeaders.Authorization = null;
        var regPropResp = await client.PostAsJsonAsync(
            "/api/v1/auth/registrar-proprietario",
            new RegistrarProprietarioRequest
            {
                NomeCompleto = "João Silva",
                Email = "joao.fazenda@vetapp.test",
                Telefone = "62 99988-7766",
                Senha = "Password123"
            });

        Assert.Equal(HttpStatusCode.Created, regPropResp.StatusCode);
        var propAuth = await regPropResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(propAuth);
        Assert.True(propAuth.CadastroPendenteReivindicado);
        Assert.Equal(animal1.ProprietarioId, propAuth.Usuario.Id);

        // 8. Proprietário agora lista seus animais e já enxerga ambos os animais cadastrados pelo veterinário
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", propAuth.AccessToken);
        var meusAnimaisResp = await client.GetAsync("/api/v1/animais");
        Assert.Equal(HttpStatusCode.OK, meusAnimaisResp.StatusCode);
        var meusAnimais = await meusAnimaisResp.Content.ReadFromJsonAsync<List<AnimalDto>>();
        Assert.NotNull(meusAnimais);
        Assert.Equal(2, meusAnimais.Count);
        Assert.Contains(meusAnimais, a => a.Id == animal1.Id && a.Nome == "Trovão Negro");
        Assert.Contains(meusAnimais, a => a.Id == animal2.Id && a.Nome == "Mimosa");

        // 9. Após ativação do proprietário, veterinário NÃO pode mais editar nem inativar o animal (403), mas continua podendo ler
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", vetAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/animais/{animal1.Id}")).StatusCode);

        var editarVetAposAtivacao = await client.PutAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}",
            new AtualizarAnimalRequest("Bloqueado", EspecieAnimal.Equino, "Quarto de Milha", 50, 155m, 480m, "Feno", "Baia"));
        Assert.Equal(HttpStatusCode.Forbidden, editarVetAposAtivacao.StatusCode);

        var inativarVetAposAtivacao = await client.DeleteAsync($"/api/v1/animais/{animal1.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, inativarVetAposAtivacao.StatusCode);

        // 10. Tentar pré-cadastrar novo animal para o telefone do proprietário agora ativo retorna 409 Conflict
        var conflitoResp = await client.PostAsJsonAsync(
            "/api/v1/animais/veterinario",
            new CriarAnimalPeloVeterinarioRequest(
                Nome: "Estrela",
                Especie: EspecieAnimal.Bovino,
                Raca: "Gir",
                IdadeMeses: 24,
                TamanhoCm: null,
                PesoKg: 380m,
                Alimentacao: null,
                AmbienteVive: null,
                Proprietario: new ProprietarioPendenteRequest("João Silva", "(62) 99988-7766")));

        Assert.Equal(HttpStatusCode.Conflict, conflitoResp.StatusCode);
    }

    private static async Task<AuthResponseDto> RegistrarVeterinarioAsync(
        HttpClient client,
        string email,
        string crmv,
        string uf)
    {
        var resp = await client.PostAsJsonAsync(
            "/api/v1/auth/registrar-veterinario",
            new RegistrarVeterinarioRequest
            {
                NomeCompleto = "Dra. Veterinária Campo",
                Email = email,
                Telefone = "(62) 98888-0001",
                Senha = "Password123",
                Crmv = crmv,
                UfCrmv = uf
            });
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponseDto>();
        return auth!;
    }
}
