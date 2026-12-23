using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Modules.Vacinacao.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>vacinacao</c> representando uma aplicação de medicamento
/// (antibiótico, anti-inflamatório ou antiparasitário) com controle de período de carência (carne e leite).
/// </summary>
public sealed class RegistroAplicacaoMedicamento
{
    /// <summary>
    /// Identificador único do registro de medicamento.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador lógico do animal (referência ao módulo <c>Animais</c>, sem FK física entre schemas).
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Nome comercial do medicamento aplicado (obrigatório, máximo de 150 caracteres).
    /// </summary>
    public string NomeProduto { get; set; } = string.Empty;

    /// <summary>
    /// Princípio ativo do medicamento (opcional, máximo de 150 caracteres).
    /// </summary>
    public string? PrincipioAtivo { get; set; }

    /// <summary>
    /// Grupo químico antiparasitário, quando aplicável ao medicamento.
    /// </summary>
    public GrupoQuimicoAntiparasitario? GrupoQuimico { get; set; }

    /// <summary>
    /// Data em que a aplicação foi realizada.
    /// </summary>
    public DateOnly DataAplicacao { get; set; }

    /// <summary>
    /// Dose ou volume administrado (opcional, máximo de 100 caracteres).
    /// </summary>
    public string? DosagemAplicada { get; set; }

    /// <summary>
    /// Período de carência para abate/carne em dias (opcional, maior ou igual a zero).
    /// </summary>
    public int? CarenciaCarneDias { get; set; }

    /// <summary>
    /// Período de carência para ordenha/leite em dias (opcional, maior ou igual a zero).
    /// </summary>
    public int? CarenciaLeiteDias { get; set; }

    /// <summary>
    /// Data calculada de liberação para abate/carne.
    /// </summary>
    public DateOnly? DataLiberacaoCarne { get; set; }

    /// <summary>
    /// Data calculada de liberação para ordenha/leite.
    /// </summary>
    public DateOnly? DataLiberacaoLeite { get; set; }

    /// <summary>
    /// Observações adicionais sobre via de administração ou tratamento (opcional, máximo de 500 caracteres).
    /// </summary>
    public string? Observacoes { get; set; }

    /// <summary>
    /// Identificador do usuário (proprietário ou veterinário) que registrou a aplicação.
    /// </summary>
    public Guid RegistradoPorUserId { get; set; }

    /// <summary>
    /// Data e hora UTC de criação do registro.
    /// </summary>
    public DateTime DataCadastroUtc { get; set; }
}
