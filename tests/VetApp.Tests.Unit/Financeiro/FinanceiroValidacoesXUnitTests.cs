using VetApp.Modules.Financeiro.Validation;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Financeiro;

/// <summary>
/// Testes unitários em xUnit para as validações puras do domínio financeiro.
/// </summary>
public sealed class FinanceiroValidacoesXUnitTests
{
    /// <summary>
    /// Garante que valores negativos ou zero são rejeitados nos lançamentos de custo.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-50.25)]
    public void ValidarLancamento_ComValorMenorOuIgualAZero_DeveRetornarErroDeValidacao(decimal valorInvalido)
    {
        var result = FinanceiroValidacoes.ValidarLancamento(
            CategoriaCusto.Medicamento,
            "Vermífugo",
            valorInvalido,
            loteId: null,
            ratearPorLote: false);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    /// <summary>
    /// Garante que ratear por lote exige um <c>LoteId</c> informado.
    /// </summary>
    [Fact]
    public void ValidarLancamento_ComRateioSemLote_DeveRetornarErroDeValidacao()
    {
        var result = FinanceiroValidacoes.ValidarLancamento(
            CategoriaCusto.RacaoAlimentacao,
            "Ração mineral",
            500m,
            loteId: null,
            ratearPorLote: true);

        Assert.True(result.IsFailure);
        Assert.Equal("Financeiro.LoteObrigatorioParaRateio", result.Error.Code);
    }

    /// <summary>
    /// Garante que o cálculo do resumo financeiro da visita soma itens e subtrai desconto corretamente.
    /// </summary>
    [Fact]
    public void ValidarECalcularResumoVisita_ComValoresValidos_DeveCalcularTotalCorreto()
    {
        var request = new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 250m,
            ValorMedicacoes = 120.50m,
            ValorDeslocamento = 80m,
            Desconto = 50.50m,
            IncluirNoPdf = true
        };

        var result = FinanceiroValidacoes.ValidarECalcularResumoVisita(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(400m, result.Value);
    }

    /// <summary>
    /// Garante que desconto maior que o subtotal ou valores negativos são rejeitados.
    /// </summary>
    [Fact]
    public void ValidarECalcularResumoVisita_ComDescontoMaiorQueSubtotal_DeveFalhar()
    {
        var request = new SalvarResumoFinanceiroVisitaRequest
        {
            ValorConsulta = 100m,
            ValorMedicacoes = 0m,
            ValorDeslocamento = 0m,
            Desconto = 150m
        };

        var result = FinanceiroValidacoes.ValidarECalcularResumoVisita(request);

        Assert.True(result.IsFailure);
        Assert.Equal("Financeiro.DescontoMaiorQueSubtotal", result.Error.Code);
    }
}
