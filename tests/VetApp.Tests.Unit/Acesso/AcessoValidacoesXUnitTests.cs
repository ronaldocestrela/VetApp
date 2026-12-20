using VetApp.Modules.Acesso.Validation;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Acesso;

/// <summary>
/// Testes unitários em xUnit para geração e validação de códigos de convite do módulo <c>Acesso</c>.
/// </summary>
public sealed class AcessoValidacoesXUnitTests
{
    private const string CaracteresAmbiguos = "0O1I";

    /// <summary>
    /// Garante que o gerador produz códigos alfanuméricos maiúsculos de 8 caracteres sem caracteres ambíguos.
    /// </summary>
    [Fact]
    public void GerarCodigoAcesso_DeveRetornar8CaracteresAlfanumericosMaiusculosSemAmbiguidade()
    {
        var gerados = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < 50; i++)
        {
            var codigo = AcessoValidacoes.GerarCodigoAcesso();

            Assert.Equal(AcessoValidacoes.TamanhoCodigoAcesso, codigo.Length);
            Assert.All(codigo, c =>
            {
                Assert.True(char.IsUpper(c) || char.IsDigit(c));
                Assert.DoesNotContain(c, CaracteresAmbiguos);
            });
            gerados.Add(codigo);
        }

        Assert.True(gerados.Count > 45);
    }

    /// <summary>
    /// Garante que códigos válidos com espaços laterais ou letras minúsculas são normalizados corretamente.
    /// </summary>
    [Theory]
    [InlineData("ab34cd56", "AB34CD56")]
    [InlineData("  x9k2m7p4  ", "X9K2M7P4")]
    [InlineData("ABCD2345", "ABCD2345")]
    public void ValidarENormalizarCodigoAcesso_QuandoValido_DeveRetornarMaiusculo(string entrada, string esperado)
    {
        var result = AcessoValidacoes.ValidarENormalizarCodigoAcesso(entrada);

        Assert.True(result.IsSuccess);
        Assert.Equal(esperado, result.Value);
    }

    /// <summary>
    /// Garante que códigos vazios, fora do tamanho de 8 caracteres ou com símbolos são rejeitados com Validation.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABC123")]
    [InlineData("ABC123456")]
    [InlineData("ABCD-123")]
    [InlineData("ABCD 123")]
    public void ValidarENormalizarCodigoAcesso_QuandoInvalido_DeveRetornarValidation(string? entrada)
    {
        var result = AcessoValidacoes.ValidarENormalizarCodigoAcesso(entrada);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }
}
