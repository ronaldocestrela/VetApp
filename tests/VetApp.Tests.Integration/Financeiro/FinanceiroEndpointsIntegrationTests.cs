using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetApp.Modules.Identidade.Data;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Tests.Integration.Infrastructure;
using Xunit;

namespace VetApp.Tests.Integration.Financeiro;

/// <summary>
/// Testes de integração ponta a ponta para os endpoints do módulo <c>Financeiro</c>, cadastro de Pix
/// e geração do PDF da ficha clínica contendo o resumo financeiro da visita.
/// </summary>
public sealed class FinanceiroEndpointsIntegrationTests
{
    /// <summary>
    /// Valida criação de lançamentos diretos e rateados em lote, cálculo do custo consolidado por animal,
    /// cadastro de dados Pix do veterinário, salvamento do resumo financeiro da visita e geração do PDF.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoFinanceiro_RateioLoteEPdfComPix_DeveFuncionarPontaAPonta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        // 1. Registrar proprietário e veterinário
        var regProp = await clientProp.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Fazendeiro Financeiro",
            Email = "prop.fin@vetporte.com.br",
            Telefone = "62999990001",
            Senha = "Password123",
            NomePropriedade = "Fazenda Ouro Verde"
        });
        Assert.Equal(HttpStatusCode.Created, regProp.StatusCode);
        var authProp = await regProp.Content.ReadFromJsonAsync<AuthResponseDto>();
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp!.AccessToken);

        var regVet = await clientVet.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dr. Marcos Pix",
            Email = "vet.pix@vetporte.com.br",
            Telefone = "62999990002",
            Senha = "Password123",
            Crmv = "55123",
            UfCrmv = "GO"
        });
        Assert.Equal(HttpStatusCode.Created, regVet.StatusCode);
        var authVet = await regVet.Content.ReadFromJsonAsync<AuthResponseDto>();
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet!.AccessToken);

        // 2. Criar 2 animais e um lote com ambos
        var a1Resp = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Boi Alpha",
            Especie: EspecieAnimal.Bovino,
            Raca: "Nelore",
            IdadeMeses: 24,
            TamanhoCm: null,
            PesoKg: 480m,
            Alimentacao: null,
            AmbienteVive: null));
        Assert.Equal(HttpStatusCode.Created, a1Resp.StatusCode);
        var animal1 = await a1Resp.Content.ReadFromJsonAsync<AnimalDto>();

        var a2Resp = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Boi Beta",
            Especie: EspecieAnimal.Bovino,
            Raca: "Nelore",
            IdadeMeses: 22,
            TamanhoCm: null,
            PesoKg: 450m,
            Alimentacao: null,
            AmbienteVive: null));
        Assert.Equal(HttpStatusCode.Created, a2Resp.StatusCode);
        var animal2 = await a2Resp.Content.ReadFromJsonAsync<AnimalDto>();

        var loteResp = await clientProp.PostAsJsonAsync("/api/v1/lotes", new CriarLoteRequest(
            Nome: "Lote Engorda 1",
            PiqueteLocalizacao: "Piquete Norte"));
        Assert.Equal(HttpStatusCode.Created, loteResp.StatusCode);
        var lote = await loteResp.Content.ReadFromJsonAsync<LoteDto>();

        var addAnimaisLote = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote!.Id}/animais",
            new GerenciarAnimaisLoteRequest([animal1!.Id, animal2!.Id]));
        Assert.Equal(HttpStatusCode.OK, addAnimaisLote.StatusCode);

        // 3. Lançar custo direto para animal1 (R$ 100) + custo rateado no lote (R$ 600 / 2 = R$ 300)
        var lancDiretoResp = await clientProp.PostAsJsonAsync("/api/v1/financeiro/lancamentos", new CriarLancamentoCustoRequest
        {
            AnimalId = animal1.Id,
            Categoria = CategoriaCusto.Medicamento,
            Descricao = "Vacina individual",
            Valor = 100m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = false
        });
        Assert.Equal(HttpStatusCode.Created, lancDiretoResp.StatusCode);

        var lancLoteResp = await clientProp.PostAsJsonAsync("/api/v1/financeiro/lancamentos", new CriarLancamentoCustoRequest
        {
            LoteId = lote.Id,
            Categoria = CategoriaCusto.RacaoAlimentacao,
            Descricao = "Ração concentrada",
            Valor = 600m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = true
        });
        Assert.Equal(HttpStatusCode.Created, lancLoteResp.StatusCode);

        var custoAnimal = await clientProp.GetFromJsonAsync<CustoAnimalResumoDto>($"/api/v1/financeiro/custo-animal/{animal1.Id}");
        Assert.NotNull(custoAnimal);
        Assert.Equal(100m, custoAnimal!.TotalCustosDiretos);
        Assert.Equal(300m, custoAnimal.TotalCustosRateadosLote);
        Assert.Equal(400m, custoAnimal.CustoTotal);

        // 4. Veterinário cadastra chave Pix e gera resumo financeiro da visita + PDF
        var pixResp = await clientVet.PutAsJsonAsync("/api/v1/auth/veterinario/pix", new AtualizarDadosPixVeterinarioRequest
        {
            ChavePix = "vet.pix@vetporte.com.br",
            NomeBeneficiarioPix = "Dr. Marcos Pix",
            CidadePix = "Goiania"
        });
        Assert.Equal(HttpStatusCode.OK, pixResp.StatusCode);

        // Conceder acesso ao veterinário para criar atendimento clínico
        var concederResp = await clientProp.PostAsJsonAsync("/api/v1/acessos/conceder-direto", new VetApp.Shared.Contracts.Acesso.ConcederAcessoDiretoRequest(
            AnimalId: animal1.Id,
            VeterinarioId: authVet.Usuario.Id,
            NivelPermissao: VetApp.Shared.Contracts.Acesso.NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.Created, concederResp.StatusCode);

        var atendimentoResp = await clientVet.PostAsJsonAsync("/api/v1/atendimentos", new CriarAtendimentoClinicoRequest(
            AnimalId: animal1.Id,
            DataAtendimentoUtc: null,
            QueixaPrincipal: "Avaliação de rotina do lote",
            HistoricoMedicoPregresso: null,
            FormaContencao: "Tronco",
            Temperamento: null,
            NivelConsciencia: null,
            Postura: null,
            EstadoNutricional: null,
            FrequenciaCardiacaBpm: 72,
            ClassificacaoFC: null,
            FrequenciaRespiratoriaMpm: 24,
            ClassificacaoFR: null,
            TemperaturaCelsius: 38.6m,
            ClassificacaoTemp: null,
            Hidratacao: null,
            Mucosa: null,
            GloboOcular: null,
            Comportamento: null,
            TempoPreenchimentoCapilar: "2s",
            Pulso: null,
            ExamesSistemas: null,
            SuspeitaClinica: "Hígido",
            ExamesComplementares: null,
            Prognostico: "Favorável",
            PrescricaoTratamentos: "Manter manejo nutricional."));
        Assert.Equal(HttpStatusCode.Created, atendimentoResp.StatusCode);
        var atendimento = await atendimentoResp.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>();

        var resumoVisitaResp = await clientVet.PutAsJsonAsync(
            $"/api/v1/financeiro/visitas/{atendimento!.Id}",
            new SalvarResumoFinanceiroVisitaRequest
            {
                ValorConsulta = 350m,
                ValorMedicacoes = 100m,
                ValorDeslocamento = 50m,
                Desconto = 20m,
                ObservacoesPagamento = "Pix em até 24h",
                IncluirNoPdf = true
            });
        Assert.Equal(HttpStatusCode.OK, resumoVisitaResp.StatusCode);
        var resumoVisita = await resumoVisitaResp.Content.ReadFromJsonAsync<ResumoFinanceiroVisitaDto>();
        Assert.Equal(480m, resumoVisita!.ValorTotal);
        Assert.NotNull(resumoVisita.DadosPix?.PayloadCopiaECola);

        // Baixar PDF da ficha clínica e validar retorno application/pdf válido
        var pdfResp = await clientVet.GetAsync($"/api/v1/atendimentos/{atendimento.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 1000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 4));

        // Validar resumo da propriedade com agregação PorLote e CRUD completo (PUT e DELETE)
        var resumoProp = await clientProp.GetFromJsonAsync<ResumoPropriedadeFinanceiroDto>("/api/v1/financeiro/resumo-propriedade");
        Assert.NotNull(resumoProp);
        Assert.Equal(700m, resumoProp!.TotalGeral);
        Assert.NotNull(resumoProp.PorLote);
        Assert.Single(resumoProp.PorLote!);
        Assert.Equal(lote.Id, resumoProp.PorLote![0].LoteId);
        Assert.Equal(300m, resumoProp.PorLote[0].CustoRateadoPorCabeca);

        var lancDiretoDto = await lancDiretoResp.Content.ReadFromJsonAsync<LancamentoCustoDto>();
        var putResp = await clientProp.PutAsJsonAsync($"/api/v1/financeiro/lancamentos/{lancDiretoDto!.Id}", new AtualizarLancamentoCustoRequest
        {
            AnimalId = animal1.Id,
            Categoria = CategoriaCusto.Exame,
            Descricao = "Vacina individual revisada",
            Valor = 150m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = false
        });
        Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);
        var lancAtualizado = await putResp.Content.ReadFromJsonAsync<LancamentoCustoDto>();
        Assert.Equal(150m, lancAtualizado!.Valor);

        var deleteResp = await clientProp.DeleteAsync($"/api/v1/financeiro/lancamentos/{lancDiretoDto.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Validar isolamento multi-tenant: outro proprietário e outro veterinário não podem acessar lote/visita alheios
        using var clientProp2 = factory.CreateClient();
        var regProp2 = await clientProp2.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Outro Produtor",
            Email = "prop2.fin@vetporte.com.br",
            Telefone = "62999990003",
            Senha = "Password123",
            NomePropriedade = "Fazenda Vizinha"
        });
        Assert.Equal(HttpStatusCode.Created, regProp2.StatusCode);
        var authProp2 = await regProp2.Content.ReadFromJsonAsync<AuthResponseDto>();
        clientProp2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp2!.AccessToken);

        var lancLoteAlheio = await clientProp2.PostAsJsonAsync("/api/v1/financeiro/lancamentos", new CriarLancamentoCustoRequest
        {
            LoteId = lote.Id,
            Categoria = CategoriaCusto.Insumo,
            Descricao = "Tentativa em lote de terceiro",
            Valor = 200m,
            DataLancamento = new DateOnly(2026, 12, 22),
            RatearPorLote = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, lancLoteAlheio.StatusCode);

        var visitaOutroProp = await clientProp2.GetAsync($"/api/v1/financeiro/visitas/{atendimento.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, visitaOutroProp.StatusCode);

        using var clientVet2 = factory.CreateClient();
        var regVet2 = await clientVet2.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dra. Julia Terceira",
            Email = "vet2.fin@vetporte.com.br",
            Telefone = "62999990004",
            Senha = "Password123",
            Crmv = "99123",
            UfCrmv = "GO"
        });
        Assert.Equal(HttpStatusCode.Created, regVet2.StatusCode);
        var authVet2 = await regVet2.Content.ReadFromJsonAsync<AuthResponseDto>();
        clientVet2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet2!.AccessToken);

        var visitaOutroVet = await clientVet2.PutAsJsonAsync($"/api/v1/financeiro/visitas/{atendimento.Id}", new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 999m
        });
        Assert.Equal(HttpStatusCode.Forbidden, visitaOutroVet.StatusCode);

        // Atualizar IncluirNoPdf = false e confirmar geração de PDF menor (sem bloco financeiro)
        var desabilitarPdfResp = await clientVet.PutAsJsonAsync($"/api/v1/financeiro/visitas/{atendimento.Id}", new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 350m,
            ValorMedicacoes = 100m,
            ValorDeslocamento = 50m,
            Desconto = 20m,
            IncluirNoPdf = false
        });
        Assert.Equal(HttpStatusCode.OK, desabilitarPdfResp.StatusCode);

        var pdfSemFinResp = await clientVet.GetAsync($"/api/v1/atendimentos/{atendimento.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfSemFinResp.StatusCode);
        var pdfSemFinBytes = await pdfSemFinResp.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdfSemFinBytes, 0, 4));
        Assert.True(pdfBytes.Length > pdfSemFinBytes.Length);
    }
}
