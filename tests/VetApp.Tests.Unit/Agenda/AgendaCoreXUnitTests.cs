using System.Net;
using System.Text;
using System.Text.Json;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Modules.Agenda.Services;
using VetApp.Modules.Agenda.Validation;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Agenda;

/// <summary>
/// Testes unitários em xUnit para validações de agenda, geração <c>.ics</c> RFC 5545,
/// criptografia AES-256-GCM de tokens OAuth e cliente HTTP <see cref="GoogleCalendarClient"/>.
/// </summary>
public sealed class AgendaCoreXUnitTests
{
    private static readonly GoogleCalendarSettings SettingsValidas = new(
        ClientId: "client-id-teste",
        ClientSecret: "client-secret-teste",
        RedirectUri: "https://localhost:7145/api/v1/agenda/google/callback",
        TokenEncryptionKey: "chave-secreta-aes-256-gcm-teste-32-bytes!");

    /// <summary>
    /// Garante que intervalos com término menor ou igual ao início são rejeitados.
    /// </summary>
    [Fact]
    public void ValidarVisita_ComFimAnteriorOuIgualAoInicio_DeveRetornarErroDeValidacao()
    {
        var inicio = new DateTime(2026, 12, 24, 14, 0, 0, DateTimeKind.Utc);

        var igual = AgendaValidacoes.ValidarVisita("Retorno", null, null, inicio, inicio);
        var anterior = AgendaValidacoes.ValidarVisita("Retorno", null, null, inicio, inicio.AddMinutes(-15));

        Assert.True(igual.IsFailure);
        Assert.Equal("Agenda.IntervaloInvalido", igual.Error.Code);
        Assert.True(anterior.IsFailure);
        Assert.Equal("Agenda.IntervaloInvalido", anterior.Error.Code);
    }

    /// <summary>
    /// Garante que título obrigatório e limites máximos de título, descrição e local são validados corretamente.
    /// </summary>
    [Fact]
    public void ValidarVisita_ComCamposObrigatoriosOuTamanhosExcedidos_DeveRetornarErroDeValidacao()
    {
        var inicio = new DateTime(2026, 12, 24, 14, 0, 0, DateTimeKind.Utc);
        var fim = inicio.AddHours(1);

        var semTitulo = AgendaValidacoes.ValidarVisita("   ", null, null, inicio, fim);
        var tituloLongo = AgendaValidacoes.ValidarVisita(new string('A', 151), null, null, inicio, fim);
        var descLonga = AgendaValidacoes.ValidarVisita("Retorno", new string('D', 501), null, inicio, fim);
        var localLongo = AgendaValidacoes.ValidarVisita("Retorno", null, new string('L', 301), inicio, fim);
        var statusInvalido = AgendaValidacoes.ValidarStatus((StatusVisita)99);

        Assert.Equal("Agenda.TituloObrigatorio", semTitulo.Error.Code);
        Assert.Equal("Agenda.TituloMuitoLongo", tituloLongo.Error.Code);
        Assert.Equal("Agenda.DescricaoMuitoLonga", descLonga.Error.Code);
        Assert.Equal("Agenda.LocalMuitoLongo", localLongo.Error.Code);
        Assert.Equal("Agenda.StatusInvalido", statusInvalido.Error.Code);
    }

