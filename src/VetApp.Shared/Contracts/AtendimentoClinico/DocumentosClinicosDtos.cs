using System.ComponentModel.DataAnnotations;
using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.AtendimentoClinico;

/// <summary>
/// Tipos de documentos clínicos oficiais emitidos pelo médico veterinário em PDF.
/// </summary>
public enum TipoDocumentoClinico
{
    /// <summary>
    /// Receituário veterinário contendo itens prescritos, posologia e orientações de administração.
    /// </summary>
    Receita = 1,

    /// <summary>
    /// Laudo clínico veterinário contendo achados, exames realizados e conclusão técnica.
    /// </summary>
    Laudo = 2,

    /// <summary>
    /// Atestado veterinário declaratório (ex.: sanidade, aptidão, transporte, vacinação).
    /// </summary>
    Atestado = 3
}

/// <summary>
/// Item individual de prescrição medicamentosa em uma receita veterinária.
/// </summary>
public sealed class ItemPrescricaoReceitaDto
{
    /// <summary>
    /// Nome comercial ou princípio ativo do medicamento (obrigatório, máximo 180 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O nome do medicamento é obrigatório.")]
    [StringLength(180, ErrorMessage = "O nome do medicamento deve ter no máximo 180 caracteres.")]
    public string Medicamento { get; set; } = string.Empty;

    /// <summary>
    /// Dose ou posologia prescrita (ex.: <c>10 mL</c>, <c>1 comprimido</c>, obrigatório, máximo 150 caracteres).
    /// </summary>
    [Required(ErrorMessage = "A dosagem/posologia é obrigatória.")]
    [StringLength(150, ErrorMessage = "A dosagem deve ter no máximo 150 caracteres.")]
    public string Dosagem { get; set; } = string.Empty;

    /// <summary>
    /// Via de administração (ex.: <c>Intramuscular</c>, <c>Oral</c>, <c>Subcutânea</c>, opcional, máximo 80 caracteres).
    /// </summary>
    [StringLength(80, ErrorMessage = "A via de administração deve ter no máximo 80 caracteres.")]
    public string? ViaAdministracao { get; set; }

    /// <summary>
    /// Frequência de administração (ex.: <c>A cada 24h</c>, opcional, máximo 100 caracteres).
    /// </summary>
    [StringLength(100, ErrorMessage = "A frequência deve ter no máximo 100 caracteres.")]
    public string? Frequencia { get; set; }

    /// <summary>
    /// Duração do tratamento (ex.: <c>5 dias</c>, opcional, máximo 100 caracteres).
    /// </summary>
    [StringLength(100, ErrorMessage = "A duração deve ter no máximo 100 caracteres.")]
    public string? Duracao { get; set; }

    /// <summary>
    /// Observações complementares ou período de carência específico do item (opcional, máximo 500 caracteres).
    /// </summary>
    [StringLength(500, ErrorMessage = "As observações do item devem ter no máximo 500 caracteres.")]
    public string? Observacoes { get; set; }
}

/// <summary>
/// Conteúdo estruturado de um documento do tipo <see cref="TipoDocumentoClinico.Receita"/>.
/// </summary>
public sealed class ConteudoReceitaDto
{
    /// <summary>
    /// Lista de itens medicamentosos prescritos (mínimo 1 item).
    /// </summary>
    public List<ItemPrescricaoReceitaDto> Itens { get; set; } = [];

    /// <summary>
    /// Orientações gerais ao proprietário ou tratador (opcional, máximo 2000 caracteres).
    /// </summary>
    [StringLength(2000, ErrorMessage = "As orientações gerais devem ter no máximo 2000 caracteres.")]
    public string? OrientacoesGerais { get; set; }

    /// <summary>
    /// Prazo de validade da receita em dias (opcional, entre 1 e 365).
    /// </summary>
    public int? ValidadeDias { get; set; }
}

