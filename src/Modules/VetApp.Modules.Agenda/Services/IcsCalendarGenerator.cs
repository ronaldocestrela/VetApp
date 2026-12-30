using System.Globalization;
using System.Text;
using VetApp.Shared.Contracts.Agenda;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Implementação padrão RFC 5545 de <see cref="IIcsCalendarGenerator"/> para exportação universal de agendamentos.
/// </summary>
public sealed class IcsCalendarGenerator : IIcsCalendarGenerator
{
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="IcsCalendarGenerator"/>.
    /// </summary>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public IcsCalendarGenerator(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public string GerarIcs(AgendamentoVisitaDto visita)
    {
        ArgumentNullException.ThrowIfNull(visita);

        var dtStamp = _timeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var dtStart = DateTime.SpecifyKind(visita.InicioUtc, DateTimeKind.Utc)
            .ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var dtEnd = DateTime.SpecifyKind(visita.FimUtc, DateTimeKind.Utc)
            .ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        var statusIcs = visita.Status switch
        {
            StatusVisita.Cancelada => "CANCELLED",
            StatusVisita.Confirmada or StatusVisita.Concluida => "CONFIRMED",
            _ => "TENTATIVE"
        };

        var descricaoPartes = new List<string>();
        if (!string.IsNullOrWhiteSpace(visita.Descricao))
        {
            descricaoPartes.Add(visita.Descricao.Trim());
        }

        descricaoPartes.Add($"Veterinário: {visita.NomeVeterinario}");
        descricaoPartes.Add($"Proprietário: {visita.NomeProprietario}");
        if (!string.IsNullOrWhiteSpace(visita.NomeAnimal))
        {
            descricaoPartes.Add($"Animal: {visita.NomeAnimal}");
        }

        var sb = new StringBuilder(512);
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//VetPorte//Agenda Veterinaria//PT-BR\r\n");
        sb.Append("CALSCALE:GREGORIAN\r\n");
        sb.Append("METHOD:PUBLISH\r\n");
        sb.Append("BEGIN:VEVENT\r\n");
        sb.Append($"UID:vetapp-visita-{visita.Id:N}@vetporte.app\r\n");
        sb.Append($"DTSTAMP:{dtStamp}\r\n");
        sb.Append($"DTSTART:{dtStart}\r\n");
        sb.Append($"DTEND:{dtEnd}\r\n");
        sb.Append($"SUMMARY:{EscaparTexto(visita.Titulo)}\r\n");
        sb.Append($"DESCRIPTION:{EscaparTexto(string.Join("\n", descricaoPartes))}\r\n");

        if (!string.IsNullOrWhiteSpace(visita.LocalPropriedade))
        {
            sb.Append($"LOCATION:{EscaparTexto(visita.LocalPropriedade)}\r\n");
        }

        sb.Append($"STATUS:{statusIcs}\r\n");
        sb.Append("END:VEVENT\r\n");
        sb.Append("END:VCALENDAR\r\n");

        return sb.ToString();
    }

    private static string EscaparTexto(string texto) =>
        texto
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace("\r\n", "\\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\r", "\\n", StringComparison.Ordinal);
}
