using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.QrCode;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Financeiro;

/// <summary>
/// Testes unitários em xUnit para geração de payload Pix BR Code (EMVCo) e renderização de QR Code estendido.
/// </summary>
public sealed class PixPayloadGeneratorXUnitTests
{
    /// <summary>
    /// Garante que um payload Pix estático válido contém cabeçalho EMV, GUI do BCB, valor formatado e CRC-16 válido.
    /// </summary>
    [Fact]
    public void GerarPayload_ComDadosValidos_DeveGerarBrCodeComCrcValidoEQrCodeSvg()
    {
        var resultado = PixPayloadGenerator.GerarPayload(
            chavePix: "dr.joao@vetporte.com.br",
            nomeBeneficiario: "Dr. João da Silva Júnior",
            cidadeBeneficiario: "São José do Rio Preto",
            valor: 450.75m,
            txId: "VET20261223");

        Assert.True(resultado.IsSuccess);
        var payload = resultado.Value;

        Assert.StartsWith("000201", payload, StringComparison.Ordinal);
        Assert.Contains("br.gov.bcb.pix", payload, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("dr.joao@vetporte.com.br", payload, StringComparison.Ordinal);
        Assert.Contains("5303986", payload, StringComparison.Ordinal);
        Assert.Contains("5406450.75", payload, StringComparison.Ordinal);
        Assert.Contains("5802BR", payload, StringComparison.Ordinal);
        Assert.Contains("6304", payload, StringComparison.Ordinal);

        // Valida que o CRC-16 final de 4 dígitos hex corresponde ao cálculo oficial CCITT-FALSE.
        var corpoSemCrc = payload[..^4];
        var crcInformado = payload[^4..];
        Assert.Equal(PixPayloadGenerator.CalcularCrc16Ccitt(corpoSemCrc), crcInformado);

        // Valida que o QR Code SVG suporta payloads Pix maiores que 106 bytes (versões 7..12).
        Assert.True(payload.Length > 106);
        var svgResult = QrCodeSvgGenerator.GerarSvg(payload);
        Assert.True(svgResult.IsSuccess);
        Assert.Contains("<svg", svgResult.Value, StringComparison.Ordinal);
    }

    /// <summary>
    /// Garante que chaves Pix vazias ou valores negativos são rejeitados com erro de validação.
    /// </summary>
    [Fact]
    public void GerarPayload_ComChaveVaziaOuValorNegativo_DeveRetornarErroDeValidacao()
    {
        var semChave = PixPayloadGenerator.GerarPayload("", "Dr. João", "Brasília", 100m);
        Assert.True(semChave.IsFailure);
        Assert.Equal(ErrorType.Validation, semChave.Error.Type);

        var valorNegativo = PixPayloadGenerator.GerarPayload("12345678901", "Dr. João", "Brasília", -10m);
        Assert.True(valorNegativo.IsFailure);
        Assert.Equal(ErrorType.Validation, valorNegativo.Error.Type);
    }

    /// <summary>
    /// Garante que cidade nula ou vazia usa o fallback seguro <c>BRASIL</c>.
    /// </summary>
    [Fact]
    public void GerarPayload_SemCidadeInformada_DeveUsarFallbackBrasil()
    {
        var resultado = PixPayloadGenerator.GerarPayload("12345678901", "Vet Exemplo", null, null);

        Assert.True(resultado.IsSuccess);
        Assert.Contains("6006BRASIL", resultado.Value, StringComparison.Ordinal);
    }
}
