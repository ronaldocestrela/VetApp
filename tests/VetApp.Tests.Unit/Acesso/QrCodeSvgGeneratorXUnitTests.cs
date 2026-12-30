using VetApp.Shared.QrCode;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Acesso;

/// <summary>
/// Testes unitários em xUnit para o gerador nativo de QR Code em SVG (<see cref="QrCodeSvgGenerator"/>).
/// </summary>
public sealed class QrCodeSvgGeneratorXUnitTests
{
    /// <summary>
    /// Garante geração de matriz quadrada válida e SVG bem formado para códigos de convite e identificadores.
    /// </summary>
    [Theory]
    [InlineData("AB34CD56", 21)]
    [InlineData("vetapp:produtor:joao@fazenda.com", 29)]
    public void GerarSvg_QuandoTextoValido_DeveRetornarSvgComDimensaoEsperada(string texto, int tamanhoEsperado)
    {
        var matrizResult = QrCodeSvgGenerator.GerarMatriz(texto);
        Assert.True(matrizResult.IsSuccess);
        Assert.Equal(tamanhoEsperado, matrizResult.Value.GetLength(0));
        Assert.Equal(tamanhoEsperado, matrizResult.Value.GetLength(1));

        // Verifica presença dos finder patterns nos 3 cantos (centro escuro)
        Assert.True(matrizResult.Value[3, 3]);
        Assert.True(matrizResult.Value[3, tamanhoEsperado - 4]);
        Assert.True(matrizResult.Value[tamanhoEsperado - 4, 3]);

        var svgResult = QrCodeSvgGenerator.GerarSvg(texto);
        Assert.True(svgResult.IsSuccess);
        Assert.StartsWith("<svg ", svgResult.Value);
        Assert.EndsWith("</svg>", svgResult.Value);
        Assert.Contains($"viewBox=\"0 0 {tamanhoEsperado + 8} {tamanhoEsperado + 8}\"", svgResult.Value);
    }

    /// <summary>
    /// Garante rejeição de entradas vazias ou acima do limite suportado.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GerarSvg_QuandoTextoVazio_DeveRetornarValidation(string? texto)
    {
        var result = QrCodeSvgGenerator.GerarSvg(texto);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    /// <summary>
    /// Garante rejeição quando o texto excede 287 bytes UTF-8 (limite da versão 12 Nível M).
    /// </summary>
    [Fact]
    public void GerarSvg_QuandoTextoExcedeLimite_DeveRetornarValidation()
    {
        var textoGrande = new string('A', 300);
        var result = QrCodeSvgGenerator.GerarSvg(textoGrande);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }
}
