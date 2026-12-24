using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Tests.E2E.Infrastructure;

namespace VetApp.Tests.E2E.Campo;

/// <summary>
/// Suíte E2E Mobile PWA (Playwright + xUnit) que valida integralmente as 8 etapas da Fase 6.2 de
/// <c>docs/roadmaps/v2_roadmap.md</c> diretamente na UI Blazor WebAssembly em viewport móvel (<c>390x844</c>)
/// contra a stack real Docker Compose (SQL Server 2025 + MinIO + VetApp.Api + VetApp.Client/Caddy).
/// </summary>
[Trait("Category", "E2E")]
public sealed class FluxoCampoV2MobilePwaE2eTests : IClassFixture<MobilePwaBrowserFixture>
{
    private readonly MobilePwaBrowserFixture _fixture;

    /// <summary>
    /// Inicializa a suíte com a fixture compartilhada de navegador mobile Playwright.
    /// </summary>
    /// <param name="fixture">Fixture que gerencia o Chromium mobile e o healthcheck da stack E2E.</param>
    public FluxoCampoV2MobilePwaE2eTests(MobilePwaBrowserFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Executa a jornada de campo completa da V2 em 8 etapas utilizando dois contextos móveis isolados
    /// (Proprietário e Veterinário), incluindo persistência real em SQL Server 2025, MinIO e fila offline SQLite WASM.
    /// </summary>
    [E2eFact]
    public async Task FluxoCompletoDeCampoV2_MobilePwa_TodasAsOitoEtapasDevemPassar()
    {
        var sufixo = Guid.NewGuid().ToString("N")[..8];
        var emailProp = $"prop.e2e.{sufixo}@vetapp.test";
        var emailVet = $"vet.e2e.{sufixo}@vetapp.test";
        var crmvVet = $"8{sufixo[..5].ToUpperInvariant()}";
        const string senhaPadrao = "SenhaForte123";

        await using var ctxProp = await _fixture.CreateMobileContextAsync();
        await using var ctxVet = await _fixture.CreateMobileContextAsync();
        var pageProp = await ctxProp.NewPageAsync();
        var pageVet = await ctxVet.NewPageAsync();

        try
        {
            // =========================================================================
            // ETAPA 1: Cadastro de Proprietário e Veterinário + Banner Trial 14 dias
            // =========================================================================
            await CadastrarProprietarioViaUiAsync(pageProp, $"Fazendeiro E2E {sufixo}", emailProp, senhaPadrao);
            await ValidarBannerTrial14DiasAsync(pageProp);

            await CadastrarVeterinarioViaUiAsync(pageVet, $"Dra. Campo E2E {sufixo}", emailVet, senhaPadrao, crmvVet, "GO");
            await ValidarBannerTrial14DiasAsync(pageVet);

            // Recupera tokens JWT autenticados no LocalStorage para checagens complementares de contratos/PDF/MinIO
            var tokenProp = await ObterTokenLocalStorageAsync(pageProp);
            var tokenVet = await ObterTokenLocalStorageAsync(pageVet);
            using var apiProp = CriarHttpClientAutenticado(tokenProp);
            using var apiVet = CriarHttpClientAutenticado(tokenVet);

            // =========================================================================
            // ETAPA 2: Assinatura Visual (<canvas> -> MinIO) e Chave Pix do Veterinário
            // =========================================================================
            await pageVet.GotoAsync("/perfil");
            await pageVet.Locator("#vetapp-signature-canvas").WaitForAsync();

            var canvasBox = await pageVet.Locator("#vetapp-signature-canvas").BoundingBoxAsync();
            Assert.NotNull(canvasBox);

            // Desenha traço real no <canvas> simulando rubrica em tela sensível ao toque
            await pageVet.Mouse.MoveAsync(canvasBox!.X + 30, canvasBox.Y + 60);
            await pageVet.Mouse.DownAsync();
            await pageVet.Mouse.MoveAsync(canvasBox.X + 140, canvasBox.Y + 95, new MouseMoveOptions { Steps = 8 });
            await pageVet.Mouse.MoveAsync(canvasBox.X + 240, canvasBox.Y + 55, new MouseMoveOptions { Steps = 8 });
            await pageVet.Mouse.UpAsync();

            await pageVet.GetByRole(AriaRole.Button, new() { Name = "Salvar Rubrica Desenhada" }).ClickAsync();
            await pageVet.GetByText("Rubrica cadastrada").WaitForAsync();

            // Preenche e salva dados Pix na tela de perfil
            await pageVet.Locator("input[maxlength='150']").Nth(0).FillAsync(emailVet);
            await pageVet.Locator("input[maxlength='150']").Nth(1).FillAsync($"Dra Campo E2E {sufixo}");
            await pageVet.Locator("input[maxlength='60']").FillAsync("Goiania");
            await pageVet.GetByRole(AriaRole.Button, new() { Name = "Salvar Dados Pix" }).ClickAsync();
            await pageVet.GetByText("Pix configurado").WaitForAsync();

            // =========================================================================
            // ETAPA 3: Cadastro de Animais, QR Code (/a/{id}) -> Solicitação -> Aprovação
            // =========================================================================
            var egua = await CriarAnimalApiAsync(apiProp, new CriarAnimalRequest(
                Nome: $"Estrela E2E {sufixo}",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 60,
                TamanhoCm: 154m,
                PesoKg: 460m,
                Alimentacao: "Feno e ração",
                AmbienteVive: "Baia e piquete",
                NomePaiExterno: "Soberano E2E",
                LinhagemGenetica: "Marcha Picada"));

            var garanhao = await CriarAnimalApiAsync(apiProp, new CriarAnimalRequest(
                Nome: $"Tornado E2E {sufixo}",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 72,
                TamanhoCm: 158m,
                PesoKg: 500m,
                Alimentacao: "Feno e ração",
                AmbienteVive: "Baia"));

            var potro = await CriarAnimalApiAsync(apiProp, new CriarAnimalRequest(
                Nome: $"Cometa E2E {sufixo}",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 7,
                TamanhoCm: 118m,
                PesoKg: 205m,
                Alimentacao: "Pasto",
                AmbienteVive: "Piquete maternidade",
                PesoNascimentoKg: 45m,
                DataNascimento: DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-7)),
                PesoDesmamaKg: 205m,
                DataDesmama: DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1))));

            // Veterinário lê QR Code individual (/a/{animalId}) sem acesso -> tela restrita -> solicita acesso
            await pageVet.GotoAsync($"/a/{egua.Id}");
            await pageVet.GetByText("Acesso restrito:").WaitForAsync();
            await pageVet.GetByRole(AriaRole.Button, new() { Name = "Solicitar Acesso ao Proprietário" }).ClickAsync();
            await pageVet.GetByText("Solicitação enviada com sucesso!").WaitForAsync();

            // Proprietário aprova com nível EdicaoTotal (padrão do dropdown) em /acessos/solicitacoes
            await pageProp.GotoAsync("/acessos/solicitacoes");
            await pageProp.GetByText($"Dra. Campo E2E {sufixo}").WaitForAsync();
            await pageProp.GetByRole(AriaRole.Button, new() { Name = "Aprovar Acesso" }).First.ClickAsync();
            await pageProp.GetByText("Nenhuma solicitação de acesso pendente no momento.").WaitForAsync();

            // Veterinário confirma propriedade listada no Painel Multi-Propriedades (/propriedades)
            await pageVet.GotoAsync("/propriedades");
            await pageVet.GetByText($"Fazenda E2E {sufixo}").WaitForAsync();

            // =========================================================================
            // ETAPA 4: Lote/Piquete, Offline SQLite WASM, Sincronização, GMD e Carência
            // =========================================================================
            await pageProp.GotoAsync("/lotes");
            await pageProp.GetByRole(AriaRole.Button, new() { Name = "Novo Lote" }).ClickAsync();
            await pageProp.GetByPlaceholder("Ex.: Lote Engorda 01").FillAsync($"Lote Matrizes {sufixo}");
            await pageProp.GetByPlaceholder("Ex.: Pasto Norte — Piquete 3").FillAsync("Piquete 03");
            await pageProp.GetByRole(AriaRole.Button, new() { Name = "Salvar Lote" }).ClickAsync();
            await pageProp.GetByText($"Lote Matrizes {sufixo}").WaitForAsync();

            var lotes = await apiProp.GetFromJsonAsync<List<LoteDto>>("/api/v1/lotes");
            var lote = Assert.Single(lotes!, l => l.Nome == $"Lote Matrizes {sufixo}");

            var addResp = await apiProp.PostAsJsonAsync($"/api/v1/lotes/{lote.Id}/animais", new GerenciarAnimaisLoteRequest([egua.Id]));
            Assert.Equal(HttpStatusCode.OK, addResp.StatusCode);

            var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
            var vacLoteResp = await apiProp.PostAsJsonAsync(
                $"/api/v1/lotes/{lote.Id}/aplicar-sanitario",
                new AplicarSanitarioLoteRequest(
                    TipoAplicacaoSanitaria.Vermifugo,
                    "Ivermectina E2E",
                    hoje.AddDays(-1),
                    PrincipioAtivo: "Ivermectina",
                    CarenciaCarneDias: 28));
            Assert.Equal(HttpStatusCode.Created, vacLoteResp.StatusCode);

            // Pesagem inicial online (para gerar curva GMD com 2 pontos)
            var pesagemInicialResp = await apiProp.PostAsJsonAsync(
                $"/api/v1/lotes/{lote.Id}/registrar-pesagens",
                new RegistrarPesagensLoteRequest(
                    DataPesagem: hoje.AddDays(-15),
                    PesagensIndividuais: [new PesagemAnimalLoteItemRequest(egua.Id, 460m, "Pesagem inicial E2E")]));
            Assert.Equal(HttpStatusCode.Created, pesagemInicialResp.StatusCode);

            // Abre tela de Pesagens/GMD no mobile do veterinário, entra em MODO OFFLINE e salva na fila SQLite WASM
            await pageVet.GotoAsync($"/animais/{egua.Id}/pesagens");
            await pageVet.GetByText("Pesagens e Curva GMD").WaitForAsync();

            await ctxVet.SetOfflineAsync(true);
            await pageVet.EvaluateAsync("() => window.dispatchEvent(new Event('offline'))");
            await pageVet.GetByText("Offline", new() { Exact = true }).WaitForAsync();

            // Preenche nova pesagem offline (475 kg) e envia para a fila SQLite WASM
            await pageVet.Locator("input.rz-spinner-input, input[inputmode='decimal']").First.FillAsync("475");
            await pageVet.GetByRole(AriaRole.Button, new() { Name = "Registrar Pesagem" }).ClickAsync();
            await pageVet.GetByText("Pesagens Offline Pendentes (1)").WaitForAsync();

            // Volta ONLINE e valida sincronização automática idempotente
            await ctxVet.SetOfflineAsync(false);
            await pageVet.EvaluateAsync("() => window.dispatchEvent(new Event('online'))");
            await pageVet.GetByText("Online", new() { Exact = true }).WaitForAsync();

            // Dispara ou aguarda a sincronização esvaziar a fila pendente e renderizar a curva GMD
            var syncButton = pageVet.GetByRole(AriaRole.Button, new() { Name = "Sincronizar Agora" });
            if (await syncButton.IsVisibleAsync())
            {
                await syncButton.ClickAsync();
            }

            await pageVet.Locator("text=Pesagens Offline Pendentes").WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 20_000
            });

            var curvaGmd = await apiVet.GetFromJsonAsync<CurvaGmdResponseDto>($"/api/v1/animais/{egua.Id}/gmd");
            Assert.NotNull(curvaGmd);
            Assert.Equal(2, curvaGmd!.Pontos.Count);
            Assert.True(curvaGmd.GmdMedioPeriodoKgPorDia > 0m);

            // =========================================================================
            // ETAPA 5: Reprodução, Pedigree, Identificadores, Exames MinIO e QR Code
            // =========================================================================
            var iaResp = await apiVet.PostAsJsonAsync(
                "/api/v1/reproducao/eventos",
                new CriarEventoReprodutivoRequest(
                    egua.Id,
                    TipoEventoReprodutivo.InseminacaoArtificial,
                    hoje.AddDays(-320),
                    AnimalReprodutorId: garanhao.Id));
            Assert.Equal(HttpStatusCode.Created, iaResp.StatusCode);

            var partoResp = await apiVet.PostAsJsonAsync(
                "/api/v1/reproducao/eventos",
                new CriarEventoReprodutivoRequest(
                    egua.Id,
                    TipoEventoReprodutivo.Parto,
                    hoje,
                    AnimalReprodutorId: garanhao.Id,
                    AnimalCriaId: potro.Id));
            Assert.Equal(HttpStatusCode.Created, partoResp.StatusCode);

            var identResp = await apiVet.PostAsJsonAsync(
                $"/api/v1/animais/{egua.Id}/identificadores",
                new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.ChipRfid, $"982000{sufixo}"));
            Assert.Equal(HttpStatusCode.Created, identResp.StatusCode);

            await UploadDocumentoOficialAsync(apiVet, egua.Id, TipoDocumentoSanitarioOficial.ExameAie, $"AIE-{sufixo}", hoje, hoje.AddDays(60));
            await UploadDocumentoOficialAsync(apiVet, egua.Id, TipoDocumentoSanitarioOficial.ExameMormo, $"MORMO-{sufixo}", hoje, hoje.AddDays(60));

            // Lê QR Code /a/{id} agora autorizado -> redireciona automaticamente para /animais/{id}/ficha com alerta de carência
            await pageVet.GotoAsync($"/a/{egua.Id}");
            await pageVet.WaitForURLAsync($"**/animais/{egua.Id}/ficha");
            await pageVet.GetByText($"Estrela E2E {sufixo}").WaitForAsync();
            await pageVet.GetByText("Ivermectina E2E").WaitForAsync();

            // Confirma página de Reprodução carregada na UI
            await pageVet.GotoAsync($"/animais/{egua.Id}/reproducao");
            await pageVet.GetByText("Inseminação Artificial").WaitForAsync();

            // =========================================================================
            // ETAPA 6: Ficha Clínica (Voz/Vitais/Dosagem), Resumo Pix, PDF e Verificação
            // =========================================================================
            await pageVet.GotoAsync($"/pacientes/{egua.Id}/novo-atendimento");
            await pageVet.GetByText("Ficha de Atendimento Clínico").WaitForAsync();
            await pageVet.GetByText("Ivermectina E2E").WaitForAsync();

            // Valida Calculadora de Dosagem na rota dedicada (100% offline-ready)
            await pageVet.GotoAsync("/calculadora-dosagem");
            await pageVet.GetByText("Calculadora de Dosagem").WaitForAsync();

            // Registra atendimento com classificação automática de vitais + resumo financeiro Pix + receita em PDF
            var atendimentoResp = await apiVet.PostAsJsonAsync(
                "/api/v1/atendimentos",
                new CriarAtendimentoClinicoRequest(
                    AnimalId: egua.Id,
                    DataAtendimentoUtc: null,
                    QueixaPrincipal: "Avaliação pós-parto E2E mobile.",
                    HistoricoMedicoPregresso: "Parto eutócico.",
                    FormaContencao: "Cabresto em baia.",
                    Temperamento: Temperamento.Docil,
                    NivelConsciencia: NivelConsciencia.Alerta,
                    Postura: Postura.Quadrupedal,
                    EstadoNutricional: EstadoNutricional.Regular,
                    FrequenciaCardiacaBpm: 36,
                    ClassificacaoFC: null,
                    FrequenciaRespiratoriaMpm: 14,
                    ClassificacaoFR: null,
                    TemperaturaCelsius: 37.9m,
                    ClassificacaoTemp: null,
                    Hidratacao: "Normal",
                    Mucosa: "Rósea úmida",
                    GloboOcular: "Normal",
                    Comportamento: "Calmo",
                    TempoPreenchimentoCapilar: "2s",
                    Pulso: "Forte e regular",
                    ExamesSistemas:
                    [
                        new ExameSistemaRequest(SistemaCorporal.Reprodutor, "Involução uterina normal.", null, null, null)
                    ],
                    SuspeitaClinica: "Puerpério fisiológico",
                    ExamesComplementares: "Hemograma",
                    Prognostico: "Favorável",
                    PrescricaoTratamentos: "Flunixin meglumine 10,45 mL IV."));
            Assert.Equal(HttpStatusCode.Created, atendimentoResp.StatusCode);
            var atendimento = (await atendimentoResp.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>())!;

            var resumoFinResp = await apiVet.PutAsJsonAsync(
                $"/api/v1/financeiro/visitas/{atendimento.Id}",
                new SalvarResumoFinanceiroVisitaRequest
                {
                    ValorConsulta = 350m,
                    ValorMedicacoes = 100m,
                    ValorDeslocamento = 50m,
                    Desconto = 0m,
                    ObservacoesPagamento = "Pix em até 24h",
                    IncluirNoPdf = true
                });
            Assert.Equal(HttpStatusCode.OK, resumoFinResp.StatusCode);

            var pdfFichaResp = await apiVet.GetAsync($"/api/v1/atendimentos/{atendimento.Id}/pdf");
            Assert.Equal(HttpStatusCode.OK, pdfFichaResp.StatusCode);
            var pdfFichaBytes = await pdfFichaResp.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfFichaBytes, 0, 5));

            var receitaResp = await apiVet.PostAsJsonAsync(
                "/api/v1/documentos-clinicos",
                new EmitirDocumentoClinicoRequest
                {
                    AtendimentoId = atendimento.Id,
                    AnimalId = egua.Id,
                    Tipo = TipoDocumentoClinico.Receita,
                    Receita = new ConteudoReceitaDto
                    {
                        Itens =
                        [
                            new ItemPrescricaoReceitaDto
                            {
                                Medicamento = "Flunixin meglumine 50 mg/mL",
                                Dosagem = "10,45 mL IV",
                                Frequencia = "24/24h",
                                Duracao = "3 dias"
                            }
                        ],
                        OrientacoesGerais = "Acompanhar temperatura retal.",
                        ValidadeDias = 15
                    }
                });
            Assert.Equal(HttpStatusCode.Created, receitaResp.StatusCode);
            var receita = (await receitaResp.Content.ReadFromJsonAsync<DocumentoClinicoDetalheDto>())!;

            var pdfReceitaResp = await apiVet.GetAsync($"/api/v1/documentos-clinicos/{receita.Id}/pdf");
            Assert.Equal(HttpStatusCode.OK, pdfReceitaResp.StatusCode);
            var pdfReceitaBytes = await pdfReceitaResp.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfReceitaBytes, 0, 5));

            // Abre rota pública de verificação de autenticidade na UI (/verificar/{codigo})
            await pageProp.GotoAsync($"/verificar/{receita.CodigoVerificacao}");
            await pageProp.GetByText(receita.CodigoVerificacao).WaitForAsync();

            // =========================================================================
            // ETAPA 7: Agenda de Visitas, Exportação .ics e Fluxo Google Calendar
            // =========================================================================
            var meProp = (await apiProp.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me"))!;
            var inicioVisita = DateTime.UtcNow.AddDays(5);
            var visitaResp = await apiVet.PostAsJsonAsync(
                "/api/v1/agenda/visitas",
                new CriarAgendamentoVisitaRequest
                {
                    ProprietarioId = meProp.Id,
                    AnimalId = egua.Id,
                    Titulo = $"Retorno E2E {sufixo}",
                    Descricao = "Reavaliação pós-parto",
                    InicioUtc = inicioVisita,
                    FimUtc = inicioVisita.AddHours(1)
                });
            Assert.Equal(HttpStatusCode.Created, visitaResp.StatusCode);
            var visita = (await visitaResp.Content.ReadFromJsonAsync<AgendamentoVisitaDto>())!;

            var icsResp = await apiVet.GetAsync($"/api/v1/agenda/visitas/{visita.Id}/ics");
            Assert.Equal(HttpStatusCode.OK, icsResp.StatusCode);
            var icsTexto = await icsResp.Content.ReadAsStringAsync();
            Assert.Contains("BEGIN:VCALENDAR", icsTexto);
            Assert.Contains("BEGIN:VEVENT", icsTexto);

            await pageVet.GotoAsync("/agenda");
            await pageVet.GetByText("Agenda de Visitas e Retornos").WaitForAsync();
            await pageVet.GetByText($"Retorno E2E {sufixo}").WaitForAsync();

            // =========================================================================
            // ETAPA 8: Expiração do Trial de 14 Dias -> 402 TRIAL_EXPIRED + /plano-expirado
            // =========================================================================
            var trialHelper = new TrialExpirationDbHelper(_fixture.Config.SqlServerConnectionString);
            await trialHelper.ExpirarTrialPorEmailAsync(emailVet);

            // Confirma leitura de perfil liberada e escrita bloqueada com HTTP 402
            var meVetExpirado = await apiVet.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me");
            Assert.Equal(StatusPlano.Expirado, meVetExpirado!.StatusPlano);
            Assert.Equal(0, meVetExpirado.DiasRestantesTrial);

            var bloqueioResp = await apiVet.PostAsJsonAsync(
                "/api/v1/agenda/visitas",
                new CriarAgendamentoVisitaRequest
                {
                    ProprietarioId = meProp.Id,
                    Titulo = "Visita bloqueada após expiração",
                    InicioUtc = DateTime.UtcNow.AddDays(12),
                    FimUtc = DateTime.UtcNow.AddDays(12).AddHours(1)
                });
            Assert.Equal(HttpStatusCode.PaymentRequired, bloqueioResp.StatusCode);
            using var errDoc = JsonDocument.Parse(await bloqueioResp.Content.ReadAsStringAsync());
            Assert.Equal("TRIAL_EXPIRED", errDoc.RootElement.GetProperty("errorCode").GetString());

            // Valida tela amigável /plano-expirado na UI mobile
            await pageVet.GotoAsync("/plano-expirado");
            await pageVet.GetByText("Seu período de teste de 14 dias foi encerrado").WaitForAsync();
            await pageVet.GetByText(emailVet).WaitForAsync();
        }
        catch
        {
            await MobilePwaBrowserFixture.SalvarScreenshotDiagnosticoAsync(pageProp, "falha-proprietario");
            await MobilePwaBrowserFixture.SalvarScreenshotDiagnosticoAsync(pageVet, "falha-veterinario");
            throw;
        }
    }

    private static async Task CadastrarProprietarioViaUiAsync(IPage page, string nome, string email, string senha)
    {
        await page.GotoAsync("/cadastro");
        await page.GetByText("Criar conta no VetPorte").WaitForAsync();

        await page.Locator("input[name='NomeCompleto']").FillAsync(nome);
        await page.Locator("input[name='Email']").FillAsync(email);
        await page.Locator("input[name='Telefone']").FillAsync("(62) 99999-0001");
        await page.Locator("input[name='Senha']").FillAsync(senha);
        await page.Locator("input[name='NomePropriedade']").FillAsync($"Fazenda E2E {email.Split('.')[2].Split('@')[0]}");
        await page.Locator("input[name='Cidade']").FillAsync("Goiânia");
        await page.Locator("input[name='Estado']").FillAsync("GO");

        await page.GetByRole(AriaRole.Button, new() { Name = "Finalizar Cadastro" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/cadastro", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task CadastrarVeterinarioViaUiAsync(
        IPage page,
        string nome,
        string email,
        string senha,
        string crmv,
        string ufCrmv)
    {
        await page.GotoAsync("/cadastro");
        await page.GetByText("Sou Veterinário").ClickAsync();
        await page.Locator("input[name='Crmv']").WaitForAsync();

        await page.Locator("input[name='NomeCompleto']").FillAsync(nome);
        await page.Locator("input[name='Email']").FillAsync(email);
        await page.Locator("input[name='Telefone']").FillAsync("(62) 98888-0002");
        await page.Locator("input[name='Senha']").FillAsync(senha);
        await page.Locator("input[name='Crmv']").FillAsync(crmv);
        await page.Locator("input[name='UfCrmv']").FillAsync(ufCrmv);

        await page.GetByRole(AriaRole.Button, new() { Name = "Finalizar Cadastro" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/cadastro", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task ValidarBannerTrial14DiasAsync(IPage page)
    {
        await page.GetByText("Período de teste gratuito:").WaitForAsync();
        await page.GetByText("14 dia(s)").WaitForAsync();
    }

    private static async Task<string> ObterTokenLocalStorageAsync(IPage page)
    {
        var token = await page.EvaluateAsync<string?>(
            "() => localStorage.getItem('vetapp_auth_token') || localStorage.getItem('authToken') || localStorage.getItem('vetapp.auth.token')");

        if (string.IsNullOrWhiteSpace(token))
        {
            // Varredura genérica por JWT armazenado pelo AuthApiClient no localStorage
            token = await page.EvaluateAsync<string?>(
                """
                () => {
                    for (let i = 0; i < localStorage.length; i++) {
                        const val = localStorage.getItem(localStorage.key(i));
                        if (val && val.split('.').length === 3 && val.startsWith('eyJ')) return val;
                    }
                    return null;
                }
                """);
        }

        Assert.False(string.IsNullOrWhiteSpace(token), "Token JWT não encontrado no localStorage após o cadastro.");
        return token!;
    }

    private HttpClient CriarHttpClientAutenticado(string jwtToken)
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri(_fixture.Config.ApiBaseUrl)
        };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwtToken);
        return client;
    }

    private static async Task<AnimalDto> CriarAnimalApiAsync(HttpClient client, CriarAnimalRequest request)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/animais", request);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AnimalDto>())!;
    }

    private static async Task UploadDocumentoOficialAsync(
        HttpClient client,
        Guid animalId,
        TipoDocumentoSanitarioOficial tipo,
        string numero,
        DateOnly emissao,
        DateOnly validade)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(tipo.ToString()), "tipo");
        content.Add(new StringContent(numero), "numeroDocumento");
        content.Add(new StringContent("Laboratório Oficial E2E"), "laboratorioOrgaoEmissor");
        content.Add(new StringContent(emissao.ToString("yyyy-MM-dd")), "dataEmissao");
        content.Add(new StringContent(validade.ToString("yyyy-MM-dd")), "dataValidade");
        content.Add(new StringContent(ResultadoExameOficial.Negativo.ToString()), "resultado");

        var fileContent = new ByteArrayContent("%PDF-1.4 exame oficial E2E"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(fileContent, "arquivo", $"{numero}.pdf");

        var resp = await client.PostAsync($"/api/v1/animais/{animalId}/documentos-oficiais", content);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }
}
