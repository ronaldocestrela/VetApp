using VetApp.Shared.Contracts.Animais;

namespace VetApp.Modules.Animais.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>animais</c> representando um animal de grande porte sob responsabilidade de um proprietário.
/// </summary>
public sealed class Animal
{
    /// <summary>
    /// Identificador único do animal.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador do proprietário dono do animal (referência lógica ao módulo de Identidade).
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Identificador do médico veterinário que cadastrou o animal em nome de um proprietário pendente, quando aplicável.
    /// </summary>
    public Guid? CadastradoPorVeterinarioId { get; set; }

    /// <summary>
    /// Nome ou identificação do animal (obrigatório, máximo de 100 caracteres).
    /// </summary>
    public string Nome { get; set; } = string.Empty;

    /// <summary>
    /// Espécie do animal de grande porte.
    /// </summary>
    public EspecieAnimal Especie { get; set; }

    /// <summary>
    /// Raça do animal (opcional, máximo de 80 caracteres).
    /// </summary>
    public string? Raca { get; set; }

    /// <summary>
    /// Idade aproximada em meses (opcional).
    /// </summary>
    public int? IdadeMeses { get; set; }

    /// <summary>
    /// Altura ou porte aproximado em centímetros (opcional).
    /// </summary>
    public decimal? TamanhoCm { get; set; }

    /// <summary>
    /// Peso aproximado em quilogramas (opcional).
    /// </summary>
    public decimal? PesoKg { get; set; }

    /// <summary>
    /// Descrição da dieta ou alimentação do animal (opcional, máximo de 300 caracteres).
    /// </summary>
    public string? Alimentacao { get; set; }

    /// <summary>
    /// Descrição do ambiente em que o animal vive (opcional, máximo de 300 caracteres).
    /// </summary>
    public string? AmbienteVive { get; set; }

    /// <summary>
    /// Indica se o registro do animal está ativo (suporte a soft delete).
    /// </summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Data e hora UTC de criação do cadastro.
    /// </summary>
    public DateTime DataCadastroUtc { get; set; }

    /// <summary>
    /// Data e hora UTC da última atualização do cadastro.
    /// </summary>
    public DateTime DataAtualizacaoUtc { get; set; }
}
