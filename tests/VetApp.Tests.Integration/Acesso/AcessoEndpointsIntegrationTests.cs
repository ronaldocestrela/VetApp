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

    /// <summary>
    /// Valida níveis de permissão (SomenteLeitura bloqueia escrita em vacinas/atendimentos com 403 e PATCH libera),
    /// busca por CRMV/e-mail com concessão direta e fluxo completo de solicitação rápida → aprovação/recusa.
    /// </summary>
    [Fact]
    public async Task FluxoV2Acesso_PermissoesGranularesConcessaoDiretaESolicitacoes()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var authProp = await RegistrarProprietarioAsync(clientProp, "prop.v2@vetapp.com", "Fazendeiro V2");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);

        var authVet = await RegistrarVeterinarioAsync(clientVet, "vet.v2@vetapp.com", "Dr. Marcos V2", "88776", "GO");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        // Cadastra 2 animais
        var respA1 = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Estrela", EspecieAnimal.Bovino, "Nelore", 36, 140m, 450m, "Pasto", "Piquete 1"));
        var animal1 = (await respA1.Content.ReadFromJsonAsync<AnimalDto>())!;

        var respA2 = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Sultão", EspecieAnimal.Equino, "Crioulo", 60, 152m, 490m, "Feno", "Baia 2"));
        var animal2 = (await respA2.Content.ReadFromJsonAsync<AnimalDto>())!;

        // 1. Busca veterinário por CRMV/UF e concede acesso direto como SomenteLeitura no animal 1.
        var busca = await clientProp.GetFromJsonAsync<List<VeterinarioBuscaDto>>("/api/v1/acessos/buscar-veterinario?termo=88776/GO");
        Assert.NotNull(busca);
        Assert.Single(busca!);
        Assert.Equal("vet.v2@vetapp.com", busca[0].Email);

        var concessaoResp = await clientProp.PostAsJsonAsync(
            "/api/v1/acessos/conceder-direto",
            new ConcederAcessoDiretoRequest(animal1.Id, busca[0].VeterinarioId, NivelPermissaoAcesso.SomenteLeitura));
        Assert.Equal(HttpStatusCode.Created, concessaoResp.StatusCode);
        var acessoDireto = (await concessaoResp.Content.ReadFromJsonAsync<AcessoVeterinarioDto>())!;
        Assert.Equal(NivelPermissaoAcesso.SomenteLeitura, acessoDireto.NivelPermissao);

        // 2. Com SomenteLeitura, veterinário lê vacinas (200), mas falha ao registrar vacina (403).
        var getVacinas = await clientVet.GetAsync($"/api/v1/animais/{animal1.Id}/vacinas");
        Assert.Equal(HttpStatusCode.OK, getVacinas.StatusCode);

        var postVacinaBlocked = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}/vacinas",
            new CriarRegistroVacinaRequest(TipoAplicacaoSanitaria.Vacina, "Aftosa", new DateOnly(2026, 12, 20), null, null));
        Assert.Equal(HttpStatusCode.Forbidden, postVacinaBlocked.StatusCode);

        // 3. Proprietário promove acesso para EdicaoTotal via PATCH; escrita passa a funcionar (201).
        var patchResp = await clientProp.PatchAsJsonAsync(
            $"/api/v1/acessos/{acessoDireto.Id}/permissao",
            new AtualizarPermissaoAcessoRequest(NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.OK, patchResp.StatusCode);

        var postVacinaAllowed = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{animal1.Id}/vacinas",
            new CriarRegistroVacinaRequest(TipoAplicacaoSanitaria.Vacina, "Aftosa", new DateOnly(2026, 12, 20), null, null));
        Assert.Equal(HttpStatusCode.Created, postVacinaAllowed.StatusCode);

        // 4. Veterinário solicita acesso ao produtor por telefone (sem AnimalId específico).
        var solResp = await clientVet.PostAsJsonAsync(
            "/api/v1/acessos/solicitacoes",
            new CriarSolicitacaoAcessoRequest("(11) 99999-0001", AnimalId: null, NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.Created, solResp.StatusCode);
        var sol = (await solResp.Content.ReadFromJsonAsync<SolicitacaoAcessoDto>())!;

        var pendentes = await clientProp.GetFromJsonAsync<List<SolicitacaoAcessoDto>>("/api/v1/acessos/solicitacoes/pendentes");
        Assert.NotNull(pendentes);
        Assert.Single(pendentes!);

        // Proprietário aprova liberando apenas animal2 como SomenteLeitura.
        var aprovarResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/acessos/solicitacoes/{sol.Id}/aprovar",
            new AprovarSolicitacaoAcessoRequest(AnimalIds: [animal2.Id], NivelPermissaoAprovado: NivelPermissaoAcesso.SomenteLeitura));
        Assert.Equal(HttpStatusCode.OK, aprovarResp.StatusCode);

        var pacientes = await clientVet.GetFromJsonAsync<List<PacienteAutorizadoDto>>("/api/v1/acessos/meus-pacientes");
        Assert.NotNull(pacientes);
        Assert.Equal(2, pacientes!.Count);
        Assert.Equal(NivelPermissaoAcesso.SomenteLeitura, pacientes.Single(p => p.AnimalId == animal2.Id).NivelPermissao);

        // 5. Fluxo de recusa de nova solicitação.
        var sol2Resp = await clientVet.PostAsJsonAsync(
            "/api/v1/acessos/solicitacoes",
            new CriarSolicitacaoAcessoRequest("prop.v2@vetapp.com", AnimalId: null, NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.Created, sol2Resp.StatusCode);
        var sol2 = (await sol2Resp.Content.ReadFromJsonAsync<SolicitacaoAcessoDto>())!;

        var recusarResp = await clientProp.PostAsync($"/api/v1/acessos/solicitacoes/{sol2.Id}/recusar", null);
        Assert.Equal(HttpStatusCode.NoContent, recusarResp.StatusCode);
    }

    /// <summary>
    /// Valida o endpoint <c>GET /api/v1/acessos/meus-pacientes/por-propriedade</c>:
    /// agrupamento por propriedade com cidade/UF, contagem de animais, pendências sanitárias,
    /// último atendimento clínico e restrição de acesso por role.
    /// </summary>
    [Fact]
    public async Task ListarMeusPacientesPorPropriedade_DeveAgruparPropriedadesComContadoresERestringirRole()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp1 = factory.CreateClient();
        using var clientProp2 = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var authProp1 = await RegistrarProprietarioComLocalizacaoAsync(
            clientProp1, "prop1.multi@vetapp.com", "fazendeiro Um", "11977770001", "Fazenda Bela Vista", "Uberaba", "MG");
        clientProp1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp1.AccessToken);

        var authProp2 = await RegistrarProprietarioComLocalizacaoAsync(
            clientProp2, "prop2.multi@vetapp.com", "Fazendeira Dois", "11977770002", "Haras Horizonte", "Campinas", "SP");
        clientProp2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp2.AccessToken);

        var authVet = await RegistrarVeterinarioAsync(clientVet, "vet.multi@vetapp.com", "Dr. Lucas Vet", "88990", "MG");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        // Proprietário não pode acessar endpoint exclusivo de veterinário (403).
        var forbiddenProp = await clientProp1.GetAsync("/api/v1/acessos/meus-pacientes/por-propriedade");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenProp.StatusCode);

        // Cadastra animais nas duas propriedades.
        var a1 = (await (await clientProp1.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Trovão", EspecieAnimal.Equino, "Mangalarga", 48, 155m, 480m, "Pasto", "Baia"))).Content.ReadFromJsonAsync<AnimalDto>())!;
        var a2 = (await (await clientProp1.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Estrela", EspecieAnimal.Bovino, "Nelore", 36, 140m, 420m, "Pasto", "Piquete"))).Content.ReadFromJsonAsync<AnimalDto>())!;
        var a3 = (await (await clientProp2.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Brisa", EspecieAnimal.Caprino, "Saanen", 24, 80m, 60m, "Feno", "Aprisco"))).Content.ReadFromJsonAsync<AnimalDto>())!;

        // Concede acesso direto ao veterinário.
        await clientProp1.PostAsJsonAsync("/api/v1/acessos/conceder-direto",
            new ConcederAcessoDiretoRequest(a1.Id, authVet.Usuario.Id, NivelPermissaoAcesso.EdicaoTotal));
        await clientProp1.PostAsJsonAsync("/api/v1/acessos/conceder-direto",
            new ConcederAcessoDiretoRequest(a2.Id, authVet.Usuario.Id, NivelPermissaoAcesso.SomenteLeitura));
        await clientProp2.PostAsJsonAsync("/api/v1/acessos/conceder-direto",
            new ConcederAcessoDiretoRequest(a3.Id, authVet.Usuario.Id, NivelPermissaoAcesso.EdicaoTotal));

        // Registra vacina vencida em a1 e vacina próxima do vencimento em a2.
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var vacVencidaResp = await clientProp1.PostAsJsonAsync(
            $"/api/v1/animais/{a1.Id}/vacinas",
            new CriarRegistroVacinaRequest(TipoAplicacaoSanitaria.Vacina, "Raiva", hoje.AddDays(-60), hoje.AddDays(-5), null));
        Assert.Equal(HttpStatusCode.Created, vacVencidaResp.StatusCode);

        var vacProximaResp = await clientProp1.PostAsJsonAsync(
            $"/api/v1/animais/{a2.Id}/vacinas",
            new CriarRegistroVacinaRequest(TipoAplicacaoSanitaria.Vermifugo, "Ivermectina", hoje.AddDays(-20), hoje.AddDays(10), null));
        Assert.Equal(HttpStatusCode.Created, vacProximaResp.StatusCode);

        // Registra atendimento clínico em a1.
        var dataAtendimento = DateTime.UtcNow.AddHours(-2);
        var atendResp = await clientVet.PostAsJsonAsync(
            "/api/v1/atendimentos",
            new VetApp.Shared.Contracts.AtendimentoClinico.CriarAtendimentoClinicoRequest(
                AnimalId: a1.Id,
                DataAtendimentoUtc: dataAtendimento,
                QueixaPrincipal: "Revisão periódica de rotina",
                HistoricoMedicoPregresso: null,
                FormaContencao: "Cabresto",
                Temperamento: null,
                NivelConsciencia: null,
                Postura: null,
                EstadoNutricional: null,
                FrequenciaCardiacaBpm: 36,
                ClassificacaoFC: null,
                FrequenciaRespiratoriaMpm: 12,
                ClassificacaoFR: null,
                TemperaturaCelsius: 37.8m,
                ClassificacaoTemp: null,
                Hidratacao: null,
                Mucosa: null,
                GloboOcular: null,
                Comportamento: null,
                TempoPreenchimentoCapilar: null,
                Pulso: null,
                ExamesSistemas: null,
                SuspeitaClinica: "Animal saudável",
                ExamesComplementares: null,
                Prognostico: null,
                PrescricaoTratamentos: null));
        Assert.Equal(HttpStatusCode.Created, atendResp.StatusCode);

        var resp = await clientVet.GetAsync("/api/v1/acessos/meus-pacientes/por-propriedade");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var propriedades = await resp.Content.ReadFromJsonAsync<List<PropriedadePacientesDto>>();
        Assert.NotNull(propriedades);
        Assert.Equal(2, propriedades!.Count);

        var fazenda = propriedades[0];
        Assert.Equal("Fazenda Bela Vista", fazenda.NomePropriedade);
        Assert.Equal("Uberaba", fazenda.Cidade);
        Assert.Equal("MG", fazenda.Estado);
        Assert.Equal(2, fazenda.TotalAnimais);
        Assert.Equal(1, fazenda.TotalVacinasVencidas);
        Assert.Equal(1, fazenda.TotalVacinasProximas);
        Assert.Equal(2, fazenda.TotalPendenciasSanitarias);
        Assert.NotNull(fazenda.UltimoAtendimentoUtc);
        Assert.Equal(2, fazenda.Animais.Count);

        var haras = propriedades[1];
        Assert.Equal("Haras Horizonte", haras.NomePropriedade);
        Assert.Equal("Campinas", haras.Cidade);
        Assert.Equal("SP", haras.Estado);
        Assert.Equal(1, haras.TotalAnimais);
        Assert.Equal(0, haras.TotalPendenciasSanitarias);
        Assert.Null(haras.UltimoAtendimentoUtc);
    }

    private static async Task<AuthResponseDto> RegistrarProprietarioComLocalizacaoAsync(
        HttpClient client,
        string email,
        string nome,
        string telefone,
        string nomePropriedade,
        string cidade,
        string estado)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = nome,
            Email = email,
            Telefone = telefone,
            Senha = "Password123",
            NomePropriedade = nomePropriedade,
            Cidade = cidade,
            Estado = estado
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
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
