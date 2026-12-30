namespace VetApp.Shared.Contracts.Manejo;

/// <summary>
/// Tipo de operação de manejo coletivo executada sobre um lote ou piquete.
/// </summary>
public enum TipoOperacaoManejo
{
    /// <summary>
    /// Aplicação coletiva de vacina em animais do lote.
    /// </summary>
    Vacinacao = 1,

    /// <summary>
    /// Aplicação coletiva de vermífugo ou antiparasitário em animais do lote.
    /// </summary>
    Vermifugacao = 2,

    /// <summary>
    /// Registro coletivo de pesagens dos animais do lote.
    /// </summary>
    Pesagem = 3
}
