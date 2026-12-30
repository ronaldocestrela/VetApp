namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Situação consolidada de uma campanha profilática regional em relação ao rebanho elegível da propriedade.
/// </summary>
public enum StatusCampanhaProfilatica
{
    /// <summary>
    /// Nenhum animal elegível da propriedade possui registro vacinal compatível no período da campanha.
    /// </summary>
    Pendente = 1,

    /// <summary>
    /// Parte dos animais elegíveis já foi vacinada, mas ainda existem animais pendentes.
    /// </summary>
    EmAndamento = 2,

    /// <summary>
    /// Todos os animais elegíveis da propriedade possuem registro vacinal compatível no período da campanha.
    /// </summary>
    Cumprida = 3
}
