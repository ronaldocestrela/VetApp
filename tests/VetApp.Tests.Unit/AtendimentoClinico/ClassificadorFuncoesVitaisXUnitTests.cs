using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using Xunit;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para <see cref="ClassificadorFuncoesVitais"/>, validando faixas fisiológicas
/// de referência por espécie (limites inferiores, normais e superiores) para FC, FR e Temperatura.
/// </summary>
public sealed class ClassificadorFuncoesVitaisXUnitTests
{
    private readonly IClassificadorFuncoesVitais _classificador = new ClassificadorFuncoesVitais();

    /// <summary>
    /// Valida a classificação de Frequência Cardíaca (bpm) nos limites inferiores, normais e superiores por espécie.
    /// </summary>
    [Theory]
    // Bovino: 48 – 84 bpm
    [InlineData(EspecieAnimal.Bovino, 47, ClassificacaoFrequenciaCardiaca.Bradicardia)]
    [InlineData(EspecieAnimal.Bovino, 48, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Bovino, 66, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Bovino, 84, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Bovino, 85, ClassificacaoFrequenciaCardiaca.Taquicardia)]
    // Equino: 28 – 44 bpm
    [InlineData(EspecieAnimal.Equino, 27, ClassificacaoFrequenciaCardiaca.Bradicardia)]
    [InlineData(EspecieAnimal.Equino, 28, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Equino, 36, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Equino, 44, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Equino, 45, ClassificacaoFrequenciaCardiaca.Taquicardia)]
    // Caprino: 70 – 90 bpm
    [InlineData(EspecieAnimal.Caprino, 69, ClassificacaoFrequenciaCardiaca.Bradicardia)]
    [InlineData(EspecieAnimal.Caprino, 70, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Caprino, 80, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Caprino, 90, ClassificacaoFrequenciaCardiaca.Normocardia)]
    [InlineData(EspecieAnimal.Caprino, 91, ClassificacaoFrequenciaCardiaca.Taquicardia)]
    public void ClassificarFrequenciaCardiaca_DeveClassificarCorretamentePorEspecie(
        EspecieAnimal especie,
        int bpm,
        ClassificacaoFrequenciaCardiaca esperado)
    {
        var resultado = _classificador.ClassificarFrequenciaCardiaca(especie, bpm);

        Assert.Equal(esperado, resultado);
    }

    /// <summary>
    /// Valida a classificação de Frequência Respiratória (mpm) nos limites inferiores, normais e superiores por espécie.
    /// </summary>
    [Theory]
    // Bovino: 10 – 30 mpm
    [InlineData(EspecieAnimal.Bovino, 9, ClassificacaoFrequenciaRespiratoria.Bradipneia)]
    [InlineData(EspecieAnimal.Bovino, 10, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Bovino, 20, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Bovino, 30, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Bovino, 31, ClassificacaoFrequenciaRespiratoria.Taquipneia)]
    // Equino: 8 – 16 mpm
    [InlineData(EspecieAnimal.Equino, 7, ClassificacaoFrequenciaRespiratoria.Bradipneia)]
    [InlineData(EspecieAnimal.Equino, 8, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Equino, 12, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Equino, 16, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Equino, 17, ClassificacaoFrequenciaRespiratoria.Taquipneia)]
    // Caprino: 15 – 30 mpm
    [InlineData(EspecieAnimal.Caprino, 14, ClassificacaoFrequenciaRespiratoria.Bradipneia)]
    [InlineData(EspecieAnimal.Caprino, 15, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Caprino, 22, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Caprino, 30, ClassificacaoFrequenciaRespiratoria.Normopneia)]
    [InlineData(EspecieAnimal.Caprino, 31, ClassificacaoFrequenciaRespiratoria.Taquipneia)]
    public void ClassificarFrequenciaRespiratoria_DeveClassificarCorretamentePorEspecie(
        EspecieAnimal especie,
        int mpm,
        ClassificacaoFrequenciaRespiratoria esperado)
    {
        var resultado = _classificador.ClassificarFrequenciaRespiratoria(especie, mpm);

        Assert.Equal(esperado, resultado);
    }

