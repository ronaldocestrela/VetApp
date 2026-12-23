using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetApp.Modules.Identidade.Data;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Campo;

/// <summary>
/// Teste de integração ponta a ponta validando integralmente a jornada de campo da V2 em 8 etapas
/// definida na Fase 6.2 de <c>docs/roadmaps/v2_roadmap.md</c>:
/// <list type="number">
/// <item><description>Cadastro de novo usuário com confirmação automática dos 14 dias de trial.</description></item>
/// <item><description>Cadastro de assinatura visual (rubrica PNG) e chave Pix no perfil do veterinário.</description></item>
/// <item><description>Solicitação rápida de acesso pelo veterinário e aprovação <c>EdicaoTotal</c> pelo proprietário.</description></item>
/// <item><description>Lote/piquete, vacinação e pesagem em lote (incluindo envio idempotente), curva GMD e alerta de carência.</description></item>
/// <item><description>Evento reprodutivo (IA + previsão de parto), pedigree, identificadores físicos, exame AIE/Mormo e QR Code individual.</description></item>
/// <item><description>Ficha clínica com classificação automática de vitais, calculadora de dosagem, resumo financeiro Pix e PDF com assinatura visual + verificação pública.</description></item>
/// <item><description>Agendamento de retorno na Agenda com sincronização Google Calendar (mock) e download <c>.ics</c>.</description></item>
/// <item><description>Simulação de expiração do trial de 14 dias com bloqueio gracioso de escrita (<c>402 Payment Required</c> / <c>TRIAL_EXPIRED</c>).</description></item>
/// </list>
/// </summary>
public sealed class FluxoCampoV2PontaAPontaIntegrationTests
{
    private static readonly byte[] Png1x1Valido =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    /// <summary>
    /// Executa em sequência todas as 8 etapas da jornada de campo da V2 sobre a pipeline HTTP real da API.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoDeCampoV2_TodasAsOitoEtapas_DevemExecutarComSucesso()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();
        using var clientAnon = factory.CreateClient();

        // ---------------------------------------------------------------------
        // Etapa 1: Cadastro de novo proprietário e veterinário -> 14 dias de trial
        // ---------------------------------------------------------------------
        var regPropResp = await clientProp.PostAsJsonAsync(
            "/api/v1/auth/registrar-proprietario",
            new RegistrarProprietarioRequest
            {
                NomeCompleto = "Roberto Haras V2",
                Email = "roberto.v2@vetapp.test",
                Telefone = "(62) 99999-2001",
                Senha = "SenhaForte123",
                NomePropriedade = "Haras Horizonte V2",
                EnderecoPropriedade = "Rodovia GO-020 Km 18",
                Cidade = "Goiânia",
                Estado = "GO"
            });
        Assert.Equal(HttpStatusCode.Created, regPropResp.StatusCode);
        var authProp = (await regPropResp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        Assert.Equal(StatusPlano.Trial, authProp.Usuario.StatusPlano);
        Assert.Equal(14, authProp.Usuario.DiasRestantesTrial);
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);

