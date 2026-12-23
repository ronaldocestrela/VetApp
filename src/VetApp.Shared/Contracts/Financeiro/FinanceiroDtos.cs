using System.ComponentModel.DataAnnotations;

namespace VetApp.Shared.Contracts.Financeiro;

/// <summary>
/// Dados de entrada para criação de um lançamento de custo por animal, lote ou propriedade.
/// </summary>
public sealed class CriarLancamentoCustoRequest
{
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
    /// Categoria do lançamento financeiro.
    /// </summary>
    [Required(ErrorMessage = "A categoria do custo é obrigatória.")]
    public CategoriaCusto Categoria { get; set; } = CategoriaCusto.Medicamento;

    /// <summary>
    /// Descrição objetiva do gasto (obrigatória, máximo 200 caracteres).
    /// </summary>
    [Required(ErrorMessage = "A descrição é obrigatória.")]
    [StringLength(200, ErrorMessage = "A descrição deve ter no máximo 200 caracteres.")]
    public string Descricao { get; set; } = string.Empty;

    /// <summary>
    /// Valor monetário total do lançamento em reais (deve ser maior que zero).
    /// </summary>
    [Range(0.01, 999999999.99, ErrorMessage = "O valor do lançamento deve ser maior que zero.")]
    public decimal Valor { get; set; }

    /// <summary>
    /// Data de competência do lançamento.
    /// </summary>
    public DateOnly DataLancamento { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Quando <see langword="true"/> e <see cref="LoteId"/> informado, o valor é rateado igualmente entre os animais ativos do lote.
    /// </summary>
    public bool RatearPorLote { get; set; }
}

/// <summary>
/// Dados de entrada para atualização de um lançamento de custo existente.
/// </summary>
public sealed class AtualizarLancamentoCustoRequest
{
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
    /// Categoria do lançamento financeiro.
    /// </summary>
    [Required(ErrorMessage = "A categoria do custo é obrigatória.")]
    public CategoriaCusto Categoria { get; set; }

    /// <summary>
    /// Descrição objetiva do gasto (obrigatória, máximo 200 caracteres).
    /// </summary>
    [Required(ErrorMessage = "A descrição é obrigatória.")]
    [StringLength(200, ErrorMessage = "A descrição deve ter no máximo 200 caracteres.")]
    public string Descricao { get; set; } = string.Empty;

    /// <summary>
    /// Valor monetário total do lançamento em reais (deve ser maior que zero).
    /// </summary>
    [Range(0.01, 999999999.99, ErrorMessage = "O valor do lançamento deve ser maior que zero.")]
    public decimal Valor { get; set; }

    /// <summary>
    /// Data de competência do lançamento.
    /// </summary>
    public DateOnly DataLancamento { get; set; }

