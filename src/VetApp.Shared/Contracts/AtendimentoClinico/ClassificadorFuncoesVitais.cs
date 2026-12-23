using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.AtendimentoClinico;

/// <summary>
/// Implementação padrão de <see cref="IClassificadorFuncoesVitais"/> baseada nas faixas fisiológicas
/// clínicas de referência para animais adultos de grande porte (Bovino, Equino e Caprino).
/// </summary>
public sealed class ClassificadorFuncoesVitais : IClassificadorFuncoesVitais
{
    // Faixas fisiológicas inclusivas para adultos conforme semiologia veterinária clínica.
    private static readonly IReadOnlyDictionary<EspecieAnimal, FaixasFisiologicasEspecie> FaixasPorEspecie =
        new Dictionary<EspecieAnimal, FaixasFisiologicasEspecie>
        {
            [EspecieAnimal.Bovino] = new(
                Especie: EspecieAnimal.Bovino,
                FrequenciaCardiacaBpm: new(48, 84),
                FrequenciaRespiratoriaMpm: new(10, 30),
                TemperaturaCelsius: new(38.0m, 39.3m)),

            [EspecieAnimal.Equino] = new(
                Especie: EspecieAnimal.Equino,
                FrequenciaCardiacaBpm: new(28, 44),
                FrequenciaRespiratoriaMpm: new(8, 16),
                TemperaturaCelsius: new(37.5m, 38.5m)),

            [EspecieAnimal.Caprino] = new(
                Especie: EspecieAnimal.Caprino,
                FrequenciaCardiacaBpm: new(70, 90),
                FrequenciaRespiratoriaMpm: new(15, 30),
                TemperaturaCelsius: new(38.5m, 40.0m))
        };

    /// <inheritdoc />
    public ClassificacaoFrequenciaCardiaca? ClassificarFrequenciaCardiaca(EspecieAnimal especie, int? frequenciaCardiacaBpm)
    {
        if (!frequenciaCardiacaBpm.HasValue || !FaixasPorEspecie.TryGetValue(especie, out var faixas))
        {
            return null;
        }

        var valor = frequenciaCardiacaBpm.Value;
        if (valor < faixas.FrequenciaCardiacaBpm.Minimo)
        {
            return ClassificacaoFrequenciaCardiaca.Bradicardia;
        }

        if (valor > faixas.FrequenciaCardiacaBpm.Maximo)
        {
            return ClassificacaoFrequenciaCardiaca.Taquicardia;
        }

        return ClassificacaoFrequenciaCardiaca.Normocardia;
    }

    /// <inheritdoc />
    public ClassificacaoFrequenciaRespiratoria? ClassificarFrequenciaRespiratoria(EspecieAnimal especie, int? frequenciaRespiratoriaMpm)
    {
        if (!frequenciaRespiratoriaMpm.HasValue || !FaixasPorEspecie.TryGetValue(especie, out var faixas))
        {
            return null;
        }

        var valor = frequenciaRespiratoriaMpm.Value;
        if (valor < faixas.FrequenciaRespiratoriaMpm.Minimo)
        {
            return ClassificacaoFrequenciaRespiratoria.Bradipneia;
        }

        if (valor > faixas.FrequenciaRespiratoriaMpm.Maximo)
        {
            return ClassificacaoFrequenciaRespiratoria.Taquipneia;
        }

        return ClassificacaoFrequenciaRespiratoria.Normopneia;
    }

    /// <inheritdoc />
    public ClassificacaoTemperatura? ClassificarTemperatura(EspecieAnimal especie, decimal? temperaturaCelsius)
    {
        if (!temperaturaCelsius.HasValue || !FaixasPorEspecie.TryGetValue(especie, out var faixas))
        {
            return null;
        }

        var valor = temperaturaCelsius.Value;
        if (valor < faixas.TemperaturaCelsius.Minimo)
        {
            return ClassificacaoTemperatura.Hipotermia;
        }

        if (valor > faixas.TemperaturaCelsius.Maximo)
        {
            return ClassificacaoTemperatura.Hipertermia;
        }

        return ClassificacaoTemperatura.Normotermia;
    }

    /// <inheritdoc />
    public FaixasFisiologicasEspecie? ObterFaixasReferencia(EspecieAnimal especie)
        => FaixasPorEspecie.TryGetValue(especie, out var faixas) ? faixas : null;
}
