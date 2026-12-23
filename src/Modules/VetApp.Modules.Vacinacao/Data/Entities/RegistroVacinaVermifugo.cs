using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Modules.Vacinacao.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>vacinacao</c> representando uma aplicação de vacina, vermífugo ou carrapaticida em um animal.
/// </summary>
public sealed class RegistroVacinaVermifugo
{
    /// <summary>
    /// Identificador único do registro sanitário.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador lógico do animal (referência ao módulo <c>Animais</c>, sem FK física entre schemas).
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Tipo de aplicação sanitária (Vacina, Vermífugo ou Carrapaticida).
    /// </summary>
    public TipoAplicacaoSanitaria Tipo { get; set; }

    /// <summary>
    /// Nome comercial ou descrição do produto aplicado (obrigatório, máximo de 150 caracteres).
    /// </summary>
    public string NomeProduto { get; set; } = string.Empty;

    /// <summary>
    /// Princípio ativo do produto aplicado (opcional, máximo de 150 caracteres).
    /// </summary>
    public string? PrincipioAtivo { get; set; }

    /// <summary>
    /// Grupo químico do antiparasitário utilizado no controle de rodízio (opcional).
    /// </summary>
    public GrupoQuimicoAntiparasitario? GrupoQuimico { get; set; }

    /// <summary>
    /// Data em que a aplicação foi realizada.
    /// </summary>
    public DateOnly DataAplicacao { get; set; }

    /// <summary>
    /// Data prevista para a próxima dose ou reforço (opcional).
    /// </summary>
    public DateOnly? ProximaDose { get; set; }

    /// <summary>
    /// Período de carência para abate/carne em dias (opcional, maior ou igual a zero).
    /// </summary>
    public int? CarenciaCarneDias { get; set; }

    /// <summary>
    /// Período de carência para ordenha/leite em dias (opcional, maior ou igual a zero).
    /// </summary>
    public int? CarenciaLeiteDias { get; set; }

    /// <summary>
    /// Data calculada de liberação para abate/carne (<c>DataAplicacao + CarenciaCarneDias</c>).
    /// </summary>
    public DateOnly? DataLiberacaoCarne { get; set; }

    /// <summary>
    /// Data calculada de liberação para ordenha/leite (<c>DataAplicacao + CarenciaLeiteDias</c>).
    /// </summary>
    public DateOnly? DataLiberacaoLeite { get; set; }

    /// <summary>
    /// Identificador opcional da campanha profilática regional vinculada a esta aplicação.
    /// </summary>
    public Guid? CampanhaProfilaticaId { get; set; }

    /// <summary>
    /// Observações adicionais sobre lote, dosagem ou reações (opcional, máximo de 500 caracteres).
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

    /// <summary>
    /// Identificador opcional de idempotência gerado no cliente PWA para evitar duplicidade em retentativas de sincronização offline.
    /// </summary>
    public Guid? ClientRequestId { get; set; }
}
