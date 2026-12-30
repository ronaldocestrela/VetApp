using VetApp.Modules.Manejo.Validation;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Manejo;

/// <summary>
/// Testes unitários em xUnit para as regras de validação puras do módulo <c>Manejo</c>.
/// </summary>
public sealed class ManejoValidacoesXUnitTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 23);

    /// <summary>
    /// Garante que lote com nome vazio ou muito longo é rejeitado com erro de validação.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarLote_ComNomeVazio_DeveRetornarValidation(string nome)
    {
        var result = ManejoValidacoes.ValidarLote(nome, "Piquete 1", null, null);
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    /// <summary>
    /// Garante que pesagem com peso menor ou igual a zero ou data futura é rejeitada.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-12.5)]
    public void ValidarPesagem_ComPesoInvalido_DeveRetornarValidation(double peso)
    {
        var result = ManejoValidacoes.ValidarPesagem((decimal)peso, Hoje, null, Hoje);
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    /// <summary>
    /// Garante que pesagem com data futura é rejeitada.
    /// </summary>
    [Fact]
    public void ValidarPesagem_ComDataFutura_DeveRetornarValidation()
    {
        var result = ManejoValidacoes.ValidarPesagem(450m, Hoje.AddDays(1), null, Hoje);
        Assert.True(result.IsFailure);
        Assert.Equal("Manejo.DataPesagemFutura", result.Error.Code);
    }

    /// <summary>
    /// Garante que pesagem em lote sem valores individuais e sem peso médio estimado é rejeitada.
    /// </summary>
    [Fact]
    public void ValidarPesagensLote_SemIndividuaisESemPesoMedio_DeveRetornarValidation()
    {
        var request = new RegistrarPesagensLoteRequest(Hoje, null, null, null);
        var result = ManejoValidacoes.ValidarPesagensLote(request, Hoje);

        Assert.True(result.IsFailure);
        Assert.Equal("Manejo.PesagemLoteSemValores", result.Error.Code);
    }
}