    /// <summary>
    /// Indica se o valor do lote deve ser rateado por cabeça entre os animais ativos do lote.
    /// </summary>
    public bool RatearPorLote { get; set; }
}

/// <summary>
/// Representação detalhada de um lançamento de custo registrado na propriedade.
/// </summary>
/// <param name="Id">Identificador único do lançamento.</param>
/// <param name="ProprietarioId">Identificador do proprietário titular do lançamento.</param>
/// <param name="AnimalId">Identificador opcional do animal.</param>
/// <param name="LoteId">Identificador opcional do lote.</param>
/// <param name="AtendimentoId">Identificador opcional do atendimento clínico.</param>
/// <param name="Categoria">Categoria do custo.</param>
/// <param name="Descricao">Descrição do lançamento.</param>
/// <param name="Valor">Valor total lançado em reais.</param>
/// <param name="DataLancamento">Data de competência.</param>
/// <param name="RatearPorLote">Indica se há rateio por cabeça no lote.</param>
/// <param name="ValorRateadoPorCabeca">Valor unitário estimado por cabeça quando rateado em lote, caso disponível.</param>
/// <param name="TotalAnimaisNoLote">Quantidade de animais ativos considerados no rateio, quando aplicável.</param>
/// <param name="RegistradoPorUserId">Usuário que registrou o lançamento.</param>
/// <param name="DataCriacaoUtc">Instante UTC de criação do registro.</param>
public sealed record LancamentoCustoDto(
    Guid Id,
    Guid ProprietarioId,
    Guid? AnimalId,
    Guid? LoteId,
    Guid? AtendimentoId,
    CategoriaCusto Categoria,
    string Descricao,
    decimal Valor,
    DateOnly DataLancamento,
    bool RatearPorLote,
    decimal? ValorRateadoPorCabeca,
    int? TotalAnimaisNoLote,
    Guid RegistradoPorUserId,
    DateTimeOffset DataCriacaoUtc);

/// <summary>
/// Totalização de custos agrupada por categoria.
/// </summary>
/// <param name="Categoria">Categoria do custo.</param>
/// <param name="ValorTotal">Soma total de valores nessa categoria.</param>
/// <param name="QuantidadeLancamentos">Quantidade de lançamentos na categoria.</param>
public sealed record CustoPorCategoriaDto(
    CategoriaCusto Categoria,
    decimal ValorTotal,
    int QuantidadeLancamentos);

/// <summary>
/// Consolidação financeira de um animal específico, somando custos diretos e parcelas rateadas de lotes.
/// </summary>
/// <param name="AnimalId">Identificador do animal.</param>
/// <param name="NomeAnimal">Nome do animal.</param>
/// <param name="TotalCustosDiretos">Soma dos lançamentos vinculados diretamente ao animal.</param>
/// <param name="TotalCustosRateadosLote">Soma das frações rateadas de lotes nos quais o animal está ativo.</param>
/// <param name="CustoTotal">Soma total (<c>TotalCustosDiretos + TotalCustosRateadosLote</c>).</param>
/// <param name="PorCategoria">Detalhamento de custos por categoria.</param>
/// <param name="LancamentosDiretos">Lançamentos diretamente associados ao animal.</param>
public sealed record CustoAnimalResumoDto(
    Guid AnimalId,
    string NomeAnimal,
    decimal TotalCustosDiretos,
    decimal TotalCustosRateadosLote,
    decimal CustoTotal,
    IReadOnlyList<CustoPorCategoriaDto> PorCategoria,
    IReadOnlyList<LancamentoCustoDto> LancamentosDiretos);

/// <summary>
/// Totalização de custos agrupada por lote no período consultado.
/// </summary>
/// <param name="LoteId">Identificador único do lote.</param>
/// <param name="NomeLote">Nome do lote, quando disponível.</param>
/// <param name="ValorTotal">Soma total de lançamentos vinculados ao lote no período.</param>
/// <param name="QuantidadeLancamentos">Quantidade de lançamentos vinculados ao lote.</param>
/// <param name="TotalAnimaisAtivos">Quantidade atual de animais ativos no lote.</param>
/// <param name="CustoRateadoPorCabeca">Soma das parcelas rateadas por cabeça (considerando lançamentos com <c>RatearPorLote = true</c>), quando houver animais ativos.</param>
public sealed record CustoPorLoteDto(
    Guid LoteId,
    string? NomeLote,
    decimal ValorTotal,
    int QuantidadeLancamentos,
    int? TotalAnimaisAtivos,
    decimal? CustoRateadoPorCabeca);

/// <summary>
/// Resumo financeiro consolidado da propriedade em um intervalo de datas.
/// </summary>
/// <param name="DataInicio">Data inicial considerada no filtro, quando informada.</param>
/// <param name="DataFim">Data final considerada no filtro, quando informada.</param>
/// <param name="TotalGeral">Soma total de lançamentos no período.</param>
/// <param name="QuantidadeLancamentos">Total de lançamentos no período.</param>
/// <param name="PorCategoria">Agregação de custos por categoria.</param>
/// <param name="Lancamentos">Lista ordenada de lançamentos do período.</param>
/// <param name="PorLote">Agregação opcional de custos por lote no período.</param>
public sealed record ResumoPropriedadeFinanceiroDto(
    DateOnly? DataInicio,
    DateOnly? DataFim,
    decimal TotalGeral,
    int QuantidadeLancamentos,
    IReadOnlyList<CustoPorCategoriaDto> PorCategoria,
    IReadOnlyList<LancamentoCustoDto> Lancamentos,
    IReadOnlyList<CustoPorLoteDto>? PorLote = null);

/// <summary>
/// Dados de entrada para salvar ou atualizar o resumo financeiro de uma visita clínica (honorários e Pix no PDF).
/// </summary>
public sealed class SalvarResumoFinanceiroVisitaRequest
{
    /// <summary>
    /// Valor da consulta ou honorário técnico do veterinário (deve ser maior ou igual a zero).
    /// </summary>
    [Range(0, 999999999.99, ErrorMessage = "O valor da consulta não pode ser negativo.")]
    public decimal ValorConsulta { get; set; }