        var regVetResp = await clientVet.PostAsJsonAsync(
            "/api/v1/auth/registrar-veterinario",
            new RegistrarVeterinarioRequest
            {
                NomeCompleto = "Dra. Camila Campo V2",
                Email = "camila.v2@vetapp.test",
                Telefone = "(62) 98888-2002",
                Senha = "SenhaForte123",
                Crmv = "65432",
                UfCrmv = "GO"
            });
        Assert.Equal(HttpStatusCode.Created, regVetResp.StatusCode);
        var authVet = (await regVetResp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        Assert.Equal(StatusPlano.Trial, authVet.Usuario.StatusPlano);
        Assert.Equal(14, authVet.Usuario.DiasRestantesTrial);
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        var meProp = await clientProp.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me");
        Assert.Equal(StatusPlano.Trial, meProp!.StatusPlano);
        Assert.Equal(14, meProp.DiasRestantesTrial);

        // ---------------------------------------------------------------------
        // Etapa 2: Cadastro de assinatura visual (rubrica PNG) e chave Pix do veterinário
        // ---------------------------------------------------------------------
        using (var formAssinatura = new MultipartFormDataContent())
        {
            var pngContent = new ByteArrayContent(Png1x1Valido);
            pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            formAssinatura.Add(pngContent, "arquivo", "rubrica-camila.png");

            var rubricaResp = await clientVet.PutAsync("/api/v1/auth/veterinario/assinatura", formAssinatura);
            Assert.Equal(HttpStatusCode.OK, rubricaResp.StatusCode);
            var rubricaDto = await rubricaResp.Content.ReadFromJsonAsync<VeterinarioAssinaturaStatusDto>();
            Assert.True(rubricaDto!.PossuiAssinaturaVisual);
        }

        var pixResp = await clientVet.PutAsJsonAsync(
            "/api/v1/auth/veterinario/pix",
            new AtualizarDadosPixVeterinarioRequest
            {
                ChavePix = "camila.v2@vetapp.test",
                NomeBeneficiarioPix = "Dra Camila Campo",
                CidadePix = "Goiania"
            });
        Assert.Equal(HttpStatusCode.OK, pixResp.StatusCode);

        // ---------------------------------------------------------------------
        // Etapa 3: Solicitação rápida de acesso pelo veterinário -> aprovação EdicaoTotal
        // ---------------------------------------------------------------------
        var eguaResp = await clientProp.PostAsJsonAsync(
            "/api/v1/animais",
            new CriarAnimalRequest(
                Nome: "Estrela V2",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 60,
                TamanhoCm: 154m,
                PesoKg: 460m,
                Alimentacao: "Feno, capim e concentrado",
                AmbienteVive: "Baia e piquete",
                NomePaiExterno: "Soberano da Serra",
                LinhagemGenetica: "Marcha Picada Elite"));
        Assert.Equal(HttpStatusCode.Created, eguaResp.StatusCode);
        var egua = (await eguaResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var garanhaoResp = await clientProp.PostAsJsonAsync(
            "/api/v1/animais",
            new CriarAnimalRequest(
                Nome: "Tornado V2",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 72,
                TamanhoCm: 158m,
                PesoKg: 505m,
                Alimentacao: "Feno e ração",
                AmbienteVive: "Baia"));
        Assert.Equal(HttpStatusCode.Created, garanhaoResp.StatusCode);
        var garanhao = (await garanhaoResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        var potroResp = await clientProp.PostAsJsonAsync(
            "/api/v1/animais",
            new CriarAnimalRequest(
                Nome: "Cometa V2",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 7,
                TamanhoCm: 118m,
                PesoKg: 205m,
                Alimentacao: "Pasto e ração de potro",
                AmbienteVive: "Piquete maternidade",
                PesoNascimentoKg: 45m,
                DataNascimento: new DateOnly(2026, 5, 1),
                PesoDesmamaKg: 205m,
                DataDesmama: new DateOnly(2026, 11, 1)));
        Assert.Equal(HttpStatusCode.Created, potroResp.StatusCode);
        var potro = (await potroResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        // Veterinário consulta QR Code sem acesso -> PodeSolicitarAcesso
        var qrAntes = await clientVet.GetFromJsonAsync<QrCodeAcessoAnimalDto>($"/api/v1/animais/{egua.Id}/qr-status");
        Assert.Equal(StatusAcessoQrAnimal.PodeSolicitarAcesso, qrAntes!.Status);

        // Solicitação rápida pelo AnimalId -> aprovação com EdicaoTotal
        var solicResp = await clientVet.PostAsJsonAsync(
            "/api/v1/acessos/solicitacoes",
            new CriarSolicitacaoAcessoRequest(
                IdentificadorProprietario: null,
                AnimalId: egua.Id,
                NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.Created, solicResp.StatusCode);
        var solic = (await solicResp.Content.ReadFromJsonAsync<SolicitacaoAcessoDto>())!;

        var pendentes = await clientProp.GetFromJsonAsync<List<SolicitacaoAcessoDto>>("/api/v1/acessos/solicitacoes/pendentes");
        Assert.Contains(pendentes!, s => s.Id == solic.Id);

        var aprovarResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/acessos/solicitacoes/{solic.Id}/aprovar",
            new AprovarSolicitacaoAcessoRequest(NivelPermissaoAprovado: NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.OK, aprovarResp.StatusCode);

        // Confirma acesso no painel multi-propriedades e QR Code individual
        var qrDepois = await clientVet.GetFromJsonAsync<QrCodeAcessoAnimalDto>($"/api/v1/animais/{egua.Id}/qr-status");
        Assert.Equal(StatusAcessoQrAnimal.AcessoPermitido, qrDepois!.Status);

        var propriedadesVet = await clientVet.GetFromJsonAsync<List<PropriedadePacientesDto>>("/api/v1/acessos/meus-pacientes/por-propriedade");
        Assert.Contains(propriedadesVet!, p => p.ProprietarioId == authProp.Usuario.Id && p.TotalAnimais >= 1);

        // ---------------------------------------------------------------------
        // Etapa 4: Lote/piquete -> vacinação e pesagem em lote (idempotente) -> GMD e carência
        // ---------------------------------------------------------------------
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var loteResp = await clientProp.PostAsJsonAsync(
            "/api/v1/lotes",
            new CriarLoteRequest("Lote Matrizes V2", "Piquete 03 - Sede", EspecieAnimal.Equino));
        Assert.Equal(HttpStatusCode.Created, loteResp.StatusCode);
        var lote = (await loteResp.Content.ReadFromJsonAsync<LoteDto>())!;

        var addLoteResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote.Id}/animais",
            new GerenciarAnimaisLoteRequest([egua.Id]));
        Assert.Equal(HttpStatusCode.OK, addLoteResp.StatusCode);

        var vacLoteResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote.Id}/aplicar-sanitario",
            new AplicarSanitarioLoteRequest(
                TipoAplicacaoSanitaria.Vermifugo,
                "Ivermectina Pasta Equina",
                hoje.AddDays(-1),
                PrincipioAtivo: "Ivermectina",
                CarenciaCarneDias: 28));
        Assert.Equal(HttpStatusCode.Created, vacLoteResp.StatusCode);

        // Verifica alerta de carência ativa no módulo Vacinacao
        var carenciasAtivas = await clientVet.GetFromJsonAsync<List<CarenciaAtivaDto>>($"/api/v1/animais/{egua.Id}/carencias-ativas");
        Assert.NotNull(carenciasAtivas);
        Assert.Contains(carenciasAtivas!, c => c.NomeProduto == "Ivermectina Pasta Equina" && c.DiasRestantesCarne > 0);

        // Pesagem em lote + pesagem individual simulando envio offline idempotente (ClientRequestId)
        var pesagemLoteResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/lotes/{lote.Id}/registrar-pesagens",
            new RegistrarPesagensLoteRequest(
                DataPesagem: hoje.AddDays(-20),
                PesagensIndividuais: [new PesagemAnimalLoteItemRequest(egua.Id, 460m, "Pesagem inicial")]));
        Assert.Equal(HttpStatusCode.Created, pesagemLoteResp.StatusCode);

