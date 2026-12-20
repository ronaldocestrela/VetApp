using VetApp.Shared.Contracts.AtendimentoClinico;

namespace VetApp.Modules.AtendimentoClinico.Data.Entities;

/// <summary>
/// Entidade que representa os achados do exame físico de um sistema corporal específico
/// vinculados a um <see cref="AtendimentoClinico"/>.
/// </summary>
public sealed class ExameSistema
{
    /// <summary>
    /// Identificador único do registro de exame por sistema.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador da ficha de atendimento clínico à qual este exame pertence.
    /// </summary>
    public Guid AtendimentoClinicoId { get; set; }

    /// <summary>
    /// Sistema corporal avaliado.
    /// </summary>
    public SistemaCorporal Sistema { get; set; }

    /// <summary>
    /// Achados da inspeção visual.
    /// </summary>
    public string? Inspecao { get; set; }

    /// <summary>
    /// Achados da ausculta.
    /// </summary>
    public string? Ausculta { get; set; }

    /// <summary>
    /// Achados da palpação.
    /// </summary>
    public string? Palpacao { get; set; }

    /// <summary>
    /// Achados da percussão.
    /// </summary>
    public string? Percussao { get; set; }

    /// <summary>
    /// Navegação para o atendimento clínico proprietário deste exame.
    /// </summary>
    public AtendimentoClinico AtendimentoClinico { get; set; } = null!;
}
