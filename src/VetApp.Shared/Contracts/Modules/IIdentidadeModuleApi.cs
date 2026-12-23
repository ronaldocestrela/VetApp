using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo de Identidade exposto via DI padrão do .NET para outros módulos do Monólito Modular.
/// </summary>
public interface IIdentidadeModuleApi
{
    /// <summary>
    /// Obtém os dados resumidos de um usuário cadastrado pelo seu identificador, sem expor o <c>DbContext</c> interno.
    /// </summary>
    /// <param name="userId">Identificador único do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="UsuarioResumoDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém em lote os dados resumidos de múltiplos usuários cadastrados pelos seus identificadores.
    /// </summary>
    /// <param name="userIds">Coleção de identificadores únicos de usuários.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo dicionário indexado por <c>UserId</c>.</returns>
    Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reutiliza um proprietário pré-cadastrado (pendente) existente por e-mail ou telefone normalizado,
    /// ou cria um novo registro pendente. Retorna conflito caso já exista conta ativa com os mesmos dados.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário responsável pelo pré-cadastro.</param>
    /// <param name="request">Dados mínimos do proprietário pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ProprietarioPendenteDto"/> ou erro de validação/conflito.</returns>
    Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(
        Guid veterinarioId,
        ProprietarioPendenteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Valida que o identificador informado pertence a um proprietário com cadastro pendente de ativação.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ProprietarioPendenteDto"/> ou erro <c>NotFound</c>/<c>Conflict</c>.</returns>
    Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os proprietários pendentes de ativação pré-cadastrados pelo médico veterinário informado.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de proprietários pendentes.</returns>
    Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca médicos veterinários ativos por e-mail ou número/UF do CRMV para concessão direta de acesso.
    /// </summary>
    /// <param name="termo">Termo de busca (e-mail, CRMV ou CRMV/UF).</param>
    /// <param name="limite">Quantidade máxima de resultados retornados (padrão: 10).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo a lista de médicos veterinários encontrados.</returns>
    Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
        string termo,
        int limite = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Localiza um proprietário ativo pelo endereço de e-mail ou telefone cadastrado.
    /// </summary>
    /// <param name="identificador">E-mail ou telefone (com ou sem máscara) do proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="UsuarioResumoDto"/> do proprietário ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(
        string identificador,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a chave lógica da assinatura visual (rubrica PNG) cadastrada para o médico veterinário informado, caso exista.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a chave lógica no storage ou <see langword="null"/> se não houver rubrica cadastrada.</returns>
    Task<Result<string?>> ObterAssinaturaStorageKeyAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os dados de recebimento via Pix cadastrados no perfil do médico veterinário, caso existam.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="DadosPixVeterinarioDto"/> ou <see langword="null"/> se não houver chave Pix configurada.</returns>
    Task<Result<DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calcula e retorna o status efetivo do plano/período de teste gratuito do usuário no instante atual.
    /// </summary>
    /// <param name="userId">Identificador único do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="StatusPlano"/> efetivo (<c>Trial</c>, <c>Ativo</c> ou <c>Expirado</c>).</returns>
    Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