    /// <summary>
    /// Garante que o gerador <c>.ics</c> produz arquivo RFC 5545 válido com escape de caracteres especiais.
    /// </summary>
    [Fact]
    public void GerarIcs_DeveProduzirCalendarioRfc5545Valido()
    {
        var generator = new IcsCalendarGenerator(TimeProvider.System);
        var visita = new AgendamentoVisitaDto(
            Id: Guid.NewGuid(),
            VeterinarioId: Guid.NewGuid(),
            NomeVeterinario: "Dra. Ana",
            ProprietarioId: Guid.NewGuid(),
            NomeProprietario: "Sr. José",
            AnimalId: null,
            NomeAnimal: "Trovão",
            Titulo: "Vacinação, Aftosa; Lote \\1",
            Descricao: "Levar geladeira portátil\nConfirmar horário",
            LocalPropriedade: "Fazenda Boa Esperança",
            InicioUtc: new DateTime(2026, 12, 25, 13, 0, 0, DateTimeKind.Utc),
            FimUtc: new DateTime(2026, 12, 25, 14, 30, 0, DateTimeKind.Utc),
            Status: StatusVisita.Confirmada,
            GoogleEventId: null,
            DataCriacaoUtc: DateTimeOffset.UtcNow);

        var ics = generator.GerarIcs(visita);

        Assert.Contains("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains("VERSION:2.0\r\n", ics);
        Assert.Contains("BEGIN:VEVENT\r\n", ics);
        Assert.Contains("DTSTART:20261225T130000Z\r\n", ics);
        Assert.Contains("DTEND:20261225T143000Z\r\n", ics);
        Assert.Contains("SUMMARY:Vacinação\\, Aftosa\\; Lote \\\\1\r\n", ics);
        Assert.Contains("LOCATION:Fazenda Boa Esperança\r\n", ics);
        Assert.Contains("STATUS:CONFIRMED\r\n", ics);
        Assert.Contains("END:VEVENT\r\n", ics);
        Assert.Contains("END:VCALENDAR\r\n", ics);
    }

    /// <summary>
    /// Garante que o gerador <c>.ics</c> mapeia corretamente status <c>CANCELLED</c>/<c>TENTATIVE</c> e omite <c>LOCATION</c> quando ausente.
    /// </summary>
    [Fact]
    public void GerarIcs_ComStatusCanceladaEAgendadaSemLocal_DeveMapearCorretamente()
    {
        var generator = new IcsCalendarGenerator(TimeProvider.System);
        var baseVisita = new AgendamentoVisitaDto(
            Id: Guid.NewGuid(),
            VeterinarioId: Guid.NewGuid(),
            NomeVeterinario: "Dr. Carlos",
            ProprietarioId: Guid.NewGuid(),
            NomeProprietario: "Sra. Maria",
            AnimalId: null,
            NomeAnimal: null,
            Titulo: "Visita técnica",
            Descricao: null,
            LocalPropriedade: null,
            InicioUtc: new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc),
            FimUtc: new DateTime(2026, 12, 26, 11, 0, 0, DateTimeKind.Utc),
            Status: StatusVisita.Cancelada,
            GoogleEventId: null,
            DataCriacaoUtc: DateTimeOffset.UtcNow);

        var icsCancelada = generator.GerarIcs(baseVisita);
        var icsAgendada = generator.GerarIcs(baseVisita with { Status = StatusVisita.Agendada });

        Assert.Contains("STATUS:CANCELLED\r\n", icsCancelada);
        Assert.DoesNotContain("LOCATION:", icsCancelada);
        Assert.Contains("STATUS:TENTATIVE\r\n", icsAgendada);
    }

    /// <summary>
    /// Garante que tokens OAuth são criptografados com AES-256-GCM e rejeitados caso o ciphertext seja adulterado.
    /// </summary>
    [Fact]
    public void AesGcmTokenCryptoService_DeveProtegerEDesprotegerERejeitarAdulteracao()
    {
        var crypto = new AesGcmTokenCryptoService(SettingsValidas);

        var protectedResult = crypto.Protect("ya29.super-secret-oauth-token");
        Assert.True(protectedResult.IsSuccess);
        Assert.NotEqual("ya29.super-secret-oauth-token", protectedResult.Value);

        var unprotectedResult = crypto.Unprotect(protectedResult.Value);
        Assert.True(unprotectedResult.IsSuccess);
        Assert.Equal("ya29.super-secret-oauth-token", unprotectedResult.Value);

        var adulterado = Convert.ToBase64String(Convert.FromBase64String(protectedResult.Value).Reverse().ToArray());
        var falhaResult = crypto.Unprotect(adulterado);
        Assert.True(falhaResult.IsFailure);
        Assert.Equal(ErrorType.Failure, falhaResult.Error.Type);
    }

