using VetApp.Modules.Manejo.Data.Entities;
using VetApp.Modules.Manejo.Services;
using Xunit;

namespace VetApp.Tests.Unit.Manejo;

/// <summary>
/// Testes unitários em xUnit para o cálculo determinístico da curva de GMD e alertas de perda de peso atípica.
/// </summary>
public sealed class CalculadoraGmdXUnitTests
{
    private readonly CalculadoraGmdService _sut = new();

    /// <summary>
    /// Garante que o GMD positivo, nulo e acumulado do período são calculados com precisão exata.
    /// </summary>
    [Fact]
    public void Calcular_ComGanhoPositivoENulo_DeveCalcularGmdPorIntervaloEAcumulado()
    {
        var animalId = Guid.NewGuid();
        var pesagens = new[]
        {
            CriarPesagem(animalId, 300m, new DateOnly(2026, 1, 1)),
            CriarPesagem(animalId, 330m, new DateOnly(2026, 1, 31)), // +30 kg em 30 dias => 1.000 kg/dia
            CriarPesagem(animalId, 330m, new DateOnly(2026, 2, 10))  // 0 kg em 10 dias => 0.000 kg/dia
        };

        var curva = _sut.Calcular(animalId, "Touro Nelore", pesagens);

        Assert.Equal(300m, curva.PesoInicialKg);
        Assert.Equal(330m, curva.PesoAtualKg);
        Assert.Equal(30m, curva.GanhoTotalKg);
        Assert.Equal(40, curva.DiasTotais);
        Assert.Equal(0.750m, curva.GmdMedioPeriodoKgPorDia);
        Assert.False(curva.PossuiAlertaPerdaAtiva);
        Assert.Equal(3, curva.Pontos.Count);

        Assert.Null(curva.Pontos[0].GmdKgPorDia);
        Assert.Equal(1.000m, curva.Pontos[1].GmdKgPorDia);
        Assert.Equal(10.00m, curva.Pontos[1].VariacaoPercentual);
        Assert.False(curva.Pontos[1].AlertaPerdaPeso);

        Assert.Equal(0.000m, curva.Pontos[2].GmdKgPorDia);
        Assert.False(curva.Pontos[2].AlertaPerdaPeso);
    }

    /// <summary>
    /// Garante que perda de peso com GMD negativo dispara alerta, indicando perda atípica quando ultrapassa o limiar percentual.
    /// </summary>
    [Fact]
    public void Calcular_ComPerdaDePesoAtipica_DeveDispararAlertaPerdaPeso()
    {
        var animalId = Guid.NewGuid();
        var pesagens = new[]
        {
            CriarPesagem(animalId, 400m, new DateOnly(2026, 3, 1)),
            CriarPesagem(animalId, 370m, new DateOnly(2026, 3, 16)) // -30 kg (-7.5%) em 15 dias => -2.000 kg/dia
        };

        var curva = _sut.Calcular(animalId, "Vaca Girolando", pesagens, limiarPerdaPercentual: 5m);

        Assert.True(curva.PossuiAlertaPerdaAtiva);
        Assert.Equal(-2.000m, curva.GmdMedioPeriodoKgPorDia);
        Assert.True(curva.Pontos[1].AlertaPerdaPeso);
        Assert.Equal(-7.50m, curva.Pontos[1].VariacaoPercentual);
        Assert.Contains("atípica", curva.Pontos[1].MotivoAlerta, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Garante comportamento seguro quando há zero ou apenas uma pesagem registrada.
    /// </summary>
    [Fact]
    public void Calcular_ComZeroOuUmaPesagem_DeveRetornarSemGmdESemAlerta()
    {
        var animalId = Guid.NewGuid();

        var vazia = _sut.Calcular(animalId, "Bezerro", []);
        Assert.Empty(vazia.Pontos);
        Assert.Null(vazia.GmdMedioPeriodoKgPorDia);
        Assert.False(vazia.PossuiAlertaPerdaAtiva);

        var unica = _sut.Calcular(animalId, "Bezerro", [CriarPesagem(animalId, 180m, new DateOnly(2026, 4, 1))]);
        Assert.Single(unica.Pontos);
        Assert.Equal(180m, unica.PesoInicialKg);
        Assert.Equal(180m, unica.PesoAtualKg);
        Assert.Null(unica.GmdMedioPeriodoKgPorDia);
        Assert.False(unica.PossuiAlertaPerdaAtiva);
    }

    /// <summary>
    /// Garante que observações e identificador de lote de cada pesagem são preservados nos pontos da curva GMD.
    /// </summary>
    [Fact]
    public void Calcular_DevePreservarObservacoesELoteIdNosPontos()
    {
        var animalId = Guid.NewGuid();
        var loteId = Guid.NewGuid();
        var pesagens = new[]
        {
            CriarPesagem(animalId, 310m, new DateOnly(2026, 5, 1), "Entrada no piquete", loteId),
            CriarPesagem(animalId, 325m, new DateOnly(2026, 5, 16), "Pesagem de conferência", loteId)
        };

        var curva = _sut.Calcular(animalId, "Novilha Nelore", pesagens);

        Assert.Equal(2, curva.Pontos.Count);
        Assert.Equal("Entrada no piquete", curva.Pontos[0].Observacoes);
        Assert.Equal(loteId, curva.Pontos[0].LoteId);
        Assert.Equal("Pesagem de conferência", curva.Pontos[1].Observacoes);
        Assert.Equal(loteId, curva.Pontos[1].LoteId);
    }

    /// <summary>
    /// Garante que perda leve (abaixo do limiar percentual configurado) sinaliza GMD negativo,
    /// enquanto perda igual/acima do limiar customizado sinaliza perda atípica.
    /// </summary>
    [Fact]
    public void Calcular_ComLimiarCustomizadoEPerdaLeve_DeveClassificarMotivoCorretamente()
    {
        var animalId = Guid.NewGuid();
        var pesagens = new[]
        {
            CriarPesagem(animalId, 400m, new DateOnly(2026, 6, 1)),
            CriarPesagem(animalId, 388m, new DateOnly(2026, 6, 11)) // -12 kg (-3.0%) em 10 dias => -1.200 kg/dia
        };

        var curvaLimiarAlto = _sut.Calcular(animalId, "Touro", pesagens, limiarPerdaPercentual: 10m);
        Assert.True(curvaLimiarAlto.PossuiAlertaPerdaAtiva);
        Assert.Equal(10m, curvaLimiarAlto.LimiarPerdaPercentual);
        Assert.Contains("GMD negativo", curvaLimiarAlto.Pontos[1].MotivoAlerta, StringComparison.OrdinalIgnoreCase);

        var curvaLimiarBaixo = _sut.Calcular(animalId, "Touro", pesagens, limiarPerdaPercentual: 3m);
        Assert.True(curvaLimiarBaixo.PossuiAlertaPerdaAtiva);
        Assert.Equal(3m, curvaLimiarBaixo.LimiarPerdaPercentual);
        Assert.Contains("atípica", curvaLimiarBaixo.Pontos[1].MotivoAlerta, StringComparison.OrdinalIgnoreCase);
    }

    private static RegistroPesagem CriarPesagem(
        Guid animalId,
        decimal pesoKg,
        DateOnly data,
        string? observacoes = null,
        Guid? loteId = null) => new()
    {
        Id = Guid.NewGuid(),
        AnimalId = animalId,
        LoteId = loteId,
        PesoKg = pesoKg,
        DataPesagem = data,
        Observacoes = observacoes,
        RegistradoPorUserId = Guid.NewGuid(),
        RegistradoEmUtc = DateTime.UtcNow
    };
}
