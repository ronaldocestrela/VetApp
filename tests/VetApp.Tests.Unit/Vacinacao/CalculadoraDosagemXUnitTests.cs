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

    /// <summary>
    /// Garante conversão correta quando a dose recomendada é informada em microgramas por kg (mcg/kg).
    /// </summary>
    [Theory]
    [InlineData(500, 200, 1.0, UnidadeConcentracaoDosagem.Percentual, 0.2, 10.0, 100.0, 10.0)]
    [InlineData(325, 200, 1.0, UnidadeConcentracaoDosagem.Percentual, 0.2, 10.0, 65.0, 6.5)]
    [InlineData(400, 500, 10.0, UnidadeConcentracaoDosagem.MgPorMl, 0.5, 10.0, 200.0, 20.0)]
    public void Calcular_ComDoseEmMcgPorKg_DeveConverterParaMgPorKgECalcularVolume(
        decimal pesoKg,
        decimal doseMcgPorKg,
        decimal concentracao,
        UnidadeConcentracaoDosagem unidadeConcentracao,
        decimal doseEfetivaEsperadaMgPorKg,
        decimal concentracaoEsperadaMgPorMl,
        decimal doseTotalEsperadaMg,
        decimal volumeEsperadoMl)
    {
        var result = _calculadora.Calcular(new CalculoDosagemRequest(
            PesoKg: pesoKg,
            DoseRecomendadaMgPorKg: doseMcgPorKg,
            ConcentracaoProduto: concentracao,
            UnidadeConcentracao: unidadeConcentracao,
            CasasDecimais: 2,
            UnidadeDose: UnidadeDoseDosagem.McgPorKg));

        Assert.True(result.IsSuccess);
        Assert.Equal(UnidadeDoseDosagem.McgPorKg, result.Value.UnidadeDose);
        Assert.Equal(doseMcgPorKg, result.Value.DoseInformada);
        Assert.Equal(doseEfetivaEsperadaMgPorKg, result.Value.DoseRecomendadaMgPorKg);
        Assert.Equal(concentracaoEsperadaMgPorMl, result.Value.ConcentracaoEfetivaMgPorMl);
        Assert.Equal(doseTotalEsperadaMg, result.Value.DoseTotalMg);
        Assert.Equal(volumeEsperadoMl, result.Value.VolumeArredondadoMl);
    }

    /// <summary>
    /// Garante rejeição quando a unidade de dose informada é inválida.
    /// </summary>
    [Fact]
    public void Calcular_ComUnidadeDoseInvalida_DeveRetornarValidation()
    {
        var result = _calculadora.Calcular(new CalculoDosagemRequest(
            PesoKg: 400m,
            DoseRecomendadaMgPorKg: 200m,
            ConcentracaoProduto: 10m,
            UnidadeDose: (UnidadeDoseDosagem)99));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Dosagem.UnidadeDoseInvalida", result.Error.Code);
    }

    /// <summary>
    /// Garante cálculo exato pela regra direta de bula (mL por X kg).
    /// </summary>
    [Theory]
    [InlineData(450, 1, 50, 0.02, 9.0)]
    [InlineData(350, 1, 10, 0.1, 35.0)]
    [InlineData(275, 2, 100, 0.02, 5.5)]
    public void CalcularPorProporcaoBula_ComEntradasValidas_DeveRetornarVolumeCorreto(
        decimal pesoKg,
        decimal volumeReferenciaMl,
        decimal pesoReferenciaKg,
        decimal volumePorKgEsperado,
        decimal volumeEsperadoMl)
    {
        var result = _calculadora.CalcularPorProporcaoBula(new CalculoDosagemProporcionalRequest(
            PesoKg: pesoKg,
            VolumeReferenciaMl: volumeReferenciaMl,
            PesoReferenciaKg: pesoReferenciaKg,
            CasasDecimais: 2));

        Assert.True(result.IsSuccess);
        Assert.Equal(pesoKg, result.Value.PesoKg);
        Assert.Equal(volumeReferenciaMl, result.Value.VolumeReferenciaMl);
        Assert.Equal(pesoReferenciaKg, result.Value.PesoReferenciaKg);
        Assert.Equal(volumePorKgEsperado, result.Value.VolumePorKgMl);
        Assert.Equal(volumeEsperadoMl, result.Value.VolumeArredondadoMl);
    }

    /// <summary>
    /// Garante arredondamento configurável no cálculo proporcional (mL por X kg).
    /// </summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 3.3)]
    [InlineData(2, 3.33)]
    [InlineData(3, 3.333)]
    [InlineData(4, 3.3333)]
    public void CalcularPorProporcaoBula_ComCasasDecimaisConfiguraveis_DeveArredondarCorretamente(
        int casas,
        decimal esperado)
    {
        var result = _calculadora.CalcularPorProporcaoBula(new CalculoDosagemProporcionalRequest(
            PesoKg: 100m,
            VolumeReferenciaMl: 1m,
            PesoReferenciaKg: 30m,
            CasasDecimais: casas));

        Assert.True(result.IsSuccess);
        Assert.Equal(esperado, result.Value.VolumeArredondadoMl);
    }

    /// <summary>
    /// Garante rejeição com <see cref="ErrorType.Validation"/> para entradas inválidas na regra de bula (mL por X kg).
    /// </summary>
    [Theory]
    [InlineData(0, 1, 50, "Dosagem.PesoInvalido")]
    [InlineData(-100, 1, 50, "Dosagem.PesoInvalido")]
    [InlineData(400, 0, 50, "Dosagem.VolumeReferenciaInvalido")]
    [InlineData(400, -1, 50, "Dosagem.VolumeReferenciaInvalido")]
    [InlineData(400, 1, 0, "Dosagem.PesoReferenciaInvalido")]
    [InlineData(400, 1, -50, "Dosagem.PesoReferenciaInvalido")]
    public void CalcularPorProporcaoBula_ComEntradasInvalidas_DeveRetornarValidation(
        decimal pesoKg,
        decimal volumeReferenciaMl,
        decimal pesoReferenciaKg,
        string codigoEsperado)
    {
        var result = _calculadora.CalcularPorProporcaoBula(
            new CalculoDosagemProporcionalRequest(pesoKg, volumeReferenciaMl, pesoReferenciaKg));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(codigoEsperado, result.Error.Code);
    }

    /// <summary>
    /// Garante rejeição de requisição nula ou casas decimais fora do intervalo na regra de bula (mL por X kg).
    /// </summary>
    [Fact]
    public void CalcularPorProporcaoBula_ComRequisicaoNulaOuCasasForaDoLimite_DeveRetornarValidation()
    {
        var nulo = _calculadora.CalcularPorProporcaoBula(null);
        Assert.True(nulo.IsFailure);
        Assert.Equal(ErrorType.Validation, nulo.Error.Type);
        Assert.Equal("Dosagem.RequisicaoObrigatoria", nulo.Error.Code);

        var casasNegativas = _calculadora.CalcularPorProporcaoBula(
            new CalculoDosagemProporcionalRequest(400m, 1m, 50m, CasasDecimais: -1));
        Assert.True(casasNegativas.IsFailure);
        Assert.Equal("Dosagem.CasasDecimaisInvalidas", casasNegativas.Error.Code);

        var casasExcessivas = _calculadora.CalcularPorProporcaoBula(
            new CalculoDosagemProporcionalRequest(400m, 1m, 50m, CasasDecimais: 5));
        Assert.True(casasExcessivas.IsFailure);
        Assert.Equal("Dosagem.CasasDecimaisInvalidas", casasExcessivas.Error.Code);
    }
}
