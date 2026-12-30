using VetApp.Shared.Contracts.Financeiro;

namespace VetApp.Modules.Financeiro.Data.Entities;

/// <summary>
/// Entidade que representa um lançamento de custo operacional vinculado a uma propriedade, animal, lote ou atendimento.
/// </summary>
public sealed class LancamentoCusto
{
    /// <summary>
    /// Identificador único do lançamento de custo.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador do proprietário titular da propriedade.
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Identificador opcional do animal diretamente associado ao custo.
    /// </summary>
    public Guid? AnimalId { get; set; }

    /// <summary>
    /// Identificador opcional do lote associado ao custo.
    /// </summary>
    public Guid? LoteId { get; set; }

    /// <summary>
    /// Identificador opcional do atendimento clínico relacionado ao custo.
    /// </summary>
    public Guid? AtendimentoId { get; set; }

    /// <summary>
    /// Categoria do custo operacional.
    /// </summary>
    public CategoriaCusto Categoria { get; set; }

    /// <summary>
    /// Descrição do lançamento financeiro (obrigatória, máximo 200 caracteres).
    /// </summary>
    public string Descricao { get; set; } = string.Empty;

    /// <summary>
    /// Valor monetário total do lançamento em reais (sempre maior que zero).
    /// </summary>
    public decimal Valor { get; set; }

    /// <summary>
    /// Data de competência do lançamento.
    /// </summary>
    public DateOnly DataLancamento { get; set; }

    /// <summary>
    /// Indica se o valor deve ser rateado igualmente entre os animais ativos do lote informado em <see cref="LoteId"/>.
    /// </summary>
    public bool RatearPorLote { get; set; }

    /// <summary>
    /// Identificador do usuário que registrou o lançamento.
    /// </summary>
    public Guid RegistradoPorUserId { get; set; }

    /// <summary>
    /// Data e hora UTC de criação do registro.
    /// </summary>
    public DateTimeOffset DataCriacaoUtc { get; set; }
}
