using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Vacinacao.Validation;

/// <summary>
/// Regras de validação puras e cálculo de status sanitário do módulo <c>Vacinacao</c>.
/// </summary>
public static class VacinacaoValidacoes
{
    /// <summary>
    /// Quantidade padrão de dias de antecedência para classificar uma próxima dose como próxima do vencimento.
    /// </summary>
    public const int JanelaDiasProximaDoVencimento = 30;

    /// <summary>
    /// Valida os campos de um registro de vacina ou vermífugo.
    /// </summary>
    /// <param name="tipo">Tipo de aplicação sanitária.</param>
    /// <param name="nomeProduto">Nome do produto aplicado.</param>
    /// <param name="dataAplicacao">Data de aplicação informada.</param>
    /// <param name="proximaDose">Data prevista para a próxima dose (opcional).</param>
    /// <param name="observacoes">Observações adicionais (opcional).</param>
    /// <param name="hoje">Data atual de referência para validação de data futura.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarRegistro(
        TipoAplicacaoSanitaria tipo,
        string? nomeProduto,
        DateOnly dataAplicacao,
        DateOnly? proximaDose,
        string? observacoes,
        DateOnly hoje)
    {
        if (!Enum.IsDefined(tipo))
        {
            return Result.Failure(Error.Validation("Vacinacao.TipoInvalido", "O tipo de aplicação sanitária informado é inválido."));
        }

        var produtoNormalizado = nomeProduto?.Trim();
        if (string.IsNullOrWhiteSpace(produtoNormalizado))
        {
            return Result.Failure(Error.Validation("Vacinacao.NomeProdutoObrigatorio", "O nome do produto é obrigatório."));
        }

        if (produtoNormalizado.Length > 150)
        {
            return Result.Failure(Error.Validation("Vacinacao.NomeProdutoMuitoLongo", "O nome do produto deve ter no máximo 150 caracteres."));
        }

        if (dataAplicacao == default)
        {
            return Result.Failure(Error.Validation("Vacinacao.DataAplicacaoObrigatoria", "A data de aplicação é obrigatória."));
        }

        // Regra de negócio: apenas aplicações já realizadas podem ser registradas; agendamentos usam ProximaDose.
        if (dataAplicacao > hoje)
        {
            return Result.Failure(Error.Validation("Vacinacao.DataAplicacaoFutura", "A data de aplicação não pode ser futura."));
        }

        if (proximaDose.HasValue && proximaDose.Value < dataAplicacao)
        {
            return Result.Failure(Error.Validation("Vacinacao.ProximaDoseInvalida", "A data da próxima dose deve ser maior ou igual à data de aplicação."));
        }

        if (!string.IsNullOrWhiteSpace(observacoes) && observacoes.Trim().Length > 500)
        {
            return Result.Failure(Error.Validation("Vacinacao.ObservacoesMuitoLongas", "As observações devem ter no máximo 500 caracteres."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Calcula as flags <c>Vencida</c>, <c>ProximaDoVencimento</c> e o <see cref="StatusSanitario"/> consolidado
    /// com base na janela de alerta configurada.
    /// </summary>
    /// <param name="proximaDose">Data prevista da próxima dose (opcional).</param>
    /// <param name="hoje">Data atual de referência.</param>
    /// <param name="janelaDiasAlerta">Janela em dias para sinalização de proximidade do vencimento (padrão: 30 dias).</param>
    /// <returns>Tupla contendo <c>(Vencida, ProximaDoVencimento, Status)</c>.</returns>
    public static (bool Vencida, bool ProximaDoVencimento, StatusSanitario Status) CalcularStatus(
        DateOnly? proximaDose,
        DateOnly hoje,
        int janelaDiasAlerta = JanelaDiasProximaDoVencimento)
    {
        if (!proximaDose.HasValue)
        {
            return (false, false, StatusSanitario.EmDia);
        }

        if (proximaDose.Value < hoje)
        {
            return (true, false, StatusSanitario.Vencida);
        }

        if (proximaDose.Value <= hoje.AddDays(janelaDiasAlerta))
        {
            return (false, true, StatusSanitario.ProximaDoVencimento);
        }

        return (false, false, StatusSanitario.EmDia);
    }
}
