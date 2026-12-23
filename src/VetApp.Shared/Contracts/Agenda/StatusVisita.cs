namespace VetApp.Shared.Contracts.Agenda;

/// <summary>
/// Estado do ciclo de vida de uma visita ou retorno agendado no módulo <c>Agenda</c>.
/// </summary>
public enum StatusVisita
{
    /// <summary>
    /// Visita agendada aguardando confirmação ou execução.
    /// </summary>
    Agendada = 1,

    /// <summary>
    /// Visita confirmada entre veterinário e proprietário.
    /// </summary>
    Confirmada = 2,

    /// <summary>
    /// Visita concluída em campo.
    /// </summary>
    Concluida = 3,

    /// <summary>
    /// Visita cancelada.
    /// </summary>
    Cancelada = 4
}
