using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Results;

namespace VetApp.Modules.Financeiro.Validation;

/// <summary>
/// Regras puras de validação do domínio financeiro (lançamentos de custo e resumo financeiro de visita).
/// </summary>
public static class FinanceiroValidacoes
{
    /// <summary>
    /// Valida os dados de entrada de um lançamento de custo operacional.
    /// </summary>
    /// <param name="categoria">Categoria informada.</param>
    /// <param name="descricao">Descrição do gasto.</param>
    /// <param name="valor">Valor monetário do lançamento.</param>
    /// <param name="loteId">Identificador opcional do lote.</param>
    /// <param name="ratearPorLote">Indica se haverá rateio por cabeça no lote.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro de validação tipado.</returns>
    public static Result ValidarLancamento(
        CategoriaCusto categoria,
        string? descricao,
        decimal valor,
        Guid? loteId,
        bool ratearPorLote)
    {
        if (!Enum.IsDefined(categoria))
        {
            return Result.Failure(Error.Validation(
                "Financeiro.CategoriaInvalida",
                "Informe uma categoria de custo válida."));
        }

        if (string.IsNullOrWhiteSpace(descricao))
        {
            return Result.Failure(Error.Validation(
                "Financeiro.DescricaoObrigatoria",
                "A descrição do lançamento é obrigatória."));
        }

        if (descricao.Trim().Length > 200)
        {
            return Result.Failure(Error.Validation(
                "Financeiro.DescricaoMuitoLonga",
                "A descrição do lançamento deve ter no máximo 200 caracteres."));
        }

        if (valor <= 0m)
        {
            return Result.Failure(Error.Validation(
                "Financeiro.ValorInvalido",
                "O valor do lançamento deve ser maior que zero."));
        }

        if (ratearPorLote && !loteId.HasValue)
        {
            return Result.Failure(Error.Validation(
                "Financeiro.LoteObrigatorioParaRateio",
                "Selecione um lote para habilitar o rateio por cabeça."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Valida os valores do resumo financeiro de uma visita clínica e calcula o valor líquido total.
    /// </summary>
    /// <param name="request">Dados do resumo financeiro da visita.</param>
    /// <returns><see cref="Result{T}"/> com o <c>ValorTotal</c> calculado ou erro de validação.</returns>
    public static Result<decimal> ValidarECalcularResumoVisita(SalvarResumoFinanceiroVisitaRequest? request)
    {
        if (request is null)
        {
            return Result.Failure<decimal>(Error.Validation(
                "Financeiro.DadosObrigatorios",
                "Os dados do resumo financeiro da visita são obrigatórios."));
        }

        if (request.ValorConsulta < 0m || request.ValorMedicacoes < 0m || request.ValorDeslocamento < 0m || request.Desconto < 0m)
        {
            return Result.Failure<decimal>(Error.Validation(
                "Financeiro.ValorNegativo",
                "Os valores de consulta, medicações, deslocamento e desconto não podem ser negativos."));
        }

        if (request.ObservacoesPagamento is { Length: > 500 })
        {
            return Result.Failure<decimal>(Error.Validation(
                "Financeiro.ObservacoesMuitoLongas",
                "As observações de pagamento devem ter no máximo 500 caracteres."));
        }

        var subtotal = request.ValorConsulta + request.ValorMedicacoes + request.ValorDeslocamento;
        if (request.Desconto > subtotal)
        {
            return Result.Failure<decimal>(Error.Validation(
                "Financeiro.DescontoMaiorQueSubtotal",
                "O desconto não pode exceder a soma dos itens da visita."));
        }

        var total = decimal.Round(subtotal - request.Desconto, 2, MidpointRounding.AwayFromZero);
        return Result.Success(total);
    }
}
