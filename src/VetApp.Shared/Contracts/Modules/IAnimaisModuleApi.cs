using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>Animais</c> exposto via DI padrão do .NET para consulta por outros módulos
/// sem expor entidades internas ou o <c>AnimaisDbContext</c>.
/// </summary>
public interface IAnimaisModuleApi
{
    /// <summary>
    /// Obtém os metadados resumidos de um animal ativo pelo seu identificador.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AnimalResumoDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém em lote os metadados resumidos dos animais ativos correspondentes aos identificadores informados.
    /// </summary>
    /// <param name="animalIds">Coleção de identificadores únicos de animais.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista somente leitura de <see cref="AnimalResumoDto"/> ativos ordenados por nome.</returns>
    Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os metadados resumidos de todos os animais ativos pertencentes ao proprietário informado.
    /// </summary>
    /// <param name="proprietarioId">Identificador único do proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista somente leitura de <see cref="AnimalResumoDto"/> ativos ordenados por nome.</returns>
    Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza em lote o peso atual (<c>PesoKg</c>) dos animais ativos informados após registro de pesagem.
    /// </summary>
    /// <param name="pesosPorAnimalId">Dicionário mapeando cada <c>AnimalId</c> ao novo peso em quilogramas (maior que zero).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo a quantidade de animais atualizados.</returns>
    Task<Result<int>> AtualizarPesosEmLoteAsync(
        IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Vincula automaticamente a filiação (<c>MaeId</c> e opcionalmente <c>PaiId</c>) de uma cria cadastrada
    /// ao registrar um evento de parto no módulo de Reprodução, respeitando a integridade genealógica.
    /// </summary>
    /// <param name="animalCriaId">Identificador único da cria cadastrada.</param>
    /// <param name="maeId">Identificador único da fêmea (mãe).</param>
    /// <param name="paiId">Identificador opcional do reprodutor (pai).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha de validação/não encontrado.</returns>
    Task<Result> VincularFiliacaoCriaAsync(
        Guid animalCriaId,
        Guid maeId,
        Guid? paiId,
        CancellationToken cancellationToken = default);
}
