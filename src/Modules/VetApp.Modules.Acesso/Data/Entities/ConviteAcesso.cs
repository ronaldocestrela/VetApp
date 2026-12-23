using VetApp.Shared.Contracts.Acesso;

namespace VetApp.Modules.Acesso.Data.Entities;

/// <summary>
/// Entidade de domínio que representa um convite temporário (24h) gerado pelo proprietário para compartilhar
/// um animal específico com um médico veterinário.
/// </summary>
public sealed class ConviteAcesso
{
    /// <summary>
    /// Identificador único do convite de acesso.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador único do animal ao qual o convite concede acesso.
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador único do proprietário que gerou o convite.
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Código alfanumérico único de 8 caracteres em maiúsculo para resgate pelo veterinário.
    /// </summary>
    public string CodigoAcesso { get; set; } = string.Empty;

    /// <summary>
    /// Nível de permissão que será concedido ao veterinário no momento do resgate do convite.
    /// </summary>
    public NivelPermissaoAcesso NivelPermissao { get; set; } = NivelPermissaoAcesso.EdicaoTotal;

    /// <summary>
    /// Data e hora UTC de criação do convite.
    /// </summary>
    public DateTime DataCriacaoUtc { get; set; }

    /// <summary>
    /// Data e hora UTC de expiração do convite (24 horas após a criação).
    /// </summary>
    public DateTime ExpiraEmUtc { get; set; }

    /// <summary>
    /// Indica se o convite já foi resgatado e consumido por um médico veterinário.
    /// </summary>
    public bool Utilizado { get; set; }

    /// <summary>
    /// Data e hora UTC em que o convite foi utilizado, quando aplicável.
    /// </summary>
    public DateTime? DataUtilizacaoUtc { get; set; }
}
