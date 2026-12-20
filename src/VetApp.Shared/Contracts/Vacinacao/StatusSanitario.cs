namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Situação calculada de um registro sanitário em relação à data prevista da próxima dose.
/// </summary>
public enum StatusSanitario
{
    /// <summary>
    /// Aplicação em dia (sem próxima dose prevista ou com prazo superior à janela de alerta).
    /// </summary>
    EmDia = 1,

    /// <summary>
    /// Próxima dose dentro da janela de alerta (hoje até 30 dias adiante).
    /// </summary>
    ProximaDoVencimento = 2,

    /// <summary>
    /// Próxima dose com data anterior à data atual.
    /// </summary>
    Vencida = 3
}
