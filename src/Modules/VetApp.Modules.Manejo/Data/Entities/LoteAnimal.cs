namespace VetApp.Modules.Manejo.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>manejo</c> que registra a permanência temporal de um animal em um lote/piquete.
/// Cada animal possui no máximo um vínculo ativo (<c>DataSaidaUtc == null</c>) por vez.
/// </summary>
public sealed class LoteAnimal
{
    /// <summary>
    /// Identificador único do vínculo de movimentação.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador do lote ao qual o animal está ou esteve vinculado.
    /// </summary>
    public Guid LoteId { get; set; }

    /// <summary>
    /// Identificador lógico do animal (referência ao módulo <c>Animais</c>, sem FK física entre schemas).
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Data/hora UTC de entrada do animal no lote.
    /// </summary>
    public DateTime DataEntradaUtc { get; set; }

    /// <summary>
    /// Data/hora UTC de saída ou transferência do animal para outro lote (<see langword="null"/> enquanto ativo).
    /// </summary>
    public DateTime? DataSaidaUtc { get; set; }

    /// <summary>
    /// Navegação para o lote associado.
    /// </summary>
    public Lote Lote { get; set; } = null!;
}
