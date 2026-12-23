using VetApp.Shared.Contracts.Manejo;

namespace VetApp.Modules.Manejo.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>manejo</c> que registra o histórico de ações coletivas executadas em um lote.
/// </summary>
public sealed class OperacaoManejoLote
{
    /// <summary>
    /// Identificador único da operação de manejo coletivo.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador do lote em que a operação foi executada.
    /// </summary>
    public Guid LoteId { get; set; }

    /// <summary>
    /// Tipo da operação executada (<see cref="TipoOperacaoManejo"/>).
    /// </summary>
    public TipoOperacaoManejo TipoOperacao { get; set; }

    /// <summary>
    /// Identificador do usuário (proprietário ou veterinário) que executou a operação.
    /// </summary>
    public Guid ExecutadoPorUserId { get; set; }

    /// <summary>
    /// Data em que a operação foi realizada.
    /// </summary>
    public DateOnly DataOperacao { get; set; }

    /// <summary>
    /// Quantidade total de animais afetados pela operação.
    /// </summary>
    public int TotalAnimaisAfetados { get; set; }

    /// <summary>
    /// Resumo textual da operação ou observações complementares (opcional, máximo de 500 caracteres).
    /// </summary>
    public string? ResumoObservacoes { get; set; }

    /// <summary>
    /// Data/hora UTC de persistência do registro.
    /// </summary>
    public DateTime RegistradoEmUtc { get; set; }

    /// <summary>
    /// Navegação para o lote associado.
    /// </summary>
    public Lote Lote { get; set; } = null!;
}
