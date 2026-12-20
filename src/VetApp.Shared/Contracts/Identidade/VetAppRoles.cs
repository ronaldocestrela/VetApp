namespace VetApp.Shared.Contracts.Identidade;

/// <summary>
/// Centraliza os nomes das roles oficiais utilizadas na autorização do VetApp.
/// </summary>
public static class VetAppRoles
{
    /// <summary>
    /// Role atribuída aos usuários com perfil de proprietário de animais.
    /// </summary>
    public const string Proprietario = "Proprietario";

    /// <summary>
    /// Role atribuída aos médicos veterinários cadastrados na plataforma.
    /// </summary>
    public const string Veterinario = "Veterinario";

    /// <summary>
    /// Lista somente leitura com todas as roles fixas do sistema.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Proprietario,
        Veterinario
    ];

    /// <summary>
    /// Converte um <see cref="TipoPerfilUsuario"/> para o respectivo nome de role.
    /// </summary>
    /// <param name="tipoPerfil">Tipo de perfil do usuário.</param>
    /// <returns>Nome da role correspondente.</returns>
    public static string FromTipoPerfil(TipoPerfilUsuario tipoPerfil) =>
        tipoPerfil switch
        {
            TipoPerfilUsuario.Proprietario => Proprietario,
            TipoPerfilUsuario.Veterinario => Veterinario,
            _ => throw new ArgumentOutOfRangeException(nameof(tipoPerfil), tipoPerfil, "Tipo de perfil inválido.")
        };
}
