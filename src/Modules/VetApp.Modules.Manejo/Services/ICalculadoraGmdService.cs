using VetApp.Modules.Manejo.Data.Entities;
using VetApp.Shared.Contracts.Manejo;

namespace VetApp.Modules.Manejo.Services;

/// <summary>
/// Serviço puro de domínio responsável pelo cálculo de Ganho de Peso Médio Diário (GMD)
/// e detecção de alertas de perda de peso atípica a partir da série histórica de pesagens.
/// </summary>
public interface ICalculadoraGmdService
{
    /// <summary>
    /// Calcula a curva histórica de pesagens, o GMD por intervalo consecutivo, o GMD médio do período
    /// e os alertas de perda de peso atípica.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="nomeAnimal">Nome do animal para compor o DTO de resposta.</param>
    /// <param name="pesagens">Coleção de registros de pesagem do período.</param>
    /// <param name="limiarPerdaPercentual">Limiar percentual (positivo) para sinalizar perda atípica (padrão: 5%).</param>
    /// <returns><see cref="CurvaGmdResponseDto"/> consolidado e ordenado cronologicamente.</returns>
    CurvaGmdResponseDto Calcular(
        Guid animalId,
        string nomeAnimal,
        IReadOnlyCollection<RegistroPesagem> pesagens,
        decimal limiarPerdaPercentual = 5m);
}
