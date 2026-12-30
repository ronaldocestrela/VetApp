using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.AtendimentoClinico;

/// <summary>
/// Testes de integração ponta a ponta para emissão, download de PDF e verificação pública de documentos clínicos
/// (<c>/api/v1/documentos-clinicos</c>).
/// </summary>
public sealed class DocumentosClinicosEndpointsIntegrationTests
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
    /// Valida emissão de Receita, Laudo e Atestado, bloqueio para veterinário <c>SomenteLeitura</c>,
    /// geração de PDF válido com rubrica cadastrada e consulta pública via código de verificação.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoDocumentosClinicos_DeveEmitirGerarPdfEVerificarPublicamente()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();
        using var clientAnonimo = factory.CreateClient();

        var propAuth = await RegistrarProprietarioAsync(clientProp, "prop.docs@vetapp.com", "Fazenda Boa Vista");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", propAuth.AccessToken);

        var vetAuth = await RegistrarVeterinarioAsync(clientVet, "vet.docs@vetapp.com", "Dra. Beatriz Vet", "55667", "MG");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", vetAuth.AccessToken);

        // Cadastra rubrica do veterinário para aparecer nos PDFs.
        using (var form = new MultipartFormDataContent())
        {
            var img = new ByteArrayContent(Png1x1Valido);
            img.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(img, "arquivo", "rubrica.png");
            var rubricaResp = await clientVet.PutAsync("/api/v1/auth/veterinario/assinatura", form);
            Assert.Equal(HttpStatusCode.OK, rubricaResp.StatusCode);
        }

        // Proprietário cadastra animal.
        var animalResp = await clientProp.PostAsJsonAsync("/api/v1/animais", new CriarAnimalRequest(
            Nome: "Sultão",
            Especie: EspecieAnimal.Equino,
            Raca: "Quarto de Milha",
            IdadeMeses: 48,
            TamanhoCm: 155m,
            PesoKg: 480m,
            Alimentacao: "Feno e ração balanceada",
            AmbienteVive: "Baia"));
        Assert.Equal(HttpStatusCode.Created, animalResp.StatusCode);
        var animal = (await animalResp.Content.ReadFromJsonAsync<AnimalDto>())!;

        // Concede acesso SomenteLeitura ao veterinário.
        var concessaoLeitura = await clientProp.PostAsJsonAsync("/api/v1/acessos/conceder-direto", new ConcederAcessoDiretoRequest(
            AnimalId: animal.Id,
            VeterinarioId: vetAuth.Usuario.Id,
            NivelPermissao: NivelPermissaoAcesso.SomenteLeitura));
        Assert.Equal(HttpStatusCode.Created, concessaoLeitura.StatusCode);
        var acessoDto = (await concessaoLeitura.Content.ReadFromJsonAsync<AcessoVeterinarioDto>())!;

        var requestReceita = new EmitirDocumentoClinicoRequest
        {
            AnimalId = animal.Id,
            Tipo = TipoDocumentoClinico.Receita,
            Receita = new ConteudoReceitaDto
            {
                Itens =
                [
                    new ItemPrescricaoReceitaDto
                    {
                        Medicamento = "Fenilbutazona",
                        Dosagem = "10 mL IV",
                        Frequencia = "A cada 24h",
                        Duracao = "3 dias"
                    }
                ],
                OrientacoesGerais = "Administrar após alimentação.",
                ValidadeDias = 15
            }
        };

        // 1. Veterinário SomenteLeitura recebe 403 Forbidden ao tentar emitir documento.
        var bloqueadoResp = await clientVet.PostAsJsonAsync("/api/v1/documentos-clinicos", requestReceita);
        Assert.Equal(HttpStatusCode.Forbidden, bloqueadoResp.StatusCode);

        // 2. Proprietário promove acesso para EdicaoTotal.
        var patchPermissao = await clientProp.PatchAsJsonAsync(
            $"/api/v1/acessos/{acessoDto.Id}/permissao",
            new AtualizarPermissaoAcessoRequest(NivelPermissaoAcesso.EdicaoTotal));
        Assert.Equal(HttpStatusCode.OK, patchPermissao.StatusCode);

        // 3. Veterinário emite Receita, Laudo e Atestado.
        var receitaResp = await clientVet.PostAsJsonAsync("/api/v1/documentos-clinicos", requestReceita);
        Assert.Equal(HttpStatusCode.Created, receitaResp.StatusCode);
        var receita = (await receitaResp.Content.ReadFromJsonAsync<DocumentoClinicoDetalheDto>())!;
        Assert.False(string.IsNullOrWhiteSpace(receita.CodigoVerificacao));

        var laudoResp = await clientVet.PostAsJsonAsync("/api/v1/documentos-clinicos", new EmitirDocumentoClinicoRequest
        {
            AnimalId = animal.Id,
            Tipo = TipoDocumentoClinico.Laudo,
            Laudo = new ConteudoLaudoDto
            {
                Titulo = "Laudo de Avaliação Locomotora",
                HistoricoAchados = "Sem claudicação ao trote.",
                ConclusaoTecnica = "Sistema locomotor íntegro."
            }
        });
        Assert.Equal(HttpStatusCode.Created, laudoResp.StatusCode);

        var atestadoResp = await clientVet.PostAsJsonAsync("/api/v1/documentos-clinicos", new EmitirDocumentoClinicoRequest
        {
            AnimalId = animal.Id,
            Tipo = TipoDocumentoClinico.Atestado,
            Atestado = new ConteudoAtestadoDto
            {
                Finalidade = "Atestado de Sanidade",
                TextoDeclaratorio = "Atesto sanidade clínica do animal."
            }
        });
        Assert.Equal(HttpStatusCode.Created, atestadoResp.StatusCode);

        // 4. Proprietário lista os 3 documentos e baixa o PDF da receita.
        var lista = await clientProp.GetFromJsonAsync<List<DocumentoClinicoResumoDto>>(
            $"/api/v1/documentos-clinicos/animal/{animal.Id}");
        Assert.NotNull(lista);
        Assert.Equal(3, lista!.Count);

        var pdfResp = await clientProp.GetAsync($"/api/v1/documentos-clinicos/{receita.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        // 5. Endpoint público de verificação funciona sem autenticação.
        var verifResp = await clientAnonimo.GetAsync($"/api/v1/documentos-clinicos/verificar/{receita.CodigoVerificacao}");
        Assert.Equal(HttpStatusCode.OK, verifResp.StatusCode);
        var verif = await verifResp.Content.ReadFromJsonAsync<VerificacaoDocumentoPublicoDto>();
        Assert.NotNull(verif);
        Assert.True(verif!.Valido);
        Assert.Equal(TipoDocumentoClinico.Receita, verif.Tipo);
        Assert.Equal("Dra. Beatriz Vet", verif.NomeVeterinario);
        Assert.Equal("55667", verif.CrmvVeterinario);
        Assert.Equal("Sultão", verif.NomeAnimal);

        // 6. Código inexistente retorna 404 NotFound.
        var verifInexistente = await clientAnonimo.GetAsync("/api/v1/documentos-clinicos/verificar/ZZZZ-9999-XXXX");
        Assert.Equal(HttpStatusCode.NotFound, verifInexistente.StatusCode);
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
            Telefone = "31988887777",
            Senha = "SenhaForte123",
            Crmv = crmv,
            UfCrmv = uf
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }

    private static async Task<AuthResponseDto> RegistrarProprietarioAsync(
        HttpClient client,
        string email,
        string nome)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = nome,
            Email = email,
            Telefone = "31977776666",
            Senha = "SenhaForte123"
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }
}
