namespace VetApp.Shared.Contracts.Animais;

/// <summary>
/// Espécies de animais de grande porte suportadas pelo cadastro do VetApp.
/// </summary>
public enum EspecieAnimal
{
    /// <summary>
    /// Animal da espécie bovina (bois, vacas, bezerros).
    /// </summary>
    Bovino = 1,

    /// <summary>
    /// Animal da espécie equina (cavalos, éguas, potros).
    /// </summary>
    Equino = 2,

    /// <summary>
    /// Animal da espécie caprina (cabras, bodes, cabritos).
    /// </summary>
    Caprino = 3,

    /// <summary>
    /// Outra espécie de grande porte não listada explicitamente.
    /// </summary>
    Outro = 99
}
