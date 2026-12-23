using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Animais;

/// <summary>
/// Testes de integração ponta a ponta (xUnit) cobrindo integralmente a Fase 4:
/// identificadores físicos, QR Code individual (4 cenários de segurança + PDF), documentos sanitários oficiais (AIE/Mormo/GTA),
/// módulo Reprodução (IA, previsão de parto, parto com vínculo de cria) e árvore genealógica (pedigree + bloqueio de ciclos).
/// </summary>
public sealed class Fase4RastreabilidadePedigreeReproducaoIntegrationTests
{
    [Fact]
    public async Task FluxoCompletoFase4_RastreabilidadeGtaReproducaoEPedigree_DeveFuncionarPontaAPonta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientOutroProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        // 1. Registrar proprietário principal, outro proprietário e veterinário
        var authProp = await RegistrarProprietarioAsync(clientProp, "produtor.f4@vetapp.com");
        var authOutro = await RegistrarProprietarioAsync(clientOutroProp, "outro.f4@vetapp.com");
        var authVet = await RegistrarVeterinarioAsync(clientVet, "vet.f4@vetapp.com", "98451", "GO");

        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);
        clientOutroProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authOutro.AccessToken);
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        // 2. Criar égua (mãe), garanhão (pai) e potro (cria)
        var egua = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Égua Aurora", EspecieAnimal.Equino, "Mangalarga", 60, 155m, 460m, "Pasto", "Baia",
            NomePaiExterno: "Campeão Nacional", LinhagemGenetica: "MM Elite"));

        var garanhao = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Garanhão Trovão", EspecieAnimal.Equino, "Mangalarga", 72, 160m, 510m, "Pasto", "Baia"));

        var potro = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Potro Ventania", EspecieAnimal.Equino, "Mangalarga", 8, 120m, 210m, "Pasto", "Piquete",
            PesoNascimentoKg: 42m, DataNascimento: new DateOnly(2026, 2, 1),
            PesoDesmamaKg: 210m, DataDesmama: new DateOnly(2026, 8, 1)));

        // 3. Identificadores físicos + busca por brinco/RFID + etiqueta QR Code PDF
        var addBrinco = await clientProp.PostAsJsonAsync(
            $"/api/v1/animais/{egua.Id}/identificadores",
            new CriarIdentificadorAnimalRequest(TipoIdentificadorFisico.ChipRfid, "982000777888999"));
        Assert.Equal(HttpStatusCode.Created, addBrinco.StatusCode);

        var buscaRfid = await clientProp.GetFromJsonAsync<List<BuscaAnimalPorIdentificadorDto>>(
            "/api/v1/animais/buscar-identificador?codigo=777888");
        Assert.NotNull(buscaRfid);
        Assert.Single(buscaRfid);
        Assert.Equal(egua.Id, buscaRfid[0].AnimalId);

        var qrPdfResp = await clientProp.GetAsync($"/api/v1/animais/{egua.Id}/qrcode?formato=pdf");
        Assert.Equal(HttpStatusCode.OK, qrPdfResp.StatusCode);
        Assert.Equal("application/pdf", qrPdfResp.Content.Headers.ContentType?.MediaType);

        // 4. Cenários de segurança do QR Code individual (/qr-status)
        var qrDono = await clientProp.GetFromJsonAsync<QrCodeAcessoAnimalDto>($"/api/v1/animais/{egua.Id}/qr-status");
        Assert.Equal(StatusAcessoQrAnimal.AcessoPermitido, qrDono!.Status);

        var qrOutroProp = await clientOutroProp.GetAsync($"/api/v1/animais/{egua.Id}/qr-status");
        Assert.Equal(HttpStatusCode.Forbidden, qrOutroProp.StatusCode);

        var qrVetSemAcesso = await clientVet.GetFromJsonAsync<QrCodeAcessoAnimalDto>($"/api/v1/animais/{egua.Id}/qr-status");
        Assert.Equal(StatusAcessoQrAnimal.PodeSolicitarAcesso, qrVetSemAcesso!.Status);
        Assert.Null(qrVetSemAcesso.NomeAnimal);

        // Veterinário solicita acesso rápido diretamente pelo AnimalId (sem precisar do e-mail do produtor)
        var solicResp = await clientVet.PostAsJsonAsync(
            "/api/v1/acessos/solicitacoes",
            new CriarSolicitacaoAcessoRequest(IdentificadorProprietario: null, AnimalId: egua.Id, NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.Created, solicResp.StatusCode);
        var solic = await solicResp.Content.ReadFromJsonAsync<SolicitacaoAcessoDto>();

        var aprovarResp = await clientProp.PostAsJsonAsync(
            $"/api/v1/acessos/solicitacoes/{solic!.Id}/aprovar",
            new AprovarSolicitacaoAcessoRequest());
        Assert.Equal(HttpStatusCode.OK, aprovarResp.StatusCode);

        var qrVetComAcesso = await clientVet.GetFromJsonAsync<QrCodeAcessoAnimalDto>($"/api/v1/animais/{egua.Id}/qr-status");
        Assert.Equal(StatusAcessoQrAnimal.AcessoPermitido, qrVetComAcesso!.Status);

        // 5. Documentos sanitários oficiais (AIE e Mormo no MinIO em memória) + Resumo GTA
        var resumoAntes = await clientVet.GetFromJsonAsync<ResumoGtaAnimalDto>($"/api/v1/animais/{egua.Id}/resumo-gta");
        Assert.False(resumoAntes!.AptoParaTransito);

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        await UploadDocumentoOficialAsync(clientVet, egua.Id, TipoDocumentoSanitarioOficial.ExameAie, "AIE-001", hoje, hoje.AddDays(60));
        await UploadDocumentoOficialAsync(clientVet, egua.Id, TipoDocumentoSanitarioOficial.ExameMormo, "MORMO-001", hoje, hoje.AddDays(60));

        var resumoDepois = await clientVet.GetFromJsonAsync<ResumoGtaAnimalDto>($"/api/v1/animais/{egua.Id}/resumo-gta");
        Assert.True(resumoDepois!.AptoParaTransito);
        Assert.Equal(2, resumoDepois.DocumentosOficiais.Count);

        // 6. Módulo Reprodução: IA (340 dias para Equino) -> Partos Previstos -> Parto com vínculo de cria
        var dataIa = hoje.AddDays(-310);
        var iaResp = await clientVet.PostAsJsonAsync(
            "/api/v1/reproducao/eventos",
            new CriarEventoReprodutivoRequest(egua.Id, TipoEventoReprodutivo.InseminacaoArtificial, dataIa, AnimalReprodutorId: garanhao.Id));
        Assert.Equal(HttpStatusCode.Created, iaResp.StatusCode);
        var iaDto = await iaResp.Content.ReadFromJsonAsync<EventoReprodutivoDto>();
        Assert.Equal(dataIa.AddDays(340), iaDto!.DataPrevistaParto);

        var partosPrevistos = await clientProp.GetFromJsonAsync<List<PartoPrevistoDto>>("/api/v1/reproducao/partos-previstos?dias=60");
        Assert.NotNull(partosPrevistos);
        Assert.Single(partosPrevistos);
        Assert.Equal(egua.Id, partosPrevistos[0].AnimalFemeaId);

        // Registrar parto vinculando o potro -> deve preencher MaeId e PaiId automaticamente!
        var partoResp = await clientVet.PostAsJsonAsync(
            "/api/v1/reproducao/eventos",
            new CriarEventoReprodutivoRequest(egua.Id, TipoEventoReprodutivo.Parto, hoje, AnimalReprodutorId: garanhao.Id, AnimalCriaId: potro.Id));
        Assert.Equal(HttpStatusCode.Created, partoResp.StatusCode);

        // 7. Pedigree do potro (deve refletir Pai, Mãe e Avô materno externo) + bloqueio de ciclo
        var pedigreePotro = await clientProp.GetFromJsonAsync<PedigreeAnimalDto>($"/api/v1/animais/{potro.Id}/pedigree?profundidade=3");
        Assert.NotNull(pedigreePotro);
        Assert.Equal("Garanhão Trovão", pedigreePotro.Raiz.Pai?.Nome);
        Assert.Equal("Égua Aurora", pedigreePotro.Raiz.Mae?.Nome);
        Assert.Equal("Campeão Nacional", pedigreePotro.Raiz.Mae?.Pai?.Nome);

        var pedigreeEgua = await clientProp.GetFromJsonAsync<PedigreeAnimalDto>($"/api/v1/animais/{egua.Id}/pedigree?profundidade=2");
        Assert.NotNull(pedigreeEgua);
        Assert.Single(pedigreeEgua.Prole);
        Assert.Equal(168m, pedigreeEgua.Prole[0].GanhoNascimentoDesmamaKg);

        // Tentar criar ciclo (Égua apontando para o próprio Potro como pai) -> 400 Bad Request
        var cicloResp = await clientProp.PutAsJsonAsync(
            $"/api/v1/animais/{egua.Id}",
            new AtualizarAnimalRequest("Égua Aurora", EspecieAnimal.Equino, "Mangalarga", 60, 155m, 460m, "Pasto", "Baia", PaiId: potro.Id));
        Assert.Equal(HttpStatusCode.BadRequest, cicloResp.StatusCode);
    }

    [Fact]
    public async Task DocumentosOficiais_UploadImagemDownloadMimeValidacoesEResumoGtaPdf_DeveFuncionarCorretamente()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();

        var authProp = await RegistrarProprietarioAsync(clientProp, "produtor.doc42@vetapp.com");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);

        var equino = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Alazão Real", EspecieAnimal.Equino, "Quarto de Milha", 48, 158m, 480m, "Pasto", "Baia"));

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Upload de imagem PNG válida deve preservar Content-Type image/png no download
        byte[] pngMinimo = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
        using (var contentImg = new MultipartFormDataContent())
        {
            contentImg.Add(new StringContent(TipoDocumentoSanitarioOficial.ExameAie.ToString()), "tipo");
            contentImg.Add(new StringContent("AIE-IMG-01"), "numeroDocumento");
            contentImg.Add(new StringContent("LabEqui GO"), "laboratorioOrgaoEmissor");
            contentImg.Add(new StringContent(hoje.ToString("yyyy-MM-dd")), "dataEmissao");
            contentImg.Add(new StringContent(hoje.AddDays(60).ToString("yyyy-MM-dd")), "dataValidade");
            contentImg.Add(new StringContent(ResultadoExameOficial.Negativo.ToString()), "resultado");

            var fileContent = new ByteArrayContent(pngMinimo);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            contentImg.Add(fileContent, "arquivo", "laudo-aie.png");

            var uploadResp = await clientProp.PostAsync($"/api/v1/animais/{equino.Id}/documentos-oficiais", contentImg);
            Assert.Equal(HttpStatusCode.Created, uploadResp.StatusCode);
            var doc = await uploadResp.Content.ReadFromJsonAsync<DocumentoSanitarioOficialDto>();
            Assert.NotNull(doc);
            Assert.Equal("image/png", doc.ContentType);

            var downloadResp = await clientProp.GetAsync($"/api/v1/animais/{equino.Id}/documentos-oficiais/{doc.Id}/download");
            Assert.Equal(HttpStatusCode.OK, downloadResp.StatusCode);
            Assert.Equal("image/png", downloadResp.Content.Headers.ContentType?.MediaType);
            Assert.Equal(pngMinimo, await downloadResp.Content.ReadAsByteArrayAsync());
        }

        // 2. Resultado inválido no multipart deve retornar 400 Bad Request (não fazer fallback silencioso)
        using (var contentInvalido = new MultipartFormDataContent())
        {
            contentInvalido.Add(new StringContent(TipoDocumentoSanitarioOficial.ExameMormo.ToString()), "tipo");
            contentInvalido.Add(new StringContent("MORMO-INV"), "numeroDocumento");
            contentInvalido.Add(new StringContent("Lab"), "laboratorioOrgaoEmissor");
            contentInvalido.Add(new StringContent(hoje.ToString("yyyy-MM-dd")), "dataEmissao");
            contentInvalido.Add(new StringContent("ValorInexistente"), "resultado");

            var fileContent = new ByteArrayContent("%PDF-1.4"u8.ToArray());
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            contentInvalido.Add(fileContent, "arquivo", "mormo.pdf");

            var respInvalido = await clientProp.PostAsync($"/api/v1/animais/{equino.Id}/documentos-oficiais", contentInvalido);
            Assert.Equal(HttpStatusCode.BadRequest, respInvalido.StatusCode);
        }

        // 3. Exportação do Resumo GTA em PDF deve retornar 200 OK com application/pdf
        var gtaPdfResp = await clientProp.GetAsync($"/api/v1/animais/{equino.Id}/resumo-gta/pdf");
        Assert.Equal(HttpStatusCode.OK, gtaPdfResp.StatusCode);
        Assert.Equal("application/pdf", gtaPdfResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await gtaPdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 100);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }

    [Fact]
    public async Task Pedigree_IsolamentoMultiTenantProfundidadeEAutorizacaoSomenteLeitura_DeveFuncionarCorretamente()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientOutro = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var authProp = await RegistrarProprietarioAsync(clientProp, "produtor.ped44@vetapp.com");
        var authOutro = await RegistrarProprietarioAsync(clientOutro, "outro.ped44@vetapp.com");
        var authVet = await RegistrarVeterinarioAsync(clientVet, "vet.ped44@vetapp.com", "44551", "GO");

        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp.AccessToken);
        clientOutro.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authOutro.AccessToken);
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet.AccessToken);

        var touroOutro = await CriarAnimalAsync(clientOutro, new CriarAnimalRequest(
            "Touro Outro Produtor", EspecieAnimal.Bovino, "Nelore", 48, null, 720m, null, null));

        // 1. Não pode vincular ancestral de outro proprietário (400 Bad Request)
        var criarComPaiDeOutro = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            "Bezerro Bloqueado", EspecieAnimal.Bovino, "Nelore", 6, null, 180m, null, null, PaiId: touroOutro.Id));
        Assert.Equal(HttpStatusCode.BadRequest, criarComPaiDeOutro.StatusCode);

        // 2. Criar 3 gerações na fazenda + inativar o avô (deve permanecer visível no histórico do pedigree)
        var avo = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Touro Avô PO", EspecieAnimal.Bovino, "Nelore", 96, null, 850m, null, null, LinhagemGenetica: "Nelore PO"));
        var pai = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Touro Pai", EspecieAnimal.Bovino, "Nelore", 48, null, 700m, null, null, PaiId: avo.Id));
        var bezerro = await CriarAnimalAsync(clientProp, new CriarAnimalRequest(
            "Bezerro 44", EspecieAnimal.Bovino, "Nelore", 7, null, 210m, null, null,
            PaiId: pai.Id,
            PesoNascimentoKg: 34m,
            DataNascimento: new DateOnly(2026, 1, 1),
            PesoDesmamaKg: 214m,
            DataDesmama: new DateOnly(2026, 7, 1)));

        var delAvo = await clientProp.DeleteAsync($"/api/v1/animais/{avo.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delAvo.StatusCode);

        // 3. Profundidade 1 retorna apenas Pai; Profundidade 3 inclui Avô histórico com Ativo = false
        var pedProf1 = await clientProp.GetFromJsonAsync<PedigreeAnimalDto>($"/api/v1/animais/{bezerro.Id}/pedigree?profundidade=1");
        Assert.NotNull(pedProf1);
        Assert.Equal(1, pedProf1.Profundidade);
        Assert.Equal("Touro Pai", pedProf1.Raiz.Pai?.Nome);
        Assert.Null(pedProf1.Raiz.Pai?.Pai);

        var pedProf3 = await clientProp.GetFromJsonAsync<PedigreeAnimalDto>($"/api/v1/animais/{bezerro.Id}/pedigree?profundidade=3");
        Assert.NotNull(pedProf3);
        Assert.Equal("Touro Avô PO", pedProf3.Raiz.Pai?.Pai?.Nome);
        Assert.False(pedProf3.Raiz.Pai!.Pai!.Ativo);

        // 4. Outro proprietário e veterinário sem acesso recebem 403; veterinário com SomenteLeitura pode consultar
        Assert.Equal(HttpStatusCode.Forbidden, (await clientOutro.GetAsync($"/api/v1/animais/{bezerro.Id}/pedigree")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientVet.GetAsync($"/api/v1/animais/{bezerro.Id}/pedigree")).StatusCode);

        var conviteResp = await clientProp.PostAsJsonAsync(
            "/api/v1/acessos/conceder-direto",
            new ConcederAcessoDiretoRequest(bezerro.Id, authVet.Usuario.Id, NivelPermissaoAcesso.SomenteLeitura));
        Assert.Equal(HttpStatusCode.Created, conviteResp.StatusCode);

        var pedVet = await clientVet.GetFromJsonAsync<PedigreeAnimalDto>($"/api/v1/animais/{bezerro.Id}/pedigree?profundidade=2");
        Assert.NotNull(pedVet);
        Assert.Equal("Bezerro 44", pedVet.Raiz.Nome);
        Assert.Equal("Touro Pai", pedVet.Raiz.Pai?.Nome);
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

        var fileContent = new ByteArrayContent("%PDF-1.4 exame oficial"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(fileContent, "arquivo", $"{numero}.pdf");

        var resp = await client.PostAsync($"/api/v1/animais/{animalId}/documentos-oficiais", content);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    private static async Task<AnimalDto> CriarAnimalAsync(HttpClient client, CriarAnimalRequest request)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/animais", request);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AnimalDto>())!;
    }

    private static async Task<AuthResponseDto> RegistrarProprietarioAsync(HttpClient client, string email)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Produtor Fase 4",
            Email = email,
            Senha = "Password!2026",
            Telefone = "62999990001",
            NomePropriedade = "Haras Boa Esperança",
            EnderecoPropriedade = "Rodovia GO-010, Km 12",
            Cidade = "Goiânia",
            Estado = "GO"
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private static async Task<AuthResponseDto> RegistrarVeterinarioAsync(HttpClient client, string email, string crmv, string uf)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dra. Vet Fase 4",
            Email = email,
            Senha = "Password!2026",
            Telefone = "62988880002",
            Crmv = crmv,
            UfCrmv = uf
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }
}
