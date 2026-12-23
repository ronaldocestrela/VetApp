using VetApp.Shared.Contracts.Agenda;

namespace VetApp.Modules.Agenda.Data.Entities;

/// <summary>
/// Entidade que representa uma visita clínica ou retorno agendado entre um veterinário e um proprietário.
/// </summary>
public sealed class AgendamentoVisita
{
    /// <summary>
    /// Identificador único do agendamento.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador do médico veterinário responsável pela visita.
    /// </summary>
    public Guid VeterinarioId { get; set; }

    /// <summary>
    /// Identificador do proprietário cuja propriedade receberá a visita.
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Identificador opcional do animal foco da visita ou retorno.
    /// </summary>
    public Guid? AnimalId { get; set; }

    /// <summary>
    /// Título resumido da visita (obrigatório, máximo 150 caracteres).
    /// </summary>
    public string Titulo { get; set; } = string.Empty;

    /// <summary>
    /// Descrição ou orientações adicionais (opcional, máximo 500 caracteres).
    /// </summary>
    public string? Descricao { get; set; }

    /// <summary>
    /// Local ou endereço da propriedade rural (opcional, máximo 300 caracteres).
    /// </summary>
    public string? LocalPropriedade { get; set; }

    /// <summary>
    /// Data e hora UTC de início da visita.
    /// </summary>
    public DateTime InicioUtc { get; set; }

    /// <summary>
    /// Data e hora UTC de término da visita.
    /// </summary>
    public DateTime FimUtc { get; set; }

    /// <summary>
    /// Estado atual da visita no ciclo de atendimento.
    /// </summary>
    public StatusVisita Status { get; set; } = StatusVisita.Agendada;

    /// <summary>
    /// Identificador do evento correspondente no Google Calendar, quando sincronizado.
    /// </summary>
    public string? GoogleEventId { get; set; }

    /// <summary>
    /// Data e hora UTC de criação do agendamento.
    /// </summary>
    public DateTimeOffset DataCriacaoUtc { get; set; }
}
