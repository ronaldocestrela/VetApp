namespace VetApp.Modules.Manejo.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>manejo</c> representando uma pesagem oficial de um animal em determinada data,
/// base para a curva de Ganho de Peso Médio Diário (GMD).
/// </summary>
public sealed class RegistroPesagem
{
    /// <summary>
    /// Identificador único da pesagem.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador lógico do animal (referência ao módulo <c>Animais</c>).
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador opcional do lote ao qual o animal pertencia no momento da pesagem.
    /// </summary>
    public Guid? LoteId { get; set; }

    /// <summary>
    /// Peso aferido em quilogramas (estritamente maior que zero).
    /// </summary>
    public decimal PesoKg { get; set; }

    /// <summary>
    /// Data da pesagem (única por animal para preservar a integridade do cálculo de GMD).
    /// </summary>
    public DateOnly DataPesagem { get; set; }

    /// <summary>
    /// Observações opcionais da pesagem (máximo de 500 caracteres).
    /// </summary>
    public string? Observacoes { get; set; }

    /// <summary>
    /// Identificador do usuário (proprietário ou veterinário) que registrou a pesagem.
    /// </summary>
    public Guid RegistradoPorUserId { get; set; }

    /// <summary>
    /// Identificador opcional de idempotência gerado no cliente PWA para sincronização offline sem duplicidade.
    /// </summary>
    public Guid? ClientRequestId { get; set; }

    /// <summary>
    /// Data/hora UTC de persistência do registro.
    /// </summary>
    public DateTime RegistradoEmUtc { get; set; }
}
