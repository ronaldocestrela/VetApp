namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Grupo químico do princípio ativo antiparasitário utilizado no controle de rodízio e prevenção de resistência parasitária.
/// </summary>
public enum GrupoQuimicoAntiparasitario
{
    /// <summary>
    /// Lactonas macrocíclicas / avermectinas e milbemicinas (ex.: ivermectina, doramectina, moxidectina).
    /// </summary>
    Avermectinas = 1,

    /// <summary>
    /// Benzimidazóis (ex.: albendazol, fenbendazol, oxfendazol).
    /// </summary>
    Benzimidazois = 2,

    /// <summary>
    /// Imidazotiazóis (ex.: levamisol).
    /// </summary>
    Imidazotiazois = 3,

    /// <summary>
    /// Organofosforados (ex.: triclorfon, diclorvós, clorpirifós).
    /// </summary>
    Organofosforados = 4,

    /// <summary>
    /// Piretroides sintéticos (ex.: cipermetrina, deltametrina, flumetrina).
    /// </summary>
    Piretroides = 5,

    /// <summary>
    /// Salicilanilidas e fenóis substituídos (ex.: closantel, nitroxinil, rafoxanida).
    /// </summary>
    Salicilanilidas = 6,

    /// <summary>
    /// Outro grupo químico antiparasitário não listado acima.
    /// </summary>
    Outro = 99
}