    /// <summary>
    /// Garante que <see cref="GoogleCalendarClient.ConstruirUrlAutorizacao"/> inclui os parâmetros OAuth esperados e falha quando não configurado.
    /// </summary>
    [Fact]
    public void GoogleCalendarClient_ConstruirUrlAutorizacao_DeveValidarConfiguracaoEMontarUrl()
    {
        using var http = new HttpClient(new StubHttpMessageHandler((_, _) => throw new NotImplementedException()));

        var naoConfigurado = new GoogleCalendarClient(http, new GoogleCalendarSettings(null, null, null, null), TimeProvider.System);
        var erro = naoConfigurado.ConstruirUrlAutorizacao("state-1");
        Assert.True(erro.IsFailure);
        Assert.Equal("Agenda.GoogleNaoConfigurado", erro.Error.Code);

        var configurado = new GoogleCalendarClient(http, SettingsValidas, TimeProvider.System);
        var sucesso = configurado.ConstruirUrlAutorizacao("state-assinado-xyz");
        Assert.True(sucesso.IsSuccess);
        Assert.Contains("https://accounts.google.com/o/oauth2/v2/auth?", sucesso.Value);
        Assert.Contains("client_id=client-id-teste", sucesso.Value);
        Assert.Contains("access_type=offline", sucesso.Value);
        Assert.Contains("state=state-assinado-xyz", sucesso.Value);
    }

    /// <summary>
    /// Garante que <see cref="GoogleCalendarClient"/> troca código OAuth por tokens, renova access token e trata falhas HTTP/rede.
    /// </summary>
    [Fact]
    public async Task GoogleCalendarClient_TrocarERenovarTokens_ComMockHttp_DeveTratarSucessoEFalha()
    {
        HttpRequestMessage? ultimaReq = null;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            ultimaReq = req;
            if (req.RequestUri!.ToString().Contains("oauth2.googleapis.com/token"))
            {
                var json = JsonSerializer.Serialize(new
                {
                    access_token = "ya29.novo-token",
                    refresh_token = "1//refresh-novo",
                    expires_in = 3600
                });
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
        });

        using var http = new HttpClient(handler);
        var client = new GoogleCalendarClient(http, SettingsValidas, TimeProvider.System);

        var troca = await client.TrocarCodigoPorTokensAsync("codigo-oauth-123");
        Assert.True(troca.IsSuccess);
        Assert.Equal("ya29.novo-token", troca.Value.AccessToken);
        Assert.Equal("1//refresh-novo", troca.Value.RefreshToken);
        Assert.NotNull(ultimaReq);

        var renova = await client.RenovarAccessTokenAsync("1//refresh-novo");
        Assert.True(renova.IsSuccess);
        Assert.Equal("ya29.novo-token", renova.Value.AccessToken);
        Assert.Equal("1//refresh-novo", renova.Value.RefreshToken);

        using var httpErro = new HttpClient(new StubHttpMessageHandler((_, _) => throw new HttpRequestException("sem rede")));
        var clientErro = new GoogleCalendarClient(httpErro, SettingsValidas, TimeProvider.System);
        var falhaRede = await clientErro.TrocarCodigoPorTokensAsync("codigo-oauth-123");
        Assert.True(falhaRede.IsFailure);
        Assert.Equal("Agenda.GoogleIndisponivel", falhaRede.Error.Code);
    }

    /// <summary>
    /// Garante que <see cref="GoogleCalendarClient"/> usa POST ao criar, PATCH ao atualizar e trata 404/410 como sucesso na exclusão.
    /// </summary>
    [Fact]
    public async Task GoogleCalendarClient_CriarAtualizarEExcluirEvento_ComMockHttp_DeveUsarVerbosCorretos()
    {
        var metodos = new List<HttpMethod>();
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            metodos.Add(req.Method);
            if (req.Method == HttpMethod.Delete)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Gone));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"evt-google-42"}""", Encoding.UTF8, "application/json")
            });
        });

        using var http = new HttpClient(handler);
        var client = new GoogleCalendarClient(http, SettingsValidas, TimeProvider.System);
        var payload = new GoogleCalendarEventPayload(
            "Retorno clínico",
            "Avaliação",
            "Fazenda Norte",
            new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 27, 13, 0, 0, DateTimeKind.Utc));

        var criado = await client.CriarOuAtualizarEventoAsync("tok", "primary", null, payload);
        var atualizado = await client.CriarOuAtualizarEventoAsync("tok", "primary", "evt-google-42", payload);
        var excluido = await client.ExcluirEventoAsync("tok", "primary", "evt-google-42");

        Assert.True(criado.IsSuccess);
        Assert.Equal("evt-google-42", criado.Value);
        Assert.True(atualizado.IsSuccess);
        Assert.True(excluido.IsSuccess);
        Assert.Equal([HttpMethod.Post, HttpMethod.Patch, HttpMethod.Delete], metodos);
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
