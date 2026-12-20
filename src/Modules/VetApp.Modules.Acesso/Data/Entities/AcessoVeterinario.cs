namespace VetApp.Modules.Acesso.Data.Entities;

/// <summary>
/// Entidade de domínio que representa uma autorização de acesso (ativa ou revogada) de um médico veterinário
/// a um animal específico, preservando o histórico completo de concessões e revogações.
/// </summary>
public sealed class AcessoVeterinario
{
    /// <summary>
    /// Identificador único da permissão de acesso.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador único do animal autorizado.
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador único do proprietário dono do animal que concedeu o acesso.
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Identificador único do médico veterinário autorizado.
    /// </summary>
    public Guid VeterinarioId { get; set; }

    /// <summary>
    /// Data e hora UTC em que o acesso foi concedido (resgate do convite).
    /// </summary>
    public DateTime DataConcessaoUtc { get; set; }

    /// <summary>
    /// Data e hora UTC em que o acesso foi revogado pelo proprietário, quando aplicável.
    /// </summary>
    public DateTime? DataRevogacaoUtc { get; set; }

    /// <summary>
    /// Indica se a permissão de acesso está ativa no momento.
    /// </summary>
    public bool Ativo { get; set; }
}
