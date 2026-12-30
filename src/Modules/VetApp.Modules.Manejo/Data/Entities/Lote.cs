using VetApp.Shared.Contracts.Animais;

namespace VetApp.Modules.Manejo.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>manejo</c> representando um lote ou piquete de manejo na propriedade.
/// </summary>
public sealed class Lote
{
    /// <summary>
    /// Identificador único do lote.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador lógico do proprietário dono do lote (referência ao módulo <c>Identidade</c>).
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Nome identificador do lote (obrigatório, máximo de 120 caracteres).
    /// </summary>
    public string Nome { get; set; } = string.Empty;

    /// <summary>
    /// Descrição do piquete, pasto ou localização física (opcional, máximo de 150 caracteres).
    /// </summary>
    public string? PiqueteLocalizacao { get; set; }

    /// <summary>
    /// Espécie animal predominante no lote (opcional).
    /// </summary>
    public EspecieAnimal? EspeciePredominante { get; set; }

    /// <summary>
    /// Observações adicionais de manejo (opcional, máximo de 500 caracteres).
    /// </summary>
    public string? Observacoes { get; set; }

    /// <summary>
    /// Indica se o lote está ativo (suporte a soft delete preservando histórico de movimentações e operações).
    /// </summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Data/hora UTC de criação do lote.
    /// </summary>
    public DateTime DataCriacaoUtc { get; set; }

    /// <summary>
    /// Data/hora UTC da última atualização do lote.
    /// </summary>
    public DateTime DataAtualizacaoUtc { get; set; }

    /// <summary>
    /// Histórico de vínculos de animais pertencentes (ativos e encerrados) a este lote.
    /// </summary>
    public ICollection<LoteAnimal> Animais { get; set; } = [];

    /// <summary>
    /// Histórico de operações coletivas de manejo executadas neste lote.
    /// </summary>
    public ICollection<OperacaoManejoLote> Operacoes { get; set; } = [];
}
