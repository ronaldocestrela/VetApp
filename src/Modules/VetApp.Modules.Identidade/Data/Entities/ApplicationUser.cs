using Microsoft.AspNetCore.Identity;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Modules.Identidade.Data.Entities;

/// <summary>
/// Entidade de usuário do ASP.NET Core Identity estendida com os atributos de domínio do VetApp.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>
    /// Nome completo do usuário (obrigatório, máximo 150 caracteres).
    /// </summary>
    public string NomeCompleto { get; set; } = string.Empty;

    /// <summary>
    /// Telefone de contato do usuário (obrigatório, máximo 20 caracteres).
    /// </summary>
    public string Telefone { get; set; } = string.Empty;

    /// <summary>
    /// Tipo de perfil do usuário (<see cref="TipoPerfilUsuario.Proprietario"/> ou <see cref="TipoPerfilUsuario.Veterinario"/>).
    /// </summary>
    public TipoPerfilUsuario TipoPerfil { get; set; }

    /// <summary>
    /// Data e hora UTC de criação da conta.
    /// </summary>
    public DateTimeOffset DataCriacaoUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Indica se a conta do usuário está ativa para autenticação.
    /// </summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Perfil complementar quando o usuário é proprietário.
    /// </summary>
    public ProprietarioPerfil? ProprietarioPerfil { get; set; }

    /// <summary>
    /// Perfil complementar quando o usuário é médico veterinário.
    /// </summary>
    public VeterinarioPerfil? VeterinarioPerfil { get; set; }
}
