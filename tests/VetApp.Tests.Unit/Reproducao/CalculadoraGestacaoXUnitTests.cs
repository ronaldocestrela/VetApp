using VetApp.Modules.Reproducao.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Reproducao;

/// <summary>
/// Testes unitários xUnit (TDD) para cálculo fisiológico de previsão de parto por espécie
/// e validações puras do módulo <c>Reproducao</c>.
/// </summary>
public sealed class CalculadoraGestacaoXUnitTests
{
    [Theory]
    [InlineData(EspecieAnimal.Bovino, 285)]
    [InlineData(EspecieAnimal.Equino, 340)]
    [InlineData(EspecieAnimal.Caprino, 150)]
    public void CalcularDataPrevistaParto_DeveSomarDiasFisiologicosPorEspecie(EspecieAnimal especie, int diasEsperados)
    {
        var dataIa = new DateOnly(2026, 3, 1);

        var prevista = ReproducaoValidacoes.CalcularDataPrevistaParto(especie, dataIa);

        Assert.NotNull(prevista);
        Assert.Equal(dataIa.AddDays(diasEsperados), prevista.Value);
    }

    [Fact]
    public void CalcularDataPrevistaParto_ParaOutraEspecie_DeveRetornarNulo()
    {
        var prevista = ReproducaoValidacoes.CalcularDataPrevistaParto(EspecieAnimal.Outro, new DateOnly(2026, 3, 1));

        Assert.Null(prevista);
    }

    [Fact]
    public void ValidarCriacaoEvento_DiagnosticoSemResultado_DeveRetornarValidation()
    {
        var req = new CriarEventoReprodutivoRequest(
            Guid.NewGuid(),
            TipoEventoReprodutivo.DiagnosticoGestacao,
            new DateOnly(2026, 4, 15));

        var result = ReproducaoValidacoes.ValidarCriacaoEvento(req);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Reproducao.ResultadoGestacaoObrigatorio", result.Error.Code);
    }

    [Fact]
    public void ValidarCriacaoEvento_ReprodutorIgualAFemea_DeveRetornarValidation()
    {
        var id = Guid.NewGuid();
        var req = new CriarEventoReprodutivoRequest(
            id,
            TipoEventoReprodutivo.CoberturaNatural,
            new DateOnly(2026, 4, 15),
            AnimalReprodutorId: id);

        var result = ReproducaoValidacoes.ValidarCriacaoEvento(req);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }
}
