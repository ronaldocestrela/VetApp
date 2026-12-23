using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Manejo;

/// <summary>
/// Testes de integração ponta a ponta dos endpoints do módulo <c>Manejo</c>:
/// CRUD de lotes, transferências, ações coletivas (vacinação e pesagem em lote), pesagem individual idempotente e curva GMD.
/// </summary>
public sealed class ManejoEndpointsIntegrationTests
{
    /// <summary>
    /// Valida o fluxo completo do proprietário: criar lotes, vincular e transferir animais, aplicar vacina em lote
    /// (verificando criação real no módulo Vacinacao), pesar em lote (atualizando peso no módulo Animais) e consultar curva GMD.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoLotesEManejoColetivoECurvaGmd_DeveFuncionarPontaAPonta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();

        var tokenProp = await RegistrarEAutenticarProprietarioAsync(clientProp, "produtor.manejo@vetapp.test");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenProp);

        // 1. Cadastra 2 animais
        var animal1 = await CriarAnimalAsync(clientProp, "Boi Nelore 01", EspecieAnimal.Bovino, 350m);
        var animal2 = await CriarAnimalAsync(clientProp, "Boi Nelore 02", EspecieAnimal.Bovino, 360m);

        // 2. Cria 2 lotes
        var respLote1 = await clientProp.PostAsJsonAsync("/api/v1/lotes", new CriarLoteRequest("Lote Recria", "Piquete 01", EspecieAnimal.Bovino));
        Assert.Equal(HttpStatusCode.Created, respLote1.StatusCode);
        var lote1 = (await respLote1.Content.ReadFromJsonAsync<LoteDto>())!;

        var respLote2 = await clientProp.PostAsJsonAsync("/api/v1/lotes", new CriarLoteRequest("Lote Engorda", "Piquete 02", EspecieAnimal.Bovino));
        Assert.Equal(HttpStatusCode.Created, respLote2.StatusCode);
        var lote2 = (await respLote2.Content.ReadFromJsonAsync<LoteDto>())!;

        // 3. Vincula os 2 animais ao Lote 1
        var addResp = await clientProp.PostAsJsonAsync($"/api/v1/lotes/{lote1.Id}/animais", new GerenciarAnimaisLoteRequest([animal1.Id, animal2.Id]));
        Assert.Equal(HttpStatusCode.OK, addResp.StatusCode);

        // 4. Transfere animal2 para o Lote 2 e confirma contagem
        var transfResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote1.Id}/transferir",
            new TransferirAnimaisLoteRequest(lote2.Id, [animal2.Id]));
        Assert.Equal(HttpStatusCode.OK, transfResp.StatusCode);

        var detalheLote1 = await clientProp.GetFromJsonAsync<LoteDetalheDto>($"/api/v1/lotes/{lote1.Id}");
        var detalheLote2 = await clientProp.GetFromJsonAsync<LoteDetalheDto>($"/api/v1/lotes/{lote2.Id}");
        Assert.Single(detalheLote1!.Animais);
        Assert.Equal(animal1.Id, detalheLote1.Animais[0].AnimalId);
        Assert.Single(detalheLote2!.Animais);
        Assert.Equal(animal2.Id, detalheLote2.Animais[0].AnimalId);

        // 5. Vacinação coletiva no Lote 1 com carência -> verifica registro real no módulo Vacinacao
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var aplicacaoResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote1.Id}/aplicar-sanitario",
            new AplicarSanitarioLoteRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Ivermectina 1%",
                hoje.AddDays(-2),
                PrincipioAtivo: "Ivermectina",
                GrupoQuimico: GrupoQuimicoAntiparasitario.Avermectinas,
                CarenciaCarneDias: 28));
        Assert.Equal(HttpStatusCode.Created, aplicacaoResp.StatusCode);

        var vacinasAnimal1 = await clientProp.GetFromJsonAsync<List<RegistroVacinaDto>>($"/api/v1/animais/{animal1.Id}/vacinas");
        Assert.NotNull(vacinasAnimal1);
        Assert.Contains(vacinasAnimal1!, v => v.NomeProduto == "Ivermectina 1%" && v.CarenciaCarneDias == 28);

        // 6. Pesagem em lote (data anterior) + pesagem individual mais recente (com queda > 5% para validar alerta GMD)
        var data1 = hoje.AddDays(-20);
        var data2 = hoje.AddDays(-10);
        var data3 = hoje.AddDays(-1);

        var pesagemLoteResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote1.Id}/registrar-pesagens",
            new RegistrarPesagensLoteRequest(
                DataPesagem: data1,
                PesagensIndividuais: [new PesagemAnimalLoteItemRequest(animal1.Id, 400m, "Entrada curral")]));
        Assert.Equal(HttpStatusCode.Created, pesagemLoteResp.StatusCode);

        var clientReqId = Guid.NewGuid();
        var p2Resp = await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}/pesagens",
            new RegistrarPesagemRequest(420m, data2, "Ganho", lote1.Id, clientReqId));
        Assert.Equal(HttpStatusCode.Created, p2Resp.StatusCode);

        // Reenvio idempotente com mesmo ClientRequestId
        var p2Replay = await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}/pesagens",
            new RegistrarPesagemRequest(420m, data2, "Ganho", lote1.Id, clientReqId));
        Assert.Equal(HttpStatusCode.Created, p2Replay.StatusCode);

        // Pesagem na mesma data sem mesmo ClientRequestId -> 400
        var p2Dup = await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}/pesagens",
            new RegistrarPesagemRequest(425m, data2, "Duplicada"));
        Assert.Equal(HttpStatusCode.BadRequest, p2Dup.StatusCode);

        // Queda atípica (> 5%)
        var p3Resp = await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}/pesagens",
            new RegistrarPesagemRequest(380m, data3, "Perda atípica"));
        Assert.Equal(HttpStatusCode.Created, p3Resp.StatusCode);

        // Confirma que peso atual foi sincronizado no módulo Animais
        var animalAtualizado = await clientProp.GetFromJsonAsync<AnimalDto>($"/api/v1/animais/{animal1.Id}");
        Assert.Equal(380m, animalAtualizado!.PesoKg);

        // Consulta curva GMD
        var curva = await clientProp.GetFromJsonAsync<CurvaGmdResponseDto>($"/api/v1/animais/{animal1.Id}/gmd");
        Assert.NotNull(curva);
        Assert.Equal(3, curva!.Pontos.Count);
        Assert.True(curva.PossuiAlertaPerdaAtiva);
        Assert.True(curva.Pontos[2].AlertaPerdaPeso);
        Assert.Equal(2.000m, curva.Pontos[1].GmdKgPorDia);
    }

    /// <summary>
    /// Valida as regras de permissão do veterinário sobre lotes e pesagens:
    /// bloqueado no CRUD de lotes (403), SomenteLeitura consulta curva GMD mas recebe 403 ao pesar, EdicaoTotal registra pesagem.
    /// </summary>
    [Fact]
    public async Task PermissoesVeterinarioEmLotesEPesagens_DeveRespeitarSomenteLeituraVsEdicaoTotal()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var tokenProp = await RegistrarEAutenticarProprietarioAsync(clientProp, "prop.vet.manejo@vetapp.test");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenProp);

        var (tokenVet, vetId) = await RegistrarEAutenticarVeterinarioAsync(clientVet, "vet.manejo@vetapp.test", "54321", "MG");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenVet);

        // Veterinário não pode criar lote
        var criarLoteVet = await clientVet.PostAsJsonAsync("/api/v1/lotes", new CriarLoteRequest("Lote Proibido"));
        Assert.Equal(HttpStatusCode.Forbidden, criarLoteVet.StatusCode);

        // Proprietário cria animal, lote e concede SomenteLeitura ao veterinário
        var animal = await CriarAnimalAsync(clientProp, "Égua Manga-Larga", EspecieAnimal.Equino, 410m);
        var lote = (await (await clientProp.PostAsJsonAsync("/api/v1/lotes", new CriarLoteRequest("Piquete Equinos")))
            .Content.ReadFromJsonAsync<LoteDto>())!;
        await clientProp.PostAsJsonAsync($"/api/v1/lotes/{lote.Id}/animais", new GerenciarAnimaisLoteRequest([animal.Id]));

        var concederResp = await clientProp.PostAsJsonAsync(
            "/api/v1/acessos/conceder-direto",
            new ConcederAcessoDiretoRequest(animal.Id, vetId, NivelPermissaoAcesso.SomenteLeitura));
        Assert.Equal(HttpStatusCode.Created, concederResp.StatusCode);
        var acesso = (await concederResp.Content.ReadFromJsonAsync<AcessoVeterinarioDto>())!;

        // SomenteLeitura visualiza lotes e curva GMD
        var lotesVet = await clientVet.GetFromJsonAsync<List<LoteDto>>("/api/v1/lotes");
        Assert.Single(lotesVet!);
        var gmdResp = await clientVet.GetAsync($"/api/v1/animais/{animal.Id}/gmd");
        Assert.Equal(HttpStatusCode.OK, gmdResp.StatusCode);

        // SomenteLeitura bloqueado ao pesar
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var pesarNegado = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/pesagens",
            new RegistrarPesagemRequest(415m, hoje));
        Assert.Equal(HttpStatusCode.Forbidden, pesarNegado.StatusCode);

        // Proprietário promove acesso para EdicaoTotal -> veterinário consegue pesar
        var patchResp = await clientProp.PatchAsJsonAsync(
            $"/api/v1/acessos/{acesso.Id}/permissao",
            new AtualizarPermissaoAcessoRequest(NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.OK, patchResp.StatusCode);

        var pesarPermitido = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/pesagens",
            new RegistrarPesagemRequest(418m, hoje));
        Assert.Equal(HttpStatusCode.Created, pesarPermitido.StatusCode);
    }

    /// <summary>
    /// Valida o ciclo completo de edição (PUT) e exclusão (DELETE) de pesagens,
    /// confirmando ressincronização automática de PesoKg no módulo Animais e retorno de observações na curva GMD.
    /// </summary>
    [Fact]
    public async Task EdicaoEExclusaoPesagem_DeveRessincronizarPesoNoModuloAnimaisECurvaGmd()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();

        var tokenProp = await RegistrarEAutenticarProprietarioAsync(clientProp, "prop.edicao.gmd@vetapp.test");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenProp);

        var animal = await CriarAnimalAsync(clientProp, "Novilho GMD", EspecieAnimal.Bovino, 300m);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var p1 = (await (await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/pesagens",
            new RegistrarPesagemRequest(320m, hoje.AddDays(-15), "Primeira balança")))
            .Content.ReadFromJsonAsync<RegistroPesagemDto>())!;

        var p2 = (await (await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/pesagens",
            new RegistrarPesagemRequest(350m, hoje.AddDays(-5), "Segunda balança")))
            .Content.ReadFromJsonAsync<RegistroPesagemDto>())!;

        // Edita p2 corrigindo peso e observação
        var putResp = await clientProp.PutAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/pesagens/{p2.Id}",
            new AtualizarPesagemRequest(345m, hoje.AddDays(-4), "Peso conferido"));
        Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);

        var animalAposPut = await clientProp.GetFromJsonAsync<AnimalDto>($"/api/v1/animais/{animal.Id}");
        Assert.Equal(345m, animalAposPut!.PesoKg);

        var curvaAposPut = await clientProp.GetFromJsonAsync<CurvaGmdResponseDto>(
            $"/api/v1/animais/{animal.Id}/gmd?limiarPerdaPercentual=3");
        Assert.NotNull(curvaAposPut);
        Assert.Equal(3m, curvaAposPut!.LimiarPerdaPercentual);
        Assert.Equal("Peso conferido", curvaAposPut.Pontos[1].Observacoes);

        // Exclui p2 (mais recente) -> PesoKg do animal volta para p1 (320 kg)
        var delResp = await clientProp.DeleteAsync($"/api/v1/animais/{animal.Id}/pesagens/{p2.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);

        var animalAposDel = await clientProp.GetFromJsonAsync<AnimalDto>($"/api/v1/animais/{animal.Id}");
        Assert.Equal(320m, animalAposDel!.PesoKg);

        var curvaFinal = await clientProp.GetFromJsonAsync<CurvaGmdResponseDto>($"/api/v1/animais/{animal.Id}/gmd");
        Assert.Single(curvaFinal!.Pontos);
        Assert.Equal(p1.Id, curvaFinal.Pontos[0].PesagemId);
    }

    private static async Task<string> RegistrarEAutenticarProprietarioAsync(HttpClient client, string email)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Produtor Teste",
            Email = email,
            Senha = "VetApp@2026Strong!",
            Telefone = "31999990001",
            NomePropriedade = "Fazenda Teste",
            Cidade = "Belo Horizonte",
            Estado = "MG"
        });

        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponseDto>();
        return auth!.AccessToken;
    }

    private static async Task<(string Token, Guid UserId)> RegistrarEAutenticarVeterinarioAsync(
        HttpClient client,
        string email,
        string crmv,
        string uf)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dr. Vet Manejo",
            Email = email,
            Senha = "VetApp@2026Strong!",
            Telefone = "31999990002",
            Crmv = crmv,
            UfCrmv = uf
        });

        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponseDto>();
        return (auth!.AccessToken, auth.Usuario.Id);
    }

    private static async Task<AnimalDto> CriarAnimalAsync(HttpClient client, string nome, EspecieAnimal especie, decimal pesoKg)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: nome,
            Especie: especie,
            Raca: "Nelore",
            IdadeMeses: 24,
            TamanhoCm: 140m,
            PesoKg: pesoKg,
            Alimentacao: "Pasto",
            AmbienteVive: "Extensivo"));

        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<AnimalDto>())!;
    }
}
