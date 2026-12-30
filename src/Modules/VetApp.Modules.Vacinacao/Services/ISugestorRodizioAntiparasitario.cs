using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Modules.Vacinacao.Services;

/// <summary>
/// Serviço de domínio responsável por analisar o histórico recente de antiparasitários de um animal
/// e sugerir o rodízio de grupos químicos para prevenir resistência parasitária.
/// </summary>
public interface ISugestorRodizioAntiparasitario
{
    /// <summary>
    /// Analisa as últimas <paramref name="limiteAnalise"/> aplicações antiparasitárias do animal
    /// e identifica uso consecutivo repetido do mesmo grupo químico.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="historico">Histórico de aplicações antiparasitárias com grupo químico informado.</param>
    /// <param name="limiteAnalise">Quantidade máxima de aplicações recentes consideradas (padrão: 5).</param>
    /// <returns><see cref="RodizioAntiparasitarioDto"/> com alerta de resistência e grupos químicos sugeridos.</returns>
    RodizioAntiparasitarioDto Analisar(
        Guid animalId,
        IReadOnlyList<HistoricoAntiparasitarioItemDto> historico,
        int limiteAnalise = 5);
}
