namespace VetApp.Modules.Identidade.Data.Entities;

/// <summary>
/// Dados complementares do usuário com perfil de médico veterinário.
/// </summary>
public sealed class VeterinarioPerfil
{
    /// <summary>
    /// Identificador do usuário associado (chave primária e estrangeira 1:1 para <see cref="ApplicationUser"/>).
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Número de registro no Conselho Regional de Medicina Veterinária (obrigatório, máximo 30 caracteres).
    /// </summary>
    public string Crmv { get; set; } = string.Empty;

    /// <summary>
    /// Unidade Federativa (UF, 2 caracteres) do conselho emissor do CRMV.
    /// </summary>
    public string UfCrmv { get; set; } = string.Empty;

    /// <summary>
    /// Chave lógica do arquivo PNG da assinatura visual (rubrica) do veterinário no storage (MinIO/S3), quando cadastrada.
    /// </summary>
    public string? AssinaturaStorageKey { get; set; }

    /// <summary>
    /// Chave Pix opcional do veterinário (CPF, CNPJ, e-mail, telefone ou chave aleatória; máximo 150 caracteres).
    /// </summary>
    public string? ChavePix { get; set; }

    /// <summary>
    /// Nome do beneficiário Pix exibido no comprovante e BR Code (máximo 150 caracteres).
    /// </summary>
    public string? NomeBeneficiarioPix { get; set; }

    /// <summary>
    /// Cidade do beneficiário Pix utilizada no padrão EMVCo (opcional, máximo 60 caracteres).
    /// </summary>
    public string? CidadePix { get; set; }

    /// <summary>
    /// Navegação para a conta de usuário veterinária deste perfil.
    /// </summary>
    public ApplicationUser Usuario { get; set; } = null!;
}
