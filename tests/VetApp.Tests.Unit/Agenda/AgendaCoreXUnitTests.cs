using VetApp.Modules.Agenda.Configuration;
using VetApp.Modules.Agenda.Services;
using VetApp.Modules.Agenda.Validation;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Agenda;

/// <summary>
/// Testes unitários em xUnit para validações de agenda, geração <c>.ics</c> RFC 5545 e criptografia AES-256-GCM de tokens OAuth.
/// </summary>
public sealed class AgendaCoreXUnitTests
{
    /// <summary>
    /// Garante que intervalos com término menor ou igual ao início são rejeitados.
    /// </summary>
    [Fact]
    public void ValidarVisita_ComFimAnteriorOuIgualAoInicio_DeveRetornarErroDeValidacao()
    {
        var inicio = new DateTime(2026, 12, 24, 14, 0, 0, DateTimeKind.Utc);
        var result = AgendaValidacoes.ValidarVisita("Retorno", null, null, inicio, inicio);

        Assert.True(result.IsFailure);
        Assert.Equal("Agenda.IntervaloInvalido", result.Error.Code);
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
            Titulo: "Vacinação, Aftosa; Lote 1",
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
        Assert.Contains("SUMMARY:Vacinação\\, Aftosa\\; Lote 1\r\n", ics);
        Assert.Contains("STATUS:CONFIRMED\r\n", ics);
        Assert.Contains("END:VEVENT\r\n", ics);
        Assert.Contains("END:VCALENDAR\r\n", ics);
    }

    /// <summary>
    /// Garante que tokens OAuth são criptografados com AES-256-GCM e rejeitados caso o ciphertext seja adulterado.
    /// </summary>
    [Fact]
    public void AesGcmTokenCryptoService_DeveProtegerEDesprotegerERejeitarAdulteracao()
    {
        var settings = new GoogleCalendarSettings("id", "secret", "https://localhost/cb", "chave-secreta-aes-256-gcm-teste-32-bytes!");
        var crypto = new AesGcmTokenCryptoService(settings);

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
}