        var offlineClientRequestId = Guid.NewGuid();
        var pesagemOffline1 = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{egua.Id}/pesagens",
            new RegistrarPesagemRequest(475m, hoje.AddDays(-5), "Sincronizada do curral", lote.Id, offlineClientRequestId));
        Assert.Equal(HttpStatusCode.Created, pesagemOffline1.StatusCode);

        // Reenvio idempotente (simulando retry da fila SQLite WASM)
        var pesagemOfflineRetry = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{egua.Id}/pesagens",
            new RegistrarPesagemRequest(475m, hoje.AddDays(-5), "Sincronizada do curral", lote.Id, offlineClientRequestId));
        Assert.Equal(HttpStatusCode.Created, pesagemOfflineRetry.StatusCode);

        var curvaGmd = await clientVet.GetFromJsonAsync<CurvaGmdResponseDto>($"/api/v1/animais/{egua.Id}/gmd");
        Assert.NotNull(curvaGmd);
        Assert.Equal(2, curvaGmd!.Pontos.Count);
        Assert.True(curvaGmd.GmdMedioPeriodoKgPorDia > 0m);

        // ---------------------------------------------------------------------
        // Etapa 5: Reprodução (IA + parto/pedigree), identificadores físicos, AIE/Mormo e QR Code PDF
        // ---------------------------------------------------------------------
        var dataIa = hoje.AddDays(-320);
        var iaResp = await clientVet.PostAsJsonAsync(
            "/api/v1/reproducao/eventos",
            new CriarEventoReprodutivoRequest(
                egua.Id,
                TipoEventoReprodutivo.InseminacaoArtificial,
                dataIa,
                AnimalReprodutorId: garanhao.Id));
        Assert.Equal(HttpStatusCode.Created, iaResp.StatusCode);
        var iaDto = (await iaResp.Content.ReadFromJsonAsync<EventoReprodutivoDto>())!;
        Assert.Equal(dataIa.AddDays(340), iaDto.DataPrevistaParto);

        var partoResp = await clientVet.PostAsJsonAsync(
            "/api/v1/reproducao/eventos",
            new CriarEventoReprodutivoRequest(
                egua.Id,
                TipoEventoReprodutivo.Parto,
                hoje,
                AnimalReprodutorId: garanhao.Id,
                AnimalCriaId: potro.Id));
        Assert.Equal(HttpStatusCode.Created, partoResp.StatusCode);

        var pedigreePotro = await clientProp.GetFromJsonAsync<PedigreeAnimalDto>($"/api/v1/animais/{potro.Id}/pedigree?profundidade=3");
        Assert.Equal("Estrela V2", pedigreePotro!.Raiz.Mae?.Nome);
        Assert.Equal("Tornado V2", pedigreePotro.Raiz.Pai?.Nome);

        var identResp = await clientVet.PostAsJsonAsync(
            $"/api/v1/animais/{egua.Id}/identificadores",
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.ChipRfid, "982000123456789"));
        Assert.Equal(HttpStatusCode.Created, identResp.StatusCode);

        await UploadDocumentoOficialAsync(clientVet, egua.Id, TipoDocumentoSanitarioOficial.ExameAie, "AIE-V2-01", hoje, hoje.AddDays(60));
        await UploadDocumentoOficialAsync(clientVet, egua.Id, TipoDocumentoSanitarioOficial.ExameMormo, "MORMO-V2-01", hoje, hoje.AddDays(60));

        var resumoGta = await clientVet.GetFromJsonAsync<ResumoGtaAnimalDto>($"/api/v1/animais/{egua.Id}/resumo-gta");
        Assert.True(resumoGta!.AptoParaTransito);

        var qrPdfResp = await clientVet.GetAsync($"/api/v1/animais/{egua.Id}/qrcode?formato=pdf");
        Assert.Equal(HttpStatusCode.OK, qrPdfResp.StatusCode);
        Assert.Equal("application/pdf", qrPdfResp.Content.Headers.ContentType?.MediaType);

        // ---------------------------------------------------------------------
        // Etapa 6: Ficha clínica (vitais automáticos), calculadora de dosagem, resumo Pix e PDF com assinatura
        // ---------------------------------------------------------------------
        var dosagemResult = new CalculadoraDosagemService().Calcular(new CalculoDosagemRequest(
            PesoKg: 475m,
            DoseRecomendadaMgPorKg: 1.1m,
            ConcentracaoProduto: 50m,
            UnidadeConcentracao: UnidadeConcentracaoDosagem.MgPorMl));
        Assert.True(dosagemResult.IsSuccess);
        Assert.Equal(10.45m, dosagemResult.Value.VolumeArredondadoMl);

        var atendimentoResp = await clientVet.PostAsJsonAsync(
            "/api/v1/atendimentos",
            new CriarAtendimentoClinicoRequest(
                AnimalId: egua.Id,
                DataAtendimentoUtc: null,
                QueixaPrincipal: "Avaliação pós-parto e acompanhamento preventivo (ditado por voz).",
                HistoricoMedicoPregresso: "Parto eutócico sem intercorrências.",
                FormaContencao: "Cabresto em baia.",
                Temperamento: Temperamento.Docil,
                NivelConsciencia: NivelConsciencia.Alerta,
                Postura: Postura.Quadrupedal,
                EstadoNutricional: EstadoNutricional.Regular,
                FrequenciaCardiacaBpm: 36,
                ClassificacaoFC: null, // Classificação automática para Equino -> Normocardia
                FrequenciaRespiratoriaMpm: 14,
                ClassificacaoFR: null, // Classificação automática para Equino -> Normopneia
                TemperaturaCelsius: 37.9m,
                ClassificacaoTemp: null, // Classificação automática para Equino -> Normotermia
                Hidratacao: "Normal",
                Mucosa: "Rósea úmida",
                GloboOcular: "Normal",
                Comportamento: "Calmo",
                TempoPreenchimentoCapilar: "2s",
                Pulso: "Forte e regular",
                ExamesSistemas:
                [
                    new ExameSistemaRequest(
                        SistemaCorporal.Reprodutor,
                        Inspecao: "Involução uterina adequada.",
                        Ausculta: null,
                        Palpacao: "Sem sensibilidade anormal.",
                        Percussao: null)
                ],
                SuspeitaClinica: "Puerpério fisiológico",
                ExamesComplementares: "Hemograma de controle",
                Prognostico: "Favorável",
                PrescricaoTratamentos: $"Flunixin meglumine {dosagemResult.Value.VolumeArredondadoMl} mL IV."));
        Assert.Equal(HttpStatusCode.Created, atendimentoResp.StatusCode);
        var atendimento = (await atendimentoResp.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>())!;
        Assert.Equal(ClassificacaoFrequenciaCardiaca.Normocardia, atendimento.ClassificacaoFC);
        Assert.Equal(ClassificacaoFrequenciaRespiratoria.Normopneia, atendimento.ClassificacaoFR);
        Assert.Equal(ClassificacaoTemperatura.Normotermia, atendimento.ClassificacaoTemp);

        // Resumo financeiro com Pix incluído no PDF da ficha clínica
        var resumoFinResp = await clientVet.PutAsJsonAsync(
            $"/api/v1/financeiro/visitas/{atendimento.Id}",
            new SalvarResumoFinanceiroVisitaRequest
            {
                ValorConsulta = 400m,
                ValorMedicacoes = 120m,
                ValorDeslocamento = 80m,
                Desconto = 0m,
                ObservacoesPagamento = "Pagamento via Pix em 24h",
                IncluirNoPdf = true
            });
        Assert.Equal(HttpStatusCode.OK, resumoFinResp.StatusCode);
        var resumoFin = (await resumoFinResp.Content.ReadFromJsonAsync<ResumoFinanceiroVisitaDto>())!;
        Assert.Equal(600m, resumoFin.ValorTotal);
        Assert.False(string.IsNullOrWhiteSpace(resumoFin.DadosPix?.PayloadCopiaECola));

        var pdfAtendimentoResp = await clientVet.GetAsync($"/api/v1/atendimentos/{atendimento.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfAtendimentoResp.StatusCode);
        var pdfAtendimentoBytes = await pdfAtendimentoResp.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfAtendimentoBytes, 0, 5));

        // Emissão de receita em PDF com rubrica + verificação pública por código
        var receitaResp = await clientVet.PostAsJsonAsync(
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
                            Dosagem = $"{dosagemResult.Value.VolumeArredondadoMl} mL IV",
                            Frequencia = "A cada 24h",
                            Duracao = "3 dias"
                        }
                    ],
                    OrientacoesGerais = "Observar apetite e temperatura diariamente.",
                    ValidadeDias = 15
                }
            });
        Assert.Equal(HttpStatusCode.Created, receitaResp.StatusCode);
        var receita = (await receitaResp.Content.ReadFromJsonAsync<DocumentoClinicoDetalheDto>())!;

        var pdfReceitaResp = await clientVet.GetAsync($"/api/v1/documentos-clinicos/{receita.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfReceitaResp.StatusCode);
        var pdfReceitaBytes = await pdfReceitaResp.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfReceitaBytes, 0, 5));

        var verificacaoResp = await clientAnon.GetAsync($"/api/v1/documentos-clinicos/verificar/{receita.CodigoVerificacao}");
        Assert.Equal(HttpStatusCode.OK, verificacaoResp.StatusCode);

        // ---------------------------------------------------------------------
        // Etapa 7: Agendamento de retorno na Agenda + Google Calendar + download .ics
        // ---------------------------------------------------------------------
        var conectarResp = await clientVet.GetAsync("/api/v1/agenda/google/conectar");
        Assert.Equal(HttpStatusCode.OK, conectarResp.StatusCode);
        var conectarDto = (await conectarResp.Content.ReadFromJsonAsync<GoogleConectarResponseDto>())!;
        var state = HttpUtility.ParseQueryString(new Uri(conectarDto.AuthorizationUrl).Query)["state"];
        Assert.False(string.IsNullOrWhiteSpace(state));

        var callbackResp = await clientAnon.GetAsync($"/api/v1/agenda/google/callback?code=v2-code&state={Uri.EscapeDataString(state!)}");
        Assert.Equal(HttpStatusCode.OK, callbackResp.StatusCode);

        var inicioVisita = DateTime.UtcNow.AddDays(7);
        var visitaResp = await clientVet.PostAsJsonAsync(
            "/api/v1/agenda/visitas",
            new CriarAgendamentoVisitaRequest
            {
                ProprietarioId = authProp.Usuario.Id,
                AnimalId = egua.Id,
                Titulo = "Retorno pós-parto Estrela V2",
                Descricao = "Reavaliação clínica e hemograma",
                InicioUtc = inicioVisita,
                FimUtc = inicioVisita.AddHours(1)
            });
        Assert.Equal(HttpStatusCode.Created, visitaResp.StatusCode);
        var visita = (await visitaResp.Content.ReadFromJsonAsync<AgendamentoVisitaDto>())!;
        Assert.False(string.IsNullOrWhiteSpace(visita.GoogleEventId));

        var icsResp = await clientVet.GetAsync($"/api/v1/agenda/visitas/{visita.Id}/ics");
        Assert.Equal(HttpStatusCode.OK, icsResp.StatusCode);
        Assert.Equal("text/calendar", icsResp.Content.Headers.ContentType?.MediaType);
        var icsTexto = await icsResp.Content.ReadAsStringAsync();
        Assert.Contains("BEGIN:VCALENDAR", icsTexto);
        Assert.Contains("BEGIN:VEVENT", icsTexto);

        // ---------------------------------------------------------------------
        // Etapa 8: Simulação de expiração do trial de 14 dias -> bloqueio gracioso de escrita
        // ---------------------------------------------------------------------
        using (var scope = factory.Services.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<VetAppIdentityDbContext>();
            var vetUser = await identityDb.Users.FirstAsync(u => u.Id == authVet.Usuario.Id);
            vetUser.DataInicioTrialUtc = DateTime.UtcNow.AddDays(-20);
            vetUser.DataFimTrialUtc = DateTime.UtcNow.AddDays(-6);
            await identityDb.SaveChangesAsync();
        }

        // Leitura do perfil continua liberada e informa StatusPlano.Expirado
        var meVetExpirado = await clientVet.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me");
        Assert.Equal(StatusPlano.Expirado, meVetExpirado!.StatusPlano);
        Assert.Equal(0, meVetExpirado.DiasRestantesTrial);

        // Escrita é bloqueada com HTTP 402 Payment Required e errorCode = TRIAL_EXPIRED
        var escritaBloqueadaResp = await clientVet.PostAsJsonAsync(
            "/api/v1/agenda/visitas",
            new CriarAgendamentoVisitaRequest
            {
                ProprietarioId = authProp.Usuario.Id,
                Titulo = "Visita bloqueada após expiração",
                InicioUtc = DateTime.UtcNow.AddDays(10),
                FimUtc = DateTime.UtcNow.AddDays(10).AddHours(1)
            });
        Assert.Equal(HttpStatusCode.PaymentRequired, escritaBloqueadaResp.StatusCode);
        using var errJson = JsonDocument.Parse(await escritaBloqueadaResp.Content.ReadAsStringAsync());
        Assert.Equal("TRIAL_EXPIRED", errJson.RootElement.GetProperty("errorCode").GetString());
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
        content.Add(new StringContent("Laboratório Oficial Credenciado"), "laboratorioOrgaoEmissor");
        content.Add(new StringContent(emissao.ToString("yyyy-MM-dd")), "dataEmissao");
        content.Add(new StringContent(validade.ToString("yyyy-MM-dd")), "dataValidade");
        content.Add(new StringContent(ResultadoExameOficial.Negativo.ToString()), "resultado");

        var fileContent = new ByteArrayContent("%PDF-1.4 exame oficial V2"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(fileContent, "arquivo", $"{numero}.pdf");

        var resp = await client.PostAsync($"/api/v1/animais/{animalId}/documentos-oficiais", content);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }
}
