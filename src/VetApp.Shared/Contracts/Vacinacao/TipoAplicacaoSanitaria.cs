namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Tipo de aplicação sanitária registrada no cartão do animal.
/// </summary>
public enum TipoAplicacaoSanitaria
{
    /// <summary>
    /// Aplicação de vacina imunizante.
    /// </summary>
    Vacina = 1,

    /// <summary>
    /// Aplicação de vermífugo ou antiparasitário interno.
    /// </summary>
    Vermifugo = 2,

    /// <summary>
    /// Aplicação de carrapaticida ou ectoparasiticida.
    /// </summary>
    Carrapaticida = 3
}