/// <summary>
/// Conteúdo estruturado de um documento do tipo <see cref="TipoDocumentoClinico.Laudo"/>.
/// </summary>
public sealed class ConteudoLaudoDto
{
    /// <summary>
    /// Título ou finalidade do laudo clínico (obrigatório, máximo 200 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O título do laudo é obrigatório.")]
    [StringLength(200, ErrorMessage = "O título do laudo deve ter no máximo 200 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    /// <summary>
    /// Histórico e achados clínicos observados no exame (obrigatório, máximo 3000 caracteres).
    /// </summary>
    [Required(ErrorMessage = "Os achados clínicos são obrigatórios.")]
    [StringLength(3000, ErrorMessage = "Os achados clínicos devem ter no máximo 3000 caracteres.")]
    public string HistoricoAchados { get; set; } = string.Empty;

    /// <summary>
    /// Exames complementares ou laboratoriais realizados (opcional, máximo 2000 caracteres).
    /// </summary>
    [StringLength(2000, ErrorMessage = "Os exames realizados devem ter no máximo 2000 caracteres.")]
    public string? ExamesRealizados { get; set; }

    /// <summary>
    /// Conclusão técnica do médico veterinário (obrigatória, máximo 2000 caracteres).
    /// </summary>
    [Required(ErrorMessage = "A conclusão técnica é obrigatória.")]
    [StringLength(2000, ErrorMessage = "A conclusão técnica deve ter no máximo 2000 caracteres.")]
    public string ConclusaoTecnica { get; set; } = string.Empty;

    /// <summary>
    /// Recomendações ou conduta sugerida (opcional, máximo 2000 caracteres).
    /// </summary>
    [StringLength(2000, ErrorMessage = "As recomendações devem ter no máximo 2000 caracteres.")]
    public string? Recomendacoes { get; set; }
}

/// <summary>
/// Conteúdo estruturado de um documento do tipo <see cref="TipoDocumentoClinico.Atestado"/>.
/// </summary>
public sealed class ConteudoAtestadoDto
{
    /// <summary>
    /// Finalidade do atestado (ex.: <c>Atestado de Sanidade</c>, <c>Aptidão para Transporte</c>, obrigatório, máximo 200 caracteres).
    /// </summary>
    [Required(ErrorMessage = "A finalidade do atestado é obrigatória.")]
    [StringLength(200, ErrorMessage = "A finalidade deve ter no máximo 200 caracteres.")]
    public string Finalidade { get; set; } = string.Empty;

    /// <summary>
    /// Texto declaratório principal emitido pelo médico veterinário (obrigatório, máximo 3000 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O texto declaratório do atestado é obrigatório.")]
    [StringLength(3000, ErrorMessage = "O texto declaratório deve ter no máximo 3000 caracteres.")]
    public string TextoDeclaratorio { get; set; } = string.Empty;

    /// <summary>
    /// Data limite de validade do atestado, quando aplicável.
    /// </summary>
    public DateOnly? ValidadeAte { get; set; }

    /// <summary>
    /// Observações adicionais relevantes (opcional, máximo 1000 caracteres).
    /// </summary>
    [StringLength(1000, ErrorMessage = "As observações devem ter no máximo 1000 caracteres.")]
    public string? Observacoes { get; set; }
}

/// <summary>
/// Requisição para emissão de uma receita, laudo ou atestado clínico veterinário.
/// </summary>
public sealed class EmitirDocumentoClinicoRequest
{
    /// <summary>
    /// Identificador do animal ao qual o documento se refere.
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador opcional do atendimento clínico associado.
    /// </summary>
    public Guid? AtendimentoId { get; set; }

    /// <summary>
    /// Tipo do documento clínico a emitir (<see cref="TipoDocumentoClinico"/>).
    /// </summary>
    public TipoDocumentoClinico Tipo { get; set; }

    /// <summary>
    /// Conteúdo estruturado quando <see cref="Tipo"/> for <see cref="TipoDocumentoClinico.Receita"/>.
    /// </summary>
    public ConteudoReceitaDto? Receita { get; set; }

    /// <summary>
    /// Conteúdo estruturado quando <see cref="Tipo"/> for <see cref="TipoDocumentoClinico.Laudo"/>.
    /// </summary>
    public ConteudoLaudoDto? Laudo { get; set; }

    /// <summary>
    /// Conteúdo estruturado quando <see cref="Tipo"/> for <see cref="TipoDocumentoClinico.Atestado"/>.
    /// </summary>
    public ConteudoAtestadoDto? Atestado { get; set; }
}

/// <summary>
/// Resumo de um documento clínico emitido para listagem no histórico do animal.
/// </summary>
/// <param name="Id">Identificador único do documento clínico.</param>
/// <param name="AnimalId">Identificador do animal.</param>
/// <param name="AtendimentoId">Identificador opcional do atendimento vinculado.</param>
/// <param name="Tipo">Tipo do documento clínico.</param>
/// <param name="TituloResumo">Descrição resumida do documento (ex.: finalidade, título ou primeiro medicamento).</param>
/// <param name="CodigoVerificacao">Código curto único para verificação de autenticidade.</param>
/// <param name="DataEmissaoUtc">Data e hora UTC de emissão.</param>
/// <param name="NomeVeterinario">Nome completo do veterinário emissor.</param>
/// <param name="CrmvVeterinario">CRMV do veterinário emissor.</param>
/// <param name="UfCrmvVeterinario">UF do CRMV do veterinário emissor.</param>
public sealed record DocumentoClinicoResumoDto(
    Guid Id,
    Guid AnimalId,
    Guid? AtendimentoId,
    TipoDocumentoClinico Tipo,
    string TituloResumo,
    string CodigoVerificacao,
    DateTimeOffset DataEmissaoUtc,
    string NomeVeterinario,
    string? CrmvVeterinario,
    string? UfCrmvVeterinario);

/// <summary>
/// Detalhes completos de um documento clínico emitido.
/// </summary>
/// <param name="Id">Identificador único do documento clínico.</param>
/// <param name="AnimalId">Identificador do animal.</param>
/// <param name="NomeAnimal">Nome do animal.</param>
/// <param name="EspecieAnimal">Espécie do animal.</param>
/// <param name="RacaAnimal">Raça do animal, quando informada.</param>
/// <param name="NomeProprietario">Nome completo do proprietário do animal.</param>
/// <param name="AtendimentoId">Identificador opcional do atendimento vinculado.</param>
/// <param name="VeterinarioId">Identificador do médico veterinário emissor.</param>
/// <param name="NomeVeterinario">Nome completo do veterinário emissor.</param>
/// <param name="CrmvVeterinario">CRMV do veterinário emissor.</param>
/// <param name="UfCrmvVeterinario">UF do CRMV do veterinário emissor.</param>
/// <param name="Tipo">Tipo do documento clínico.</param>
/// <param name="CodigoVerificacao">Código curto único de autenticidade.</param>
/// <param name="DataEmissaoUtc">Data e hora UTC de emissão.</param>
/// <param name="Receita">Conteúdo estruturado quando for receita.</param>
/// <param name="Laudo">Conteúdo estruturado quando for laudo.</param>
/// <param name="Atestado">Conteúdo estruturado quando for atestado.</param>
public sealed record DocumentoClinicoDetalheDto(
    Guid Id,
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal EspecieAnimal,
    string? RacaAnimal,
    string NomeProprietario,
    Guid? AtendimentoId,
    Guid VeterinarioId,
    string NomeVeterinario,
    string? CrmvVeterinario,
    string? UfCrmvVeterinario,
    TipoDocumentoClinico Tipo,
    string CodigoVerificacao,
    DateTimeOffset DataEmissaoUtc,
    ConteudoReceitaDto? Receita = null,
    ConteudoLaudoDto? Laudo = null,
    ConteudoAtestadoDto? Atestado = null);

/// <summary>
/// Metadados públicos não sensíveis retornados pelo endpoint anônimo de verificação de autenticidade de documentos clínicos.
/// </summary>
/// <param name="Valido">Indica que o código de verificação corresponde a um documento emitido autenticamente no VetApp.</param>
/// <param name="CodigoVerificacao">Código curto único verificado.</param>
/// <param name="Tipo">Tipo do documento clínico (Receita, Laudo ou Atestado).</param>
/// <param name="DataEmissaoUtc">Data e hora UTC de emissão do documento.</param>
/// <param name="NomeVeterinario">Nome completo do médico veterinário responsável.</param>
/// <param name="CrmvVeterinario">Número do CRMV do veterinário responsável.</param>
/// <param name="UfCrmvVeterinario">UF do CRMV do veterinário responsável.</param>
/// <param name="NomeAnimal">Nome do animal identificado no documento.</param>
/// <param name="EspecieAnimal">Espécie do animal identificado no documento.</param>
public sealed record VerificacaoDocumentoPublicoDto(
    bool Valido,
    string CodigoVerificacao,
    TipoDocumentoClinico Tipo,
    DateTimeOffset DataEmissaoUtc,
    string NomeVeterinario,
    string? CrmvVeterinario,
    string? UfCrmvVeterinario,
    string NomeAnimal,
    EspecieAnimal EspecieAnimal);
