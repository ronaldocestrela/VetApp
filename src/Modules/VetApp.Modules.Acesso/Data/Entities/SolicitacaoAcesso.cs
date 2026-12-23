using VetApp.Shared.Contracts.Acesso;

namespace VetApp.Modules.Acesso.Data.Entities;

/// <summary>
/// Entidade de domínio que representa uma solicitação rápida de acesso aberta por um médico veterinário
/// para análise (aprovação ou recusa) de um proprietário.
/// </summary>
public sealed class SolicitacaoAcesso
{
    /// <summary>
    /// Identificador único da solicitação de acesso.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador opcional do animal específico solicitado; quando nulo, o proprietário escolhe os animais na aprovação.
    /// </summary>
    public Guid? AnimalId { get; set; }

    /// <summary>
    /// Identificador único do proprietário destinatário da solicitação.
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Identificador único do médico veterinário solicitante.
    /// </summary>
    public Guid VeterinarioId { get; set; }

    /// <summary>
    /// Nível de permissão solicitado pelo médico veterinário.
    /// </summary>
    public NivelPermissaoAcesso NivelSolicitado { get; set; } = NivelPermissaoAcesso.EdicaoTotal;

    /// <summary>
    /// Estado atual da solicitação (<see cref="StatusSolicitacaoAcesso"/>).
    /// </summary>
    public StatusSolicitacaoAcesso Status { get; set; } = StatusSolicitacaoAcesso.Pendente;

    /// <summary>
    /// Data e hora UTC em que a solicitação foi aberta.
    /// </summary>
    public DateTime DataSolicitacaoUtc { get; set; }

    /// <summary>
    /// Data e hora UTC em que o proprietário aprovou ou recusou a solicitação, quando aplicável.
    /// </summary>
    public DateTime? DataDecisaoUtc { get; set; }
}
