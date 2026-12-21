using VetApp.Modules.Identidade.Validation;
using Xunit;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários (xUnit) para validações e normalizações de CRMV e UF do módulo de Identidade.
/// </summary>
public sealed class IdentidadeValidacoesXUnitTests
{
    [Theory]
    [InlineData("sp", "SP")]
    [InlineData(" MG ", "MG")]
    [InlineData("RS", "RS")]
    public void NormalizarEValidarUf_DeveAceitarUfsBrasileirasValidas(string entrada, string esperado)
    {
        var valido = IdentidadeValidacoes.TryNormalizarUf(entrada, out var normalizado);

        Assert.True(valido);
        Assert.Equal(esperado, normalizado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("XX")]
    [InlineData("SAO")]
    [InlineData("12")]
    public void NormalizarEValidarUf_DeveRejeitarUfsInvalidas(string? entrada)
    {
        var valido = IdentidadeValidacoes.TryNormalizarUf(entrada, out _);

        Assert.False(valido);
    }

    [Theory]
    [InlineData(" 12345 ", "12345")]
    [InlineData("vp-9876", "VP-9876")]
    public void NormalizarEValidarCrmv_DeveNormalizarEmMaiusculas(string entrada, string esperado)
    {
        var valido = IdentidadeValidacoes.TryNormalizarCrmv(entrada, out var normalizado);

        Assert.True(valido);
        Assert.Equal(esperado, normalizado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB")]
    [InlineData("12345@#$")]
    public void NormalizarEValidarCrmv_DeveRejeitarFormatosInvalidos(string? entrada)
    {
        var valido = IdentidadeValidacoes.TryNormalizarCrmv(entrada, out _);

        Assert.False(valido);
    }

    [Theory]
    [InlineData("(11) 99999-8888", "11999998888")]
    [InlineData("34 3211-4455", "3432114455")]
    [InlineData("+55 (62) 98765-4321", "5562987654321")]
    public void TryNormalizarTelefone_DeveExtrairApenasDigitosValidos(string entrada, string esperado)
    {
        var valido = IdentidadeValidacoes.TryNormalizarTelefone(entrada, out var normalizado);

        Assert.True(valido);
        Assert.Equal(esperado, normalizado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123456789")]
    [InlineData("1234567890123456")]
    [InlineData("(11) abc")]
    public void TryNormalizarTelefone_DeveRejeitarTelefonesInvalidos(string? entrada)
    {
        var valido = IdentidadeValidacoes.TryNormalizarTelefone(entrada, out _);

        Assert.False(valido);
    }
}
