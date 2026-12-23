using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Vacinacao.Services;

/// <summary>
/// Serviço de aplicação responsável pelo cartão de vacinação/vermifugação, controle de carências,
/// aplicações de medicamentos, rodízio de antiparasitários e calendário profilático regional.
/// </summary>
public interface IVacinacaoService
{
    /// <summary>
    /// Registra uma nova aplicação de vacina, vermífugo ou carrapaticida para um animal autorizado.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="request">Dados da aplicação sanitária.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> criado.</returns>
    Task<Result<RegistroVacinaDto>> RegistrarAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista o histórico de vacinação, vermifugação e carrapaticidas de um animal ordenado por <c>DataAplicacao</c> decrescente.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="RegistroVacinaDto"/>.</returns>
    Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza um registro sanitário existente (permitido ao proprietário dono do animal ou ao autor do lançamento).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="request">Novos dados do registro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> atualizado.</returns>
    Task<Result<RegistroVacinaDto>> AtualizarAsync(
        Guid animalId,
        Guid registroId,
        Guid usuarioId,
        string role,
        AtualizarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclui um registro sanitário existente (permitido ao proprietário dono do animal ou ao autor do lançamento).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha tipada.</returns>
    Task<Result> ExcluirAsync(
        Guid animalId,
        Guid registroId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retorna os períodos de carência (abate/carne e ordenha/leite) atualmente vigentes para o animal informado.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de carências ativas.</returns>
    Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra uma aplicação de medicamento (antibiótico, anti-inflamatório ou antiparasitário) com controle de carência.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="request">Dados da aplicação de medicamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroAplicacaoMedicamentoDto"/> criado.</returns>
    Task<Result<RegistroAplicacaoMedicamentoDto>> RegistrarMedicamentoAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarAplicacaoMedicamentoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista o histórico de aplicações de medicamentos de um animal ordenado por data de aplicação decrescente.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="RegistroAplicacaoMedicamentoDto"/>.</returns>
    Task<Result<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>> ListarMedicamentosPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove uma aplicação de medicamento registrada (permitido ao proprietário dono do animal ou ao autor do lançamento).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="medicamentoId">Identificador do registro de medicamento.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    Task<Result> ExcluirMedicamentoAsync(
        Guid animalId,
        Guid medicamentoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Analisa o histórico antiparasitário recente do animal e retorna alertas de resistência e sugestões de rodízio.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="RodizioAntiparasitarioDto"/>.</returns>
    Task<Result<RodizioAntiparasitarioDto>> ObterRodizioAntiparasitariosAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os princípios ativos antiparasitários ativos do catálogo de referência, com filtro opcional por termo e grupo químico.
    /// </summary>
    /// <param name="termo">Termo opcional para busca parcial (tolerante a acentos) no nome ou descrição.</param>
    /// <param name="grupoQuimico">Filtro opcional por <see cref="GrupoQuimicoAntiparasitario"/>.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="PrincipioAtivoCatalogoDto"/>.</returns>
    Task<Result<IReadOnlyList<PrincipioAtivoCatalogoDto>>> ListarPrincipiosAtivosAsync(
        string? termo = null,
        GrupoQuimicoAntiparasitario? grupoQuimico = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cruzamento do calendário profilático regional com a UF da propriedade, espécies/idades do rebanho e vacinas aplicadas.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="ufFiltro">UF opcional para sobrescrever a UF cadastrada na propriedade.</param>
    /// <param name="anoReferencia">Ano de referência opcional (padrão: ano UTC atual).</param>
    /// <param name="proprietarioId">Filtro opcional de proprietário para médicos veterinários.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="CalendarioRegionalResponseDto"/>.</returns>
    Task<Result<CalendarioRegionalResponseDto>> ObterCalendarioRegionalAsync(
        Guid usuarioId,
        string role,
        string? ufFiltro = null,
        int? anoReferencia = null,
        Guid? proprietarioId = null,
        CancellationToken cancellationToken = default);
}
