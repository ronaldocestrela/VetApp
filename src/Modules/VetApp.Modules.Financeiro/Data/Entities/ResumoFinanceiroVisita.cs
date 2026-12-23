namespace VetApp.Modules.Financeiro.Data.Entities;

/// <summary>
/// Entidade que armazena o resumo financeiro de uma visita clínica (honorários, medicações, deslocamento e desconto)
/// para exibição e inclusão opcional com pagamento Pix no PDF da ficha clínica.
/// </summary>
public sealed class ResumoFinanceiroVisita
{
    /// <summary>
    /// Identificador único do resumo financeiro da visita.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador único do atendimento clínico associado (relacionamento 1:1 lógico entre módulos).
    /// </summary>
    public Guid AtendimentoId { get; set; }

    /// <summary>
    /// Identificador do médico veterinário responsável pelo atendimento e cobrança.
    /// </summary>
    public Guid VeterinarioId { get; set; }

    /// <summary>
    /// Valor dos honorários ou consulta veterinária.
    /// </summary>
    public decimal ValorConsulta { get; set; }

    /// <summary>
    /// Valor total de medicações e insumos aplicados na visita.
    /// </summary>
    public decimal ValorMedicacoes { get; set; }

    /// <summary>
    /// Valor de deslocamento até a propriedade.
    /// </summary>
    public decimal ValorDeslocamento { get; set; }

    /// <summary>
    /// Valor de desconto concedido.
    /// </summary>
    public decimal Desconto { get; set; }

    /// <summary>
    /// Valor líquido total calculado (<c>ValorConsulta + ValorMedicacoes + ValorDeslocamento - Desconto</c>).
    /// </summary>
    public decimal ValorTotal { get; set; }

    /// <summary>
    /// Observações opcionais de pagamento (máximo 500 caracteres).
    /// </summary>
    public string? ObservacoesPagamento { get; set; }

    /// <summary>
    /// Indica se a seção financeira e os dados Pix devem ser incluídos no PDF da ficha clínica.
    /// </summary>
    public bool IncluirNoPdf { get; set; } = true;

    /// <summary>
    /// Data e hora UTC da última atualização do resumo financeiro.
    /// </summary>
    public DateTimeOffset DataAtualizacaoUtc { get; set; }
}