    /// <summary>
    /// Valida a classificação de Temperatura Corporal (°C) nos limites inferiores, normais e superiores por espécie.
    /// </summary>
    [Theory]
    // Bovino: 38.0 – 39.3 °C
    [InlineData(EspecieAnimal.Bovino, 37.9, ClassificacaoTemperatura.Hipotermia)]
    [InlineData(EspecieAnimal.Bovino, 38.0, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Bovino, 38.6, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Bovino, 39.3, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Bovino, 39.4, ClassificacaoTemperatura.Hipertermia)]
    // Equino: 37.5 – 38.5 °C
    [InlineData(EspecieAnimal.Equino, 37.4, ClassificacaoTemperatura.Hipotermia)]
    [InlineData(EspecieAnimal.Equino, 37.5, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Equino, 38.0, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Equino, 38.5, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Equino, 38.6, ClassificacaoTemperatura.Hipertermia)]
    // Caprino: 38.5 – 40.0 °C
    [InlineData(EspecieAnimal.Caprino, 38.4, ClassificacaoTemperatura.Hipotermia)]
    [InlineData(EspecieAnimal.Caprino, 38.5, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Caprino, 39.2, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Caprino, 40.0, ClassificacaoTemperatura.Normotermia)]
    [InlineData(EspecieAnimal.Caprino, 40.1, ClassificacaoTemperatura.Hipertermia)]
    public void ClassificarTemperatura_DeveClassificarCorretamentePorEspecie(
        EspecieAnimal especie,
        double tempDouble,
        ClassificacaoTemperatura esperado)
    {
        var resultado = _classificador.ClassificarTemperatura(especie, (decimal)tempDouble);

        Assert.Equal(esperado, resultado);
    }

    /// <summary>
    /// Garante que a espécie <see cref="EspecieAnimal.Outro"/> não gera sugestão automática nem faixa fixa.
    /// </summary>
    [Fact]
    public void Classificar_DeveRetornarNull_QuandoEspecieForOutro()
    {
        Assert.Null(_classificador.ClassificarFrequenciaCardiaca(EspecieAnimal.Outro, 60));
        Assert.Null(_classificador.ClassificarFrequenciaRespiratoria(EspecieAnimal.Outro, 20));
        Assert.Null(_classificador.ClassificarTemperatura(EspecieAnimal.Outro, 38.5m));
        Assert.Null(_classificador.ObterFaixasReferencia(EspecieAnimal.Outro));
    }

    /// <summary>
    /// Garante que valores numéricos nulos retornam classificação nula.
    /// </summary>
    [Fact]
    public void Classificar_DeveRetornarNull_QuandoValorNumericoForNulo()
    {
        Assert.Null(_classificador.ClassificarFrequenciaCardiaca(EspecieAnimal.Bovino, null));
        Assert.Null(_classificador.ClassificarFrequenciaRespiratoria(EspecieAnimal.Equino, null));
        Assert.Null(_classificador.ClassificarTemperatura(EspecieAnimal.Caprino, null));
    }

    /// <summary>
    /// Garante que <see cref="IClassificadorFuncoesVitais.ObterFaixasReferencia"/> retorna faixas válidas para Bovino, Equino e Caprino.
    /// </summary>
    [Theory]
    [InlineData(EspecieAnimal.Bovino, 48, 84, 10, 30, 38.0, 39.3)]
    [InlineData(EspecieAnimal.Equino, 28, 44, 8, 16, 37.5, 38.5)]
    [InlineData(EspecieAnimal.Caprino, 70, 90, 15, 30, 38.5, 40.0)]
    public void ObterFaixasReferencia_DeveRetornarLimitesEsperados(
        EspecieAnimal especie,
        int fcMin,
        int fcMax,
        int frMin,
        int frMax,
        double tempMin,
        double tempMax)
    {
        var faixas = _classificador.ObterFaixasReferencia(especie);

        Assert.NotNull(faixas);
        Assert.Equal(especie, faixas!.Especie);
        Assert.Equal(fcMin, faixas.FrequenciaCardiacaBpm.Minimo);
        Assert.Equal(fcMax, faixas.FrequenciaCardiacaBpm.Maximo);
        Assert.Equal(frMin, faixas.FrequenciaRespiratoriaMpm.Minimo);
        Assert.Equal(frMax, faixas.FrequenciaRespiratoriaMpm.Maximo);
        Assert.Equal((decimal)tempMin, faixas.TemperaturaCelsius.Minimo);
        Assert.Equal((decimal)tempMax, faixas.TemperaturaCelsius.Maximo);
    }
}
