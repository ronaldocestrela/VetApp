using System.Globalization;
using System.Text;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Vacinacao.Validation;

/// <summary>
/// Regras de validação puras, cálculo de status sanitário e cálculo de períodos de carência do módulo <c>Vacinacao</c>.
/// </summary>
public static class VacinacaoValidacoes
{
    /// <summary>
    /// Quantidade padrão de dias de antecedência para classificar uma próxima dose como próxima do vencimento.
    /// </summary>
    public const int JanelaDiasProximaDoVencimento = 30;

    /// <summary>
    /// Valida os campos de um registro de vacina, vermífugo ou carrapaticida, incluindo princípio ativo, grupo químico e carências.
    /// </summary>
    /// <param name="tipo">Tipo de aplicação sanitária.</param>
    /// <param name="nomeProduto">Nome do produto aplicado.</param>
    /// <param name="dataAplicacao">Data de aplicação informada.</param>
    /// <param name="proximaDose">Data prevista para a próxima dose (opcional).</param>
    /// <param name="observacoes">Observações adicionais (opcional).</param>
    /// <param name="hoje">Data atual de referência para validação de data futura.</param>
    /// <param name="principioAtivo">Princípio ativo do produto (opcional, máximo de 150 caracteres).</param>
    /// <param name="grupoQuimico">Grupo químico antiparasitário (opcional).</param>
    /// <param name="carenciaCarneDias">Período de carência para carne/abate em dias (opcional, maior ou igual a zero).</param>
    /// <param name="carenciaLeiteDias">Período de carência para leite/ordenha em dias (opcional, maior ou igual a zero).</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarRegistro(
        TipoAplicacaoSanitaria tipo,
        string? nomeProduto,
        DateOnly dataAplicacao,
        DateOnly? proximaDose,
        string? observacoes,
        DateOnly hoje,
        string? principioAtivo = null,
        GrupoQuimicoAntiparasitario? grupoQuimico = null,
        int? carenciaCarneDias = null,
        int? carenciaLeiteDias = null)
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

        return ValidarCamposSanitariosAvancados(principioAtivo, grupoQuimico, carenciaCarneDias, carenciaLeiteDias);
    }

    /// <summary>
    /// Valida os campos de uma aplicação de medicamento (antibiótico, anti-inflamatório ou antiparasitário).
    /// </summary>
    /// <param name="request">Dados informados para o registro de medicamento.</param>
    /// <param name="hoje">Data atual de referência.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarMedicamento(CriarAplicacaoMedicamentoRequest? request, DateOnly hoje)
    {
        if (request is null)
        {
            return Result.Failure(Error.Validation("Vacinacao.RequisicaoObrigatoria", "Os dados da aplicação de medicamento são obrigatórios."));
        }

        var produtoNormalizado = request.NomeProduto?.Trim();
        if (string.IsNullOrWhiteSpace(produtoNormalizado))
        {
            return Result.Failure(Error.Validation("Vacinacao.NomeProdutoObrigatorio", "O nome do medicamento é obrigatório."));
        }

        if (produtoNormalizado.Length > 150)
        {
            return Result.Failure(Error.Validation("Vacinacao.NomeProdutoMuitoLongo", "O nome do medicamento deve ter no máximo 150 caracteres."));
        }

        if (request.DataAplicacao == default)
        {
            return Result.Failure(Error.Validation("Vacinacao.DataAplicacaoObrigatoria", "A data de aplicação é obrigatória."));
        }

        if (request.DataAplicacao > hoje)
        {
            return Result.Failure(Error.Validation("Vacinacao.DataAplicacaoFutura", "A data de aplicação não pode ser futura."));
        }

        if (!string.IsNullOrWhiteSpace(request.DosagemAplicada) && request.DosagemAplicada.Trim().Length > 100)
        {
            return Result.Failure(Error.Validation("Vacinacao.DosagemMuitoLonga", "A dosagem aplicada deve ter no máximo 100 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(request.Observacoes) && request.Observacoes.Trim().Length > 500)
        {
            return Result.Failure(Error.Validation("Vacinacao.ObservacoesMuitoLongas", "As observações devem ter no máximo 500 caracteres."));
        }

        return ValidarCamposSanitariosAvancados(
            request.PrincipioAtivo,
            request.GrupoQuimico,
            request.CarenciaCarneDias,
            request.CarenciaLeiteDias);
    }

    /// <summary>
    /// Valida os campos avançados de princípio ativo, grupo químico e dias de carência.
    /// </summary>
    /// <param name="principioAtivo">Princípio ativo (opcional).</param>
    /// <param name="grupoQuimico">Grupo químico (opcional).</param>
    /// <param name="carenciaCarneDias">Carência de carne em dias (opcional).</param>
    /// <param name="carenciaLeiteDias">Carência de leite em dias (opcional).</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarCamposSanitariosAvancados(
        string? principioAtivo,
        GrupoQuimicoAntiparasitario? grupoQuimico,
        int? carenciaCarneDias,
        int? carenciaLeiteDias)
    {
        if (!string.IsNullOrWhiteSpace(principioAtivo) && principioAtivo.Trim().Length > 150)
        {
            return Result.Failure(Error.Validation("Vacinacao.PrincipioAtivoMuitoLongo", "O princípio ativo deve ter no máximo 150 caracteres."));
        }

        if (grupoQuimico.HasValue && !Enum.IsDefined(grupoQuimico.Value))
        {
            return Result.Failure(Error.Validation("Vacinacao.GrupoQuimicoInvalido", "O grupo químico antiparasitário informado é inválido."));
        }

        if (carenciaCarneDias.HasValue && carenciaCarneDias.Value < 0)
        {
            return Result.Failure(Error.Validation("Vacinacao.CarenciaCarneInvalida", "A carência para carne não pode ser negativa."));
        }

        if (carenciaLeiteDias.HasValue && carenciaLeiteDias.Value < 0)
        {
            return Result.Failure(Error.Validation("Vacinacao.CarenciaLeiteInvalida", "A carência para leite não pode ser negativa."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Calcula a data de liberação (<c>DataAplicacao + carenciaDias</c>) quando há carência positiva informada.
    /// </summary>
    /// <param name="dataAplicacao">Data em que o produto foi aplicado.</param>
    /// <param name="carenciaDias">Quantidade de dias de carência (opcional).</param>
    /// <returns>Data de liberação ou <see langword="null"/> quando não há carência aplicável.</returns>
    public static DateOnly? CalcularDataLiberacao(DateOnly dataAplicacao, int? carenciaDias) =>
        carenciaDias.HasValue && carenciaDias.Value > 0
            ? dataAplicacao.AddDays(carenciaDias.Value)
            : null;

    /// <summary>
    /// Calcula os dias restantes até a data de liberação. A carência permanece ativa enquanto <c>hoje &lt; dataLiberacao</c>.
    /// </summary>
    /// <param name="dataLiberacao">Data calculada de liberação (opcional).</param>
    /// <param name="hoje">Data atual de referência.</param>
    /// <returns>Quantidade de dias restantes (0 quando já liberado ou sem carência).</returns>
    public static int CalcularDiasRestantesCarencia(DateOnly? dataLiberacao, DateOnly hoje)
    {
        if (!dataLiberacao.HasValue || dataLiberacao.Value <= hoje)
        {
            return 0;
        }

        return dataLiberacao.Value.DayNumber - hoje.DayNumber;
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

    /// <summary>
    /// Normaliza um texto removendo diacríticos (acentos) e convertendo para maiúsculas para comparação tolerante de doenças/produtos.
    /// </summary>
    /// <param name="texto">Texto original.</param>
    /// <returns>Texto normalizado sem acentos em maiúsculas.</returns>
    public static string NormalizarTextoBusca(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var decomposto = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposto.Length);

        foreach (var ch in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToUpperInvariant(ch));
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
