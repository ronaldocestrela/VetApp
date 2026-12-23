using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Web;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Tests.Integration.Infrastructure;
using Xunit;

namespace VetApp.Tests.Integration.Agenda;

/// <summary>
/// Testes de integração ponta a ponta para o módulo <c>Agenda</c> (CRUD de visitas, exportação <c>.ics</c> e fluxo Google Calendar OAuth 2.0).
/// </summary>
public sealed class AgendaEndpointsIntegrationTests
{
    /// <summary>
    /// Valida conexão OAuth simulada com Google Calendar, criação de visita sincronizada, confirmação pelo proprietário e exportação <c>.ics</c>.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoAgenda_GoogleOAuthVisitaEIcs_DeveFuncionarPontaAPonta()
    {
        await using var factory = new VetAppWebApplicationFactory();
        using var clientProp = factory.CreateClient();
        using var clientVet = factory.CreateClient();

        var regProp = await clientProp.PostAsJsonAsync("/api/v1/auth/registrar-proprietario", new RegistrarProprietarioRequest
        {
            NomeCompleto = "Produtor Agenda",
            Email = "prop.agenda@vetporte.com.br",
            Telefone = "62988880001",
            Senha = "Password123",
            NomePropriedade = "Estância Horizonte"
        });
        var authProp = await regProp.Content.ReadFromJsonAsync<AuthResponseDto>();
        clientProp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authProp!.AccessToken);

        var regVet = await clientVet.PostAsJsonAsync("/api/v1/auth/registrar-veterinario", new RegistrarVeterinarioRequest
        {
            NomeCompleto = "Dra. Beatriz Agenda",
            Email = "vet.agenda@vetporte.com.br",
            Telefone = "62988880002",
            Senha = "Password123",
            Crmv = "77456",
            UfCrmv = "MG"
        });
        var authVet = await regVet.Content.ReadFromJsonAsync<AuthResponseDto>();
        clientVet.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authVet!.AccessToken);

        // 1. Conectar Google Calendar (fluxo conectar -> callback com state assinado)
        var conectarResp = await clientVet.GetAsync("/api/v1/agenda/google/conectar");
        Assert.Equal(HttpStatusCode.OK, conectarResp.StatusCode);
        var conectarDto = await conectarResp.Content.ReadFromJsonAsync<GoogleConectarResponseDto>();
        Assert.NotNull(conectarDto);

        var uri = new Uri(conectarDto!.AuthorizationUrl);
        var state = HttpUtility.ParseQueryString(uri.Query)["state"];
        Assert.False(string.IsNullOrWhiteSpace(state));

        using var anonClient = factory.CreateClient();
        var callbackResp = await anonClient.GetAsync($"/api/v1/agenda/google/callback?code=auth-code-123&state={Uri.EscapeDataString(state!)}");
        Assert.Equal(HttpStatusCode.OK, callbackResp.StatusCode);
        var statusGoogle = await callbackResp.Content.ReadFromJsonAsync<StatusIntegracaoGoogleDto>();
        Assert.True(statusGoogle!.Conectado);

        // 2. Criar visita (sincroniza automaticamente com InMemoryGoogleCalendarClient)
        var inicio = new DateTime(2026, 12, 26, 13, 0, 0, DateTimeKind.Utc);
        var fim = inicio.AddHours(2);

        var criarResp = await clientVet.PostAsJsonAsync("/api/v1/agenda/visitas", new CriarAgendamentoVisitaRequest
        {
            ProprietarioId = authProp.Usuario.Id,
            Titulo = "Retorno clínico equinos",
            Descricao = "Revisão pós-tratamento",
            InicioUtc = inicio,
            FimUtc = fim
        });
        Assert.Equal(HttpStatusCode.Created, criarResp.StatusCode);
        var visita = await criarResp.Content.ReadFromJsonAsync<AgendamentoVisitaDto>();
        Assert.NotNull(visita);
        Assert.False(string.IsNullOrWhiteSpace(visita!.GoogleEventId));
        Assert.Equal("Estância Horizonte", visita.LocalPropriedade);

        // 3. Proprietário confirma visita (e não pode marcar como Concluida)
        var concluirPropResp = await clientProp.PatchAsJsonAsync(
            $"/api/v1/agenda/visitas/{visita.Id}/status",
            new AtualizarStatusVisitaRequest { Status = StatusVisita.Concluida });
        Assert.Equal(HttpStatusCode.Forbidden, concluirPropResp.StatusCode);

        var confirmarPropResp = await clientProp.PatchAsJsonAsync(
            $"/api/v1/agenda/visitas/{visita.Id}/status",
            new AtualizarStatusVisitaRequest { Status = StatusVisita.Confirmada });
        Assert.Equal(HttpStatusCode.OK, confirmarPropResp.StatusCode);

        // 4. Exportar .ics (RFC 5545)
        var icsResp = await clientProp.GetAsync($"/api/v1/agenda/visitas/{visita.Id}/ics");
        Assert.Equal(HttpStatusCode.OK, icsResp.StatusCode);
        Assert.Equal("text/calendar", icsResp.Content.Headers.ContentType?.MediaType);
        var icsTexto = await icsResp.Content.ReadAsStringAsync();
        Assert.Contains("BEGIN:VCALENDAR", icsTexto);
        Assert.Contains("SUMMARY:Retorno clínico equinos", icsTexto);
        Assert.Contains("STATUS:CONFIRMED", icsTexto);

        // 5. Desconectar Google Calendar
        var desconectarResp = await clientVet.DeleteAsync("/api/v1/agenda/google/desconectar");
        Assert.Equal(HttpStatusCode.NoContent, desconectarResp.StatusCode);
    }
}
