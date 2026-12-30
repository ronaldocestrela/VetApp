namespace VetApp.Shared.Contracts.Reproducao;

/// <summary>
/// Tipos de eventos do ciclo reprodutivo registrados no módulo <c>Reproducao</c>.
/// </summary>
public enum TipoEventoReprodutivo
{
    /// <summary>
    /// Monta ou cobertura natural.
    /// </summary>
    CoberturaNatural = 1,

    /// <summary>
    /// Inseminação artificial (IA ou IATF).
    /// </summary>
    InseminacaoArtificial = 2,

    /// <summary>
    /// Diagnóstico de gestação (ultrassonografia, palpação transretal, etc.).
    /// </summary>
    DiagnosticoGestacao = 3,

    /// <summary>
    /// Nascimento de cria (parto).
    /// </summary>
    Parto = 4,

    /// <summary>
    /// Interrupção gestacional (aborto).
    /// </summary>
    Aborto = 5
}

/// <summary>
/// Resultado de um diagnóstico de gestação.
/// </summary>
public enum ResultadoGestacao
{
    /// <summary>
    /// Gestação confirmada (prenhe).
    /// </summary>
    Positivo = 1,

    /// <summary>
    /// Gestação não confirmada (vazia).
    /// </summary>
    Negativo = 2,

    /// <summary>
    /// Resultado inconclusivo, exigindo reavaliação posterior.
    /// </summary>
    Inconclusivo = 3
}
