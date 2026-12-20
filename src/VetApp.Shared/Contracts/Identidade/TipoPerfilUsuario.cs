namespace VetApp.Shared.Contracts.Identidade;

/// <summary>
/// Define o tipo de perfil de acesso de um usuário cadastrado no VetApp.
/// </summary>
public enum TipoPerfilUsuario
{
    /// <summary>
    /// Proprietário responsável pelo cadastro e gestão sanitária dos seus animais.
    /// </summary>
    Proprietario = 1,

    /// <summary>
    /// Médico veterinário habilitado a atender animais mediante autorização explícita do proprietário.
    /// </summary>
    Veterinario = 2
}
