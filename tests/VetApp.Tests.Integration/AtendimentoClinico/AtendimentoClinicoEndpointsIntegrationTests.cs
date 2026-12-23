using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;
using Xunit;

namespace VetApp.Tests.Integration.AtendimentoClinico;

/// <summary>
/// Testes de integração ponta a ponta dos endpoints <c>/api/v1/atendimentos</c>,
/// validando permissão ativa via <c>Acesso</c>, persistência completa com múltiplos <c>ExameSistema</c>,
/// visibilidade do histórico pelo proprietário e bloqueio imediato após revogação.
/// </summary>
public sealed class AtendimentoClinicoEndpointsIntegrationTests
{
    /// <summary>
    /// Valida o fluxo clínico ponta a ponta: bloqueio antes da autorização, criação completa após resgate,
    /// consulta de histórico/detalhes pelo proprietário, isolamento entre proprietários e bloqueio após revogação.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoAtendimentoClinico_DeveRespeitarPermissoesEPersistirFichaCompleta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientOutroProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var authProp = await RegistrarProprietarioAsync(clientProp, "prop.clinico@vetapp.com", "João Fazenda");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);

        var authOutroProp = await RegistrarProprietarioAsync(clientOutroProp, "outro.clinico@vetapp.com", "Pedro Outro");
        clientOutroProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authOutroProp.AccessToken);

        var authVet = await RegistrarVeterinarioAsync(clientVet, "vet.clinico@vetapp.com", "Dra. Clara Vet", "88776", "GO");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        // 1. Proprietário cadastra animal.
        var animalResp = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Estrela",
            Especie: EspecieAnimal.Bovino,
            Raca: "Nelore",
            IdadeMeses: 36,
            TamanhoCm: 142m,
            PesoKg: 430m,
            Alimentacao: "Pastagem Brachiaria + sal mineral",
            AmbienteVive: "Pasto extensivo"));

        Assert.Equal(HttpStatusCode.Created, animalResp.StatusCode);
        var animal = await animalResp.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(animal);

        var requestFicha = CriarRequestFichaCompleta(animal!.Id);

        // 2. Proprietário não pode criar ficha clínica (role exclusiva de Veterinário).
        var propCriaResp = await clientProp.PostAsJsonAsync("/api/v1/atendimentos", requestFicha);
        Assert.Equal(HttpStatusCode.Forbidden, propCriaResp.StatusCode);

        // 3. Veterinário sem acesso recebe 403 Forbidden ao tentar criar ficha ou consultar histórico.
        var vetSemAcessoCriar = await clientVet.PostAsJsonAsync("/api/v1/atendimentos", requestFicha);
        Assert.Equal(HttpStatusCode.Forbidden, vetSemAcessoCriar.StatusCode);

        var vetSemAcessoHistorico = await clientVet.GetAsync($"/api/v1/atendimentos/animal/{animal.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, vetSemAcessoHistorico.StatusCode);

        // 4. Proprietário gera convite e veterinário resgata acesso.
        var conviteResp = await clientProp.PostAsJsonAsync("/api/v1/acessos/convites", new GerarConviteAcessoRequest(animal.Id));
        var convite = await conviteResp.Content.ReadFromJsonAsync<ConviteAcessoDto>();
        Assert.NotNull(convite);

        var resgateResp = await clientVet.PostAsJsonAsync("/api/v1/acessos/resgatar", new ResgatarConviteAcessoRequest(convite!.CodigoAcesso));
        Assert.Equal(HttpStatusCode.Created, resgateResp.StatusCode);
        var acesso = await resgateResp.Content.ReadFromJsonAsync<AcessoVeterinarioDto>();
        Assert.NotNull(acesso);

        // 5. Veterinário autorizado cria ficha clínica completa com múltiplos ExameSistema.
        var criacaoResp = await clientVet.PostAsJsonAsync("/api/v1/atendimentos", requestFicha);
        Assert.Equal(HttpStatusCode.Created, criacaoResp.StatusCode);
        var fichaCriada = await criacaoResp.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>();
        Assert.NotNull(fichaCriada);
        Assert.Equal("Estrela", fichaCriada!.NomeAnimal);
        Assert.Equal("João Fazenda", fichaCriada.NomeProprietario);
        Assert.Equal("Dra. Clara Vet", fichaCriada.NomeVeterinario);
        Assert.Equal("88776", fichaCriada.CrmvVeterinario);
        Assert.Equal("GO", fichaCriada.UfCrmvVeterinario);
        Assert.Equal(2, fichaCriada.ExamesSistemas.Count);

        // 6. Proprietário visualiza o histórico e os detalhes completos da ficha.
        var historicoProp = await clientProp.GetFromJsonAsync<List<AtendimentoClinicoResumoDto>>(
            $"/api/v1/atendimentos/animal/{animal.Id}");
        Assert.NotNull(historicoProp);
        Assert.Single(historicoProp!);
        Assert.Equal(fichaCriada.Id, historicoProp[0].Id);
        Assert.Equal(2, historicoProp[0].QuantidadeSistemasAvaliados);

        var detalheProp = await clientProp.GetFromJsonAsync<AtendimentoClinicoDetalheDto>(
            $"/api/v1/atendimentos/{fichaCriada.Id}");
        Assert.NotNull(detalheProp);
        Assert.Equal(fichaCriada.QueixaPrincipal, detalheProp!.QueixaPrincipal);
        Assert.Equal(2, detalheProp.ExamesSistemas.Count);

        // 6.1 Exportação em PDF (Fase 6): sem token -> 401; dono e vet autorizado -> 200 application/pdf; outro dono -> 403.
        using var clientAnonimo = factory.CreateClient();
        var anonPdf = await clientAnonimo.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}/pdf");
        Assert.Equal(HttpStatusCode.Unauthorized, anonPdf.StatusCode);

        var pdfVetResp = await clientVet.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfVetResp.StatusCode);
        Assert.Equal("application/pdf", pdfVetResp.Content.Headers.ContentType?.MediaType);
        var nomeArquivoPdf = pdfVetResp.Content.Headers.ContentDisposition?.FileNameStar
            ?? pdfVetResp.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        Assert.NotNull(nomeArquivoPdf);
        Assert.StartsWith("atendimento-estrela-", nomeArquivoPdf!);
        Assert.EndsWith(".pdf", nomeArquivoPdf!);
        var pdfBytesVet = await pdfVetResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytesVet.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytesVet, 0, 5));

        var pdfPropResp = await clientProp.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfPropResp.StatusCode);
        Assert.Equal("application/pdf", pdfPropResp.Content.Headers.ContentType?.MediaType);

        // 7. Outro proprietário é bloqueado com 403 Forbidden.
        var outroPropHistorico = await clientOutroProp.GetAsync($"/api/v1/atendimentos/animal/{animal.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, outroPropHistorico.StatusCode);

        var outroPropDetalhe = await clientOutroProp.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, outroPropDetalhe.StatusCode);

        var outroPropPdf = await clientOutroProp.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}/pdf");
        Assert.Equal(HttpStatusCode.Forbidden, outroPropPdf.StatusCode);

        // 8. Proprietário revoga acesso e veterinário é bloqueado imediatamente.
        var revogacaoResp = await clientProp.DeleteAsync($"/api/v1/acessos/{acesso!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revogacaoResp.StatusCode);

        var vetAposRevogacaoCriar = await clientVet.PostAsJsonAsync("/api/v1/atendimentos", requestFicha);
        Assert.Equal(HttpStatusCode.Forbidden, vetAposRevogacaoCriar.StatusCode);

        var vetAposRevogacaoDetalhe = await clientVet.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, vetAposRevogacaoDetalhe.StatusCode);

        var vetAposRevogacaoPdf = await clientVet.GetAsync($"/api/v1/atendimentos/{fichaCriada.Id}/pdf");
        Assert.Equal(HttpStatusCode.Forbidden, vetAposRevogacaoPdf.StatusCode);
    }

    /// <summary>
    /// Valida ponta a ponta a classificação automática de funções vitais por espécie (Bovino),
    /// preservação de sobrescrita manual e persistência de <see cref="SistemaCorporal.Reprodutor"/>.
    /// </summary>
    [Fact]
    public async Task CriarAtendimento_DeveClassificarVitaisAutomaticamentePreservarManualEPersistirReprodutor()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var authProp = await RegistrarProprietarioAsync(clientProp, "prop.vitais@vetapp.com", "Maria Fazenda");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);

        var authVet = await RegistrarVeterinarioAsync(clientVet, "vet.vitais@vetapp.com", "Dr. Lucas Vet", "54321", "MG");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        var animalResp = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Mimosa",
            Especie: EspecieAnimal.Bovino,
            Raca: "Holandesa",
            IdadeMeses: 48,
            TamanhoCm: 145m,
            PesoKg: 520m,
            Alimentacao: "Silagem",
            AmbienteVive: "Estábulo"));
        Assert.Equal(HttpStatusCode.Created, animalResp.StatusCode);
        var animal = (await animalResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var conviteResp = await clientProp.PostAsJsonAsync("/api/v1/acessos/convites", new GerarConviteAcessoRequest(animal.Id));
        var convite = (await conviteResp.Content.ReadFromJsonAsync<ConviteAcessoDto>())!;
        var resgateResp = await clientVet.PostAsJsonAsync("/api/v1/acessos/resgatar", new ResgatarConviteAcessoRequest(convite.CodigoAcesso));
        Assert.Equal(HttpStatusCode.Created, resgateResp.StatusCode);

        // Bovino: FC 92 -> Taquicardia (auto); FR 20 -> Normopneia (auto); Temp 38.5 -> manual Hipertermia (preservada).
        var request = CriarRequestFichaCompleta(animal.Id) with
        {
            FrequenciaCardiacaBpm = 92,
            ClassificacaoFC = null,
            FrequenciaRespiratoriaMpm = 20,
            ClassificacaoFR = null,
            TemperaturaCelsius = 38.5m,
            ClassificacaoTemp = ClassificacaoTemperatura.Hipertermia,
            ExamesSistemas =
            [
                new ExameSistemaRequest(SistemaCorporal.GenitoUrinario, "Normal", null, null, null),
                new ExameSistemaRequest(SistemaCorporal.Reprodutor, "Exame ginecológico sem alterações", null, "Útero simétrico", null)
            ]
        };

        var criacaoResp = await clientVet.PostAsJsonAsync("/api/v1/atendimentos", request);
        Assert.Equal(HttpStatusCode.Created, criacaoResp.StatusCode);
        var ficha = (await criacaoResp.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>())!;

        Assert.Equal(ClassificacaoFrequenciaCardiaca.Taquicardia, ficha.ClassificacaoFC);
        Assert.Equal(ClassificacaoFrequenciaRespiratoria.Normopneia, ficha.ClassificacaoFR);
        Assert.Equal(ClassificacaoTemperatura.Hipertermia, ficha.ClassificacaoTemp);
        Assert.Contains(ficha.ExamesSistemas, e => e.Sistema == SistemaCorporal.Reprodutor);
        Assert.Contains(ficha.ExamesSistemas, e => e.Sistema == SistemaCorporal.GenitoUrinario);
    }

    private static CriarAtendimentoClinicoRequest CriarRequestFichaCompleta(Guid animalId) => new(
        AnimalId: animalId,
        DataAtendimentoUtc: null,
        QueixaPrincipal: "Tosse seca e secreção nasal mucopurulenta.",
        HistoricoMedicoPregresso: "Transporte rodoviário recente há 5 dias.",
        FormaContencao: "Brete bovino",
        Temperamento: Temperamento.Docil,
        NivelConsciencia: NivelConsciencia.Apatico,
        Postura: Postura.Quadrupedal,
        EstadoNutricional: EstadoNutricional.Regular,
        FrequenciaCardiacaBpm: 76,
        ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Normocardia,
        FrequenciaRespiratoriaMpm: 42,
        ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Taquipneia,
        TemperaturaCelsius: 40.2m,
        ClassificacaoTemp: ClassificacaoTemperatura.Hipertermia,
        Hidratacao: "Leve desidratação",
        Mucosa: "Hiperêmica",
        GloboOcular: "Normal",
        Comportamento: "Quieto",
        TempoPreenchimentoCapilar: "2 segundos",
        Pulso: "Forte",
        ExamesSistemas:
        [
            new ExameSistemaRequest(
                SistemaCorporal.Respiratorio,
                "Secreção nasal bilateral",
                "Crepitações em lobo cranial",
                "Sensibilidade traqueal",
                "Submacicez ventral"),
            new ExameSistemaRequest(
                SistemaCorporal.Digestorio,
                "Abdômen simétrico",
                "2 movimentos ruminais/min",
                "Rúmen pastoso",
                null)
        ],
        SuspeitaClinica: "Broncopneumonia bacteriana bovina",
        ExamesComplementares: "Hemograma completo",
        Prognostico: "Favorável com antibioticoterapia precoce",
        PrescricaoTratamentos: "Florfenicol 20 mg/kg IM a cada 48h (2 doses) + Meloxicam 0,5 mg/kg IM dose única.");

    private static async Task<AuthResponseDto> RegistrarProprietarioAsync(HttpClient client, string email, string nome)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = nome,
            Email = email,
            Senha = "Password@123",
            Telefone = "62999990000",
            NomePropriedade = "Fazenda Modelo",
            EnderecoPropriedade = "Zona Rural",
            Cidade = "Goiânia",
            Estado = "GO"
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private static async Task<AuthResponseDto> RegistrarVeterinarioAsync(
        HttpClient client,
        string email,
        string nome,
        string crmv,
        string uf)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = nome,
            Email = email,
            Senha = "Password@123",
            Telefone = "62988881111",
            Crmv = crmv,
            UfCrmv = uf
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }
}
