using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.AtendimentoClinico;

/// <summary>
/// Representa um intervalo fisiológico inclusivo de referência (mínimo e máximo) para um sinal vital.
/// </summary>
/// <typeparam name="T">Tipo numérico do parâmetro vital.</typeparam>
/// <param name="Minimo">Limite inferior inclusivo da faixa normal.</param>
/// <param name="Maximo">Limite superior inclusivo da faixa normal.</param>
public sealed record FaixaFisiologica<T>(T Minimo, T Maximo) where T : struct, IComparable<T>;

/// <summary>
/// Conjunto de faixas fisiológicas de referência de funções vitais para uma espécie de grande porte.
/// </summary>
/// <param name="Especie">Espécie animal à qual as faixas se aplicam.</param>
/// <param name="FrequenciaCardiacaBpm">Faixa normal de frequência cardíaca em batimentos por minuto (bpm).</param>
/// <param name="FrequenciaRespiratoriaMpm">Faixa normal de frequência respiratória em movimentos por minuto (mpm).</param>
/// <param name="TemperaturaCelsius">Faixa normal de temperatura corporal em graus Celsius (°C).</param>
public sealed record FaixasFisiologicasEspecie(
    EspecieAnimal Especie,
    FaixaFisiologica<int> FrequenciaCardiacaBpm,
    FaixaFisiologica<int> FrequenciaRespiratoriaMpm,
    FaixaFisiologica<decimal> TemperaturaCelsius);

/// <summary>
/// Serviço de domínio responsável por classificar automaticamente as funções vitais
/// (Frequência Cardíaca, Frequência Respiratória e Temperatura) conforme a espécie do animal.
/// </summary>
public interface IClassificadorFuncoesVitais
{
    /// <summary>
    /// Classifica a frequência cardíaca em bpm de acordo com a faixa fisiológica da espécie informada.
    /// </summary>
    /// <param name="especie">Espécie do animal avaliado.</param>
    /// <param name="frequenciaCardiacaBpm">Valor aferido em batimentos por minuto (bpm).</param>
    /// <returns>
    /// Classificação sugerida (<see cref="ClassificacaoFrequenciaCardiaca"/>) ou <c>null</c>
    /// quando o valor não for informado ou a espécie não possuir faixa de referência fixa.
    /// </returns>
    ClassificacaoFrequenciaCardiaca? ClassificarFrequenciaCardiaca(EspecieAnimal especie, int? frequenciaCardiacaBpm);

    /// <summary>
    /// Classifica a frequência respiratória em mpm de acordo com a faixa fisiológica da espécie informada.
    /// </summary>
    /// <param name="especie">Espécie do animal avaliado.</param>
    /// <param name="frequenciaRespiratoriaMpm">Valor aferido em movimentos por minuto (mpm).</param>
    /// <returns>
    /// Classificação sugerida (<see cref="ClassificacaoFrequenciaRespiratoria"/>) ou <c>null</c>
    /// quando o valor não for informado ou a espécie não possuir faixa de referência fixa.
    /// </returns>
    ClassificacaoFrequenciaRespiratoria? ClassificarFrequenciaRespiratoria(EspecieAnimal especie, int? frequenciaRespiratoriaMpm);

    /// <summary>
    /// Classifica a temperatura corporal em °C de acordo com a faixa fisiológica da espécie informada.
    /// </summary>
    /// <param name="especie">Espécie do animal avaliado.</param>
    /// <param name="temperaturaCelsius">Valor aferido em graus Celsius (°C).</param>
    /// <returns>
    /// Classificação sugerida (<see cref="ClassificacaoTemperatura"/>) ou <c>null</c>
    /// quando o valor não for informado ou a espécie não possuir faixa de referência fixa.
    /// </returns>
    ClassificacaoTemperatura? ClassificarTemperatura(EspecieAnimal especie, decimal? temperaturaCelsius);

    /// <summary>
    /// Obtém as faixas fisiológicas de referência para a espécie especificada.
    /// </summary>
    /// <param name="especie">Espécie animal consultada.</param>
    /// <returns>
    /// As faixas fisiológicas configuradas para a espécie, ou <c>null</c> quando a espécie não possui faixa padrão.
    /// </returns>
    FaixasFisiologicasEspecie? ObterFaixasReferencia(EspecieAnimal especie);
}
