namespace VetApp.Modules.Identidade.Data.Entities;

/// <summary>
/// Dados complementares do usuário com perfil de proprietário de animais.
/// </summary>
public sealed class ProprietarioPerfil
{
    /// <summary>
    /// Identificador do usuário associado (chave primária e estrangeira 1:1 para <see cref="ApplicationUser"/>).
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Nome da fazenda, haras ou propriedade rural (máximo 150 caracteres).
    /// </summary>
    public string? NomePropriedade { get; set; }

    /// <summary>
    /// Endereço completo ou localização rural da propriedade (máximo 300 caracteres).
    /// </summary>
    public string? EnderecoPropriedade { get; set; }

    /// <summary>
    /// Município onde a propriedade está localizada (máximo 100 caracteres).
    /// </summary>
    public string? Cidade { get; set; }

    /// <summary>
    /// Unidade Federativa (UF, 2 caracteres) da propriedade.
    /// </summary>
    public string? Estado { get; set; }

    /// <summary>
    /// Navegação para a conta de usuário proprietária deste perfil.
    /// </summary>
    public ApplicationUser Usuario { get; set; } = null!;
}