    /// <summary>
    /// Valor total de medicações ou insumos utilizados na visita (deve ser maior ou igual a zero).
    /// </summary>
    [Range(0, 999999999.99, ErrorMessage = "O valor das medicações não pode ser negativo.")]
    public decimal ValorMedicacoes { get; set; }

    /// <summary>
    /// Valor de deslocamento até a propriedade (deve ser maior ou igual a zero).
    /// </summary>
    [Range(0, 999999999.99, ErrorMessage = "O valor do deslocamento não pode ser negativo.")]
    public decimal ValorDeslocamento { get; set; }

    /// <summary>
    /// Desconto concedido na visita (deve ser maior ou igual a zero e não exceder o subtotal).
    /// </summary>
    [Range(0, 999999999.99, ErrorMessage = "O desconto não pode ser negativo.")]
    public decimal Desconto { get; set; }

    /// <summary>
    /// Observações adicionais de pagamento (opcional, máximo 500 caracteres).
    /// </summary>
    [StringLength(500, ErrorMessage = "As observações de pagamento devem ter no máximo 500 caracteres.")]
    public string? ObservacoesPagamento { get; set; }

    /// <summary>
    /// Indica se o resumo financeiro e os dados Pix devem ser anexados ao PDF da Ficha de Atendimento Clínico.
    /// </summary>
    public bool IncluirNoPdf { get; set; } = true;
}

/// <summary>
/// Representação do resumo financeiro de uma visita clínica e dados Pix opcionais para exibição e PDF.
/// </summary>
/// <param name="Id">Identificador único do resumo financeiro.</param>
/// <param name="AtendimentoId">Identificador do atendimento clínico associado.</param>
/// <param name="VeterinarioId">Identificador do médico veterinário responsável.</param>
/// <param name="ValorConsulta">Valor da consulta/honorários.</param>
/// <param name="ValorMedicacoes">Valor de medicações/insumos.</param>
/// <param name="ValorDeslocamento">Valor de deslocamento.</param>
/// <param name="Desconto">Desconto aplicado.</param>
/// <param name="ValorTotal">Valor líquido total calculado.</param>
/// <param name="ObservacoesPagamento">Observações opcionais sobre pagamento/prazo.</param>
/// <param name="IncluirNoPdf">Indica se deve ser impresso no PDF da ficha clínica.</param>
/// <param name="DadosPix">Dados Pix do veterinário e payload BR Code pronto para cópia/QR Code, quando configurados.</param>
public sealed record ResumoFinanceiroVisitaDto(
    Guid Id,
    Guid AtendimentoId,
    Guid VeterinarioId,
    decimal ValorConsulta,
    decimal ValorMedicacoes,
    decimal ValorDeslocamento,
    decimal Desconto,
    decimal ValorTotal,
    string? ObservacoesPagamento,
    bool IncluirNoPdf,
    DadosPixVeterinarioDto? DadosPix = null);

/// <summary>
/// Dados Pix do médico veterinário e payload BR Code opcional calculado para o valor da visita.
/// </summary>
/// <param name="ChavePix">Chave Pix cadastrada (CPF, CNPJ, e-mail, telefone ou chave aleatória).</param>
/// <param name="NomeBeneficiarioPix">Nome do beneficiário exibido no comprovante/BR Code.</param>
/// <param name="CidadePix">Cidade do beneficiário utilizada no padrão EMVCo.</param>
/// <param name="PayloadCopiaECola">Payload Pix BR Code pronto para copiar e colar ou gerar QR Code.</param>
public sealed record DadosPixVeterinarioDto(
    string ChavePix,
    string NomeBeneficiarioPix,
    string? CidadePix = null,
    string? PayloadCopiaECola = null);
