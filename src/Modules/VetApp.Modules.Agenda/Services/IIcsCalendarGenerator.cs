using VetApp.Shared.Contracts.Agenda;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Contrato para geração de arquivos de calendário padrão iCalendar (<c>.ics</c>, RFC 5545).
/// </summary>
public interface IIcsCalendarGenerator
{
    /// <summary>
    /// Gera o conteúdo textual <c>.ics</c> compatível com RFC 5545 para uma visita agendada.
    /// </summary>
    /// <param name="visita">Dados da visita agendada.</param>
    /// <returns>Conteúdo textual <c>VCALENDAR</c> com terminação CRLF.</returns>
    string GerarIcs(AgendamentoVisitaDto visita);
}
