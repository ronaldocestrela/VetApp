using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Identidade;

/// <summary>
/// Testes de integração dos endpoints <c>PUT/GET/DELETE /api/v1/auth/veterinario/assinatura</c>.
/// </summary>
public sealed class VeterinarioAssinaturaIntegrationTests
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
    /// Valida o ciclo completo de upload, consulta autenticada, reflexo no <c>/me</c>, rejeição de arquivo inválido,
    /// bloqueio de proprietário (403) e remoção da assinatura visual.
    /// </summary>
    [Fact]
    public async Task FluxoAssinaturaVisualVeterinario_DeveValidarUploadPreviewERemocao()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientVet = factory.CreateClient();
        using var clientProp = factory.CreateClient();

        var vetAuth = await RegistrarVeterinarioAsync(clientVet, "vet.rubrica@vetapp.com", "Dr. Marcos Rubrica", "77112", "SP");
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", vetAuth.AccessToken);

        var propAuth = await RegistrarProprietarioAsync(clientProp, "prop.rubrica@vetapp.com", "Ana Produtora");
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", propAuth.AccessToken);

        // 1. Proprietário não pode cadastrar rubrica (403 Forbidden).
        using var propUpload = CriarMultipartPng(Png1x1Valido, "image/png");
        var propResp = await clientProp.PutAsync("/api/v1/auth/veterinario/assinatura", propUpload);
        Assert.Equal(HttpStatusCode.Forbidden, propResp.StatusCode);

        // 2. Antes do cadastro, GET retorna 404.
        var getAntes = await clientVet.GetAsync("/api/v1/auth/veterinario/assinatura");
        Assert.Equal(HttpStatusCode.NotFound, getAntes.StatusCode);

        // 3. Arquivo que não é PNG válido retorna 400 BadRequest.
        using var uploadInvalido = CriarMultipartPng([0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08], "image/png");
        var respInvalido = await clientVet.PutAsync("/api/v1/auth/veterinario/assinatura", uploadInvalido);
        Assert.Equal(HttpStatusCode.BadRequest, respInvalido.StatusCode);

        // 4. Upload de PNG válido retorna 200 OK e atualiza GET /me.
        using var uploadValido = CriarMultipartPng(Png1x1Valido, "image/png");
        var respValido = await clientVet.PutAsync("/api/v1/auth/veterinario/assinatura", uploadValido);
        Assert.Equal(HttpStatusCode.OK, respValido.StatusCode);

        var statusDto = await respValido.Content.ReadFromJsonAsync<VeterinarioAssinaturaStatusDto>();
        Assert.NotNull(statusDto);
        Assert.True(statusDto!.PossuiAssinaturaVisual);

        var meDto = await clientVet.GetFromJsonAsync<UsuarioMeDto>("/api/v1/auth/me");
        Assert.NotNull(meDto?.Veterinario);
        Assert.True(meDto!.Veterinario!.PossuiAssinaturaVisual);

        // 5. GET autenticado retorna a imagem PNG.
        var getDepois = await clientVet.GetAsync("/api/v1/auth/veterinario/assinatura");
        Assert.Equal(HttpStatusCode.OK, getDepois.StatusCode);
        Assert.Equal("image/png", getDepois.Content.Headers.ContentType?.MediaType);
        var bytesBaixados = await getDepois.Content.ReadAsByteArrayAsync();
        Assert.Equal(Png1x1Valido, bytesBaixados);

        // 6. DELETE remove a rubrica e GET volta a retornar 404.
        var deleteResp = await clientVet.DeleteAsync("/api/v1/auth/veterinario/assinatura");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var getAposDelete = await clientVet.GetAsync("/api/v1/auth/veterinario/assinatura");
        Assert.Equal(HttpStatusCode.NotFound, getAposDelete.StatusCode);
    }

    private static MultipartFormDataContent CriarMultipartPng(byte[] bytes, string contentType)
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(fileContent, "arquivo", "rubrica.png");
        return content;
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
            Telefone = "11988887777",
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
            Telefone = "11977776666",
            Senha = "SenhaForte123"
        });

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
    }
}
