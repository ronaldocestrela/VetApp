using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Vacinacao;

/// <summary>
/// Testes unitários em xUnit para <see cref="CalculadoraDosagemService"/> (cálculo offline de dosagem veterinária).
/// </summary>
public sealed class CalculadoraDosagemXUnitTests
{
    private readonly CalculadoraDosagemService _calculadora = new();

    /// <summary>
    /// Garante cálculo exato quando a concentração é informada diretamente em mg/mL.
    /// </summary>
    [Fact]
    public void Calcular_ComConcentracaoEmMgPorMl_DeveRetornarDoseTotalEVolumeExato()
    {
        var result = _calculadora.Calcular(new CalculoDosagemRequest(
            PesoKg: 450m,
            DoseRecomendadaMgPorKg: 20m,
            ConcentracaoProduto: 200m,
            UnidadeConcentracao: UnidadeConcentracaoDosagem.MgPorMl,
            CasasDecimais: 2));

        Assert.True(result.IsSuccess);
        Assert.Equal(200m, result.Value.ConcentracaoEfetivaMgPorMl);
        Assert.Equal(9000m, result.Value.DoseTotalMg);
        Assert.Equal(45m, result.Value.VolumeExatoMl);
        Assert.Equal(45m, result.Value.VolumeArredondadoMl);
    }

    /// <summary>
    /// Garante conversão correta de concentração percentual (% → mg/mL, onde 1% = 10 mg/mL).
    /// </summary>
    [Theory]
    [InlineData(500, 0.2, 1.0, 10.0, 100.0, 10.0)]
    [InlineData(350, 20.0, 20.0, 200.0, 7000.0, 35.0)]
    [InlineData(100, 10.0, 2.5, 25.0, 1000.0, 40.0)]
    public void Calcular_ComConcentracaoPercentual_DeveConverterCorretamente(
        decimal pesoKg,
        decimal doseMgPorKg,
        decimal concentracaoPercentual,
        decimal concentracaoEsperadaMgPorMl,
        decimal doseTotalEsperadaMg,
        decimal volumeEsperadoMl)
    {
        var result = _calculadora.Calcular(new CalculoDosagemRequest(
            PesoKg: pesoKg,
            DoseRecomendadaMgPorKg: doseMgPorKg,
            ConcentracaoProduto: concentracaoPercentual,
            UnidadeConcentracao: UnidadeConcentracaoDosagem.Percentual));

        Assert.True(result.IsSuccess);
        Assert.Equal(concentracaoEsperadaMgPorMl, result.Value.ConcentracaoEfetivaMgPorMl);
        Assert.Equal(doseTotalEsperadaMg, result.Value.DoseTotalMg);
        Assert.Equal(volumeEsperadoMl, result.Value.VolumeArredondadoMl);
    }

    /// <summary>
    /// Garante arredondamento configurável conforme <c>CasasDecimais</c>.
    /// </summary>
    [Theory]
    [InlineData(0, 17)]
    [InlineData(1, 16.7)]
    [InlineData(2, 16.67)]
    [InlineData(3, 16.667)]
    public void Calcular_ComCasasDecimaisConfiguraveis_DeveArredondarCorretamente(int casas, decimal esperado)
    {
        var result = _calculadora.Calcular(new CalculoDosagemRequest(
            PesoKg: 100m,
            DoseRecomendadaMgPorKg: 5m,
            ConcentracaoProduto: 30m,
            UnidadeConcentracao: UnidadeConcentracaoDosagem.MgPorMl,
            CasasDecimais: casas));

        Assert.True(result.IsSuccess);
        Assert.Equal(esperado, result.Value.VolumeArredondadoMl);
    }

    /// <summary>
    /// Garante rejeição com <see cref="ErrorType.Validation"/> para entradas nulas, zero ou negativas.
    /// </summary>
    [Theory]
    [InlineData(0, 10, 100, "Dosagem.PesoInvalido")]
    [InlineData(-50, 10, 100, "Dosagem.PesoInvalido")]
    [InlineData(300, 0, 100, "Dosagem.DoseInvalida")]
    [InlineData(300, -5, 100, "Dosagem.DoseInvalida")]
    [InlineData(300, 10, 0, "Dosagem.ConcentracaoInvalida")]
    [InlineData(300, 10, -1, "Dosagem.ConcentracaoInvalida")]
    public void Calcular_ComEntradasInvalidas_DeveRetornarValidation(
        decimal pesoKg,
        decimal doseMgPorKg,
        decimal concentracao,
        string codigoEsperado)
    {
        var result = _calculadora.Calcular(new CalculoDosagemRequest(pesoKg, doseMgPorKg, concentracao));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(codigoEsperado, result.Error.Code);
    }

    /// <summary>
    /// Garante rejeição de requisição nula e número de casas decimais fora do intervalo permitido (0 a 4).
    /// </summary>
    [Fact]
    public void Calcular_ComRequisicaoNulaOuCasasDecimaisForaDoLimite_DeveRetornarValidation()
    {
        var nulo = _calculadora.Calcular(null);
        Assert.True(nulo.IsFailure);
        Assert.Equal(ErrorType.Validation, nulo.Error.Type);
        Assert.Equal("Dosagem.RequisicaoObrigatoria", nulo.Error.Code);

        var casasNegativas = _calculadora.Calcular(new CalculoDosagemRequest(100m, 10m, 50m, CasasDecimais: -1));
        Assert.True(casasNegativas.IsFailure);
        Assert.Equal("Dosagem.CasasDecimaisInvalidas", casasNegativas.Error.Code);

        var casasExcessivas = _calculadora.Calcular(new CalculoDosagemRequest(100m, 10m, 50m, CasasDecimais: 5));
        Assert.True(casasExcessivas.IsFailure);
        Assert.Equal("Dosagem.CasasDecimaisInvalidas", casasExcessivas.Error.Code);
    }
}
