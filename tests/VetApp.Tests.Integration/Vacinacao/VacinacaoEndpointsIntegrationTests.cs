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

    /// <summary>
    /// Valida ponta a ponta os recursos da Fase 2: carências ativas (vacinas + medicamentos),
    /// rodízio de antiparasitários com alerta de resistência e calendário profilático regional.
    /// </summary>
    [Fact]
    public async Task Fase2GestaoSanitaria_CarenciasRodizioECalendarioRegional_DevemFuncionarPontaAPonta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var token = await RegistrarProprietarioAsync(client, "prop.fase2@vetapp.test");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var bezerraResp = await client.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Bezerra Estrela", EspecieAnimal.Bovino, "Holandesa", IdadeMeses: 5, 110m, 160m, "Pasto", "Piquete"));
        bezerraResp.EnsureSuccessStatusCode();
        var bezerra = (await bezerraResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Registra vermífugo (Avermectinas) com carência de carne ativa
        var v1Resp = await client.PostAsJsonAsync($"/api/v1/animais/{bezerra.Id}/vacinas", new CriarRegistroVacinaRequest(
            TipoAplicacaoSanitaria.Vermifugo,
            "Ivermectina 1%",
            hoje.AddDays(-3),
            hoje.AddDays(90),
            null,
            PrincipioAtivo: "Ivermectina",
            GrupoQuimico: GrupoQuimicoAntiparasitario.Avermectinas,
            CarenciaCarneDias: 28,
            CarenciaLeiteDias: 0));
        Assert.Equal(HttpStatusCode.Created, v1Resp.StatusCode);

        // 2. Registra medicamento (Avermectinas) com carência de carne e leite ativas
        var medResp = await client.PostAsJsonAsync($"/api/v1/animais/{bezerra.Id}/medicamentos", new CriarAplicacaoMedicamentoRequest(
            "Doramectina Injetável",
            "Doramectina",
            GrupoQuimicoAntiparasitario.Avermectinas,
            hoje.AddDays(-1),
            "5 mL SC",
            CarenciaCarneDias: 35,
            CarenciaLeiteDias: 7,
            Observacoes: "Teste integração"));
        Assert.Equal(HttpStatusCode.Created, medResp.StatusCode);
        var med = (await medResp.Content.ReadFromJsonAsync<RegistroAplicacaoMedicamentoDto>())!;
        Assert.True(med.CarenciaCarneAtiva);
        Assert.True(med.CarenciaLeiteAtiva);

        // 3. Consulta carências ativas consolidadas
        var carencias = await client.GetFromJsonAsync<List<CarenciaAtivaDto>>($"/api/v1/animais/{bezerra.Id}/carencias-ativas");
        Assert.NotNull(carencias);
        Assert.Equal(2, carencias!.Count);
        Assert.Contains(carencias, c => c.Origem == "VacinaVermifugo" && c.DiasRestantesCarne == 25);
        Assert.Contains(carencias, c => c.Origem == "Medicamento" && c.DiasRestantesCarne == 34 && c.DiasRestantesLeite == 6);

        // 4. Consulta rodízio de antiparasitários (2x consecutivas de Avermectinas -> alerta de resistência)
        var rodizio = await client.GetFromJsonAsync<RodizioAntiparasitarioDto>($"/api/v1/animais/{bezerra.Id}/rodizio-antiparasitarios");
        Assert.NotNull(rodizio);
        Assert.True(rodizio!.AlertaResistencia);
        Assert.Equal(GrupoQuimicoAntiparasitario.Avermectinas, rodizio.GrupoQuimicoRepetido);
        Assert.Equal(2, rodizio.AplicacoesConsecutivasMesmoGrupo);
        Assert.DoesNotContain(GrupoQuimicoAntiparasitario.Avermectinas, rodizio.GruposSugeridos);

        // 5. Consulta calendário regional (proprietário cadastrado em SP -> deve incluir SP + BR, e Brucelose pendente para bezerra de 5 meses)
        var calAntes = await client.GetFromJsonAsync<CalendarioRegionalResponseDto>($"/api/v1/vacinacao/calendario-regional?ano={hoje.Year}");
        Assert.NotNull(calAntes);
        Assert.Equal("SP", calAntes!.UfReferencia);
        var bruceloseAntes = Assert.Single(calAntes.Campanhas, c => c.Campanha.DoencaAlvo == "Brucelose");
        Assert.Equal(StatusCampanhaProfilatica.Pendente, bruceloseAntes.Status);
        Assert.Equal(1, bruceloseAntes.TotalAnimaisElegiveis);

        // 6. Aplica vacina contra Brucelose e confirma status Cumprida
        var vacBrucResp = await client.PostAsJsonAsync($"/api/v1/animais/{bezerra.Id}/vacinas", new CriarRegistroVacinaRequest(
            TipoAplicacaoSanitaria.Vacina,
            "Vacina Brucelose B19",
            hoje,
            null,
            null,
            CampanhaProfilaticaId: bruceloseAntes.Campanha.Id));
        Assert.Equal(HttpStatusCode.Created, vacBrucResp.StatusCode);

        var calDepois = await client.GetFromJsonAsync<CalendarioRegionalResponseDto>($"/api/v1/vacinacao/calendario-regional?ano={hoje.Year}");
        var bruceloseDepois = Assert.Single(calDepois!.Campanhas, c => c.Campanha.DoencaAlvo == "Brucelose");
        Assert.Equal(StatusCampanhaProfilatica.Cumprida, bruceloseDepois.Status);
        Assert.Equal(1, bruceloseDepois.TotalAnimaisVacinados);
        Assert.Empty(bruceloseDepois.AnimaisPendentes);

        // 7. Lista e exclui medicamento
        var meds = await client.GetFromJsonAsync<List<RegistroAplicacaoMedicamentoDto>>($"/api/v1/animais/{bezerra.Id}/medicamentos");
        Assert.NotNull(meds);
        Assert.Single(meds!);

        var delResp = await client.DeleteAsync($"/api/v1/animais/{bezerra.Id}/medicamentos/{med.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);
    }

    /// <summary>
    /// Garante que o endpoint do catálogo de princípios ativos retorna o seed filtrado e que o envio de
    /// aplicações antiparasitárias apenas com <c>PrincipioAtivo</c> infere o grupo químico e aciona o alerta de rodízio.
    /// </summary>
    [Fact]
    public async Task CatalogoPrincipiosAtivosEInferenciaAutomatica_DevemFuncionarPontaAPonta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var client = factory.CreateClient();

        var token = await RegistrarProprietarioAsync(client, "prop.catalogo23@vetapp.test");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 1. Consulta catálogo completo e filtrado
        var catalogo = await client.GetFromJsonAsync<List<PrincipioAtivoCatalogoDto>>("/api/v1/vacinacao/principios-ativos");
        Assert.NotNull(catalogo);
        Assert.Equal(CatalogoAntiparasitariosPadrao.ObterCatalogoPadrao().Count, catalogo!.Count);

        var filtrados = await client.GetFromJsonAsync<List<PrincipioAtivoCatalogoDto>>(
            "/api/v1/vacinacao/principios-ativos?termo=amitraz&grupoQuimico=7");
        Assert.NotNull(filtrados);
        var amitraz = Assert.Single(filtrados!);
        Assert.Equal("Amitraz", amitraz.Nome);
        Assert.Equal(GrupoQuimicoAntiparasitario.Formamidinas, amitraz.GrupoQuimico);

        // 2. Cria animal e registra duas aplicações informando apenas PrincipioAtivo (sem GrupoQuimico)
        var animalResp = await client.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Novilha Ouro", EspecieAnimal.Bovino, "Nelore", IdadeMeses: 24, 130m, 380m, "Pasto", "Piquete"));
        animalResp.EnsureSuccessStatusCode();
        var animal = (await animalResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var r1Resp = await client.PostAsJsonAsync($"/api/v1/animais/{animal.Id}/vacinas", new CriarRegistroVacinaRequest(
            TipoAplicacaoSanitaria.Carrapaticida,
            "Triatox Banho",
            hoje.AddDays(-20),
            null,
            null,
            PrincipioAtivo: "Amitraz 12,5%",
            GrupoQuimico: null));
        Assert.Equal(HttpStatusCode.Created, r1Resp.StatusCode);
        var r1 = (await r1Resp.Content.ReadFromJsonAsync<RegistroVacinaDto>())!;
        Assert.Equal(GrupoQuimicoAntiparasitario.Formamidinas, r1.GrupoQuimico);

        var r2Resp = await client.PostAsJsonAsync($"/api/v1/animais/{animal.Id}/vacinas", new CriarRegistroVacinaRequest(
            TipoAplicacaoSanitaria.Carrapaticida,
            "Amitraz Pulverização",
            hoje.AddDays(-2),
            null,
            null,
            PrincipioAtivo: "Amitraz",
            GrupoQuimico: null));
        Assert.Equal(HttpStatusCode.Created, r2Resp.StatusCode);
        var r2 = (await r2Resp.Content.ReadFromJsonAsync<RegistroVacinaDto>())!;
        Assert.Equal(GrupoQuimicoAntiparasitario.Formamidinas, r2.GrupoQuimico);

        // 3. Confirma alerta de rodízio disparado automaticamente a partir da inferência
        var rodizio = await client.GetFromJsonAsync<RodizioAntiparasitarioDto>($"/api/v1/animais/{animal.Id}/rodizio-antiparasitarios");
        Assert.NotNull(rodizio);
        Assert.True(rodizio!.AlertaResistencia);
        Assert.Equal(GrupoQuimicoAntiparasitario.Formamidinas, rodizio.GrupoQuimicoRepetido);
        Assert.Equal(2, rodizio.AplicacoesConsecutivasMesmoGrupo);
        Assert.DoesNotContain(GrupoQuimicoAntiparasitario.Formamidinas, rodizio.GruposSugeridos);
        Assert.Contains(GrupoQuimicoAntiparasitario.Fenilpirazois, rodizio.GruposSugeridos);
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
