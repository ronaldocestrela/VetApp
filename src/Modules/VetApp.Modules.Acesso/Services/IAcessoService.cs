using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Results;

namespace VetApp.Modules.Acesso.Services;

/// <summary>
/// Serviço de domínio e aplicação do módulo <c>Acesso</c> para geração/resgate de convites e controle de permissões.
/// </summary>
public interface IAcessoService
{
    /// <summary>
    /// Gera um novo código de acesso com validade de 24 horas para um animal pertencente ao proprietário autenticado.
    /// </summary>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="request">Requisição contendo o identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="ConviteAcessoDto"/> gerado.</returns>
    Task<Result<ConviteAcessoDto>> GerarConviteAsync(
        Guid proprietarioId,
        GerarConviteAcessoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resgata um código de acesso informado por um médico veterinário, concedendo permissão ativa ao animal.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário autenticado.</param>
    /// <param name="request">Requisição contendo o código de acesso.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> criado.</returns>
    Task<Result<AcessoVeterinarioDto>> ResgatarConviteAsync(
        Guid veterinarioId,
        ResgatarConviteAcessoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revoga imediatamente uma permissão de acesso de veterinário previamente concedida pelo proprietário.
    /// </summary>
    /// <param name="acessoId">Identificador único da permissão de acesso.</param>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha tipada.</returns>
    Task<Result> RevogarAcessoAsync(
        Guid acessoId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista todas as permissões de acesso (ativas e revogadas) registradas para um animal do proprietário.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AcessoVeterinarioDto"/>.</returns>
    Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> ListarAcessosPorAnimalAsync(
        Guid animalId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista todos os animais ativos para os quais o médico veterinário possui permissão de acesso vigente.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="PacienteAutorizadoDto"/>.</returns>
    Task<Result<IReadOnlyList<PacienteAutorizadoDto>>> ListarMeusPacientesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os animais ativos autorizados para o médico veterinário agrupados por propriedade/proprietário,
    /// com contadores de animais, pendências sanitárias e data do último atendimento clínico.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="PropriedadePacientesDto"/>.</returns>
    Task<Result<IReadOnlyList<PropriedadePacientesDto>>> ListarMeusPacientesPorPropriedadeAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza o nível de permissão (<see cref="NivelPermissaoAcesso"/>) de um acesso ativo.
    /// </summary>
    /// <param name="acessoId">Identificador único do acesso.</param>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="request">Requisição contendo o novo nível de permissão.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> atualizado.</returns>
    Task<Result<AcessoVeterinarioDto>> AtualizarPermissaoAsync(
        Guid acessoId,
        Guid proprietarioId,
        AtualizarPermissaoAcessoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca médicos veterinários ativos por e-mail ou CRMV/UF para concessão direta de acesso.
    /// </summary>
    /// <param name="termo">Termo de busca (e-mail, CRMV ou CRMV/UF).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de médicos veterinários correspondentes.</returns>
    Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
        string termo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Concede acesso diretamente a um médico veterinário selecionado sem necessidade de código temporário.
    /// </summary>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="request">Requisição com animal, veterinário e nível de permissão.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> criado.</returns>
    Task<Result<AcessoVeterinarioDto>> ConcederAcessoDiretoAsync(
        Guid proprietarioId,
        ConcederAcessoDiretoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Abre uma solicitação rápida de acesso de um médico veterinário para aprovação de um proprietário.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário solicitante.</param>
    /// <param name="request">Requisição contendo e-mail ou telefone do proprietário, animal opcional e nível solicitado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a <see cref="SolicitacaoAcessoDto"/> criada.</returns>
    Task<Result<SolicitacaoAcessoDto>> CriarSolicitacaoAsync(
        Guid veterinarioId,
        CriarSolicitacaoAcessoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista todas as solicitações de acesso pendentes recebidas pelo proprietário autenticado.
    /// </summary>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de solicitações pendentes.</returns>
    Task<Result<IReadOnlyList<SolicitacaoAcessoDto>>> ListarSolicitacoesPendentesAsync(
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aprova uma solicitação de acesso pendente, ativando automaticamente as permissões de acesso correspondentes.
    /// </summary>
    /// <param name="solicitacaoId">Identificador único da solicitação.</param>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="request">Seleção de animais (quando aplicável) e nível de permissão aprovado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AcessoVeterinarioDto"/> ativados/atualizados.</returns>
    Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> AprovarSolicitacaoAsync(
        Guid solicitacaoId,
        Guid proprietarioId,
        AprovarSolicitacaoAcessoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recusa uma solicitação de acesso pendente recebida pelo proprietário.
    /// </summary>
    /// <param name="solicitacaoId">Identificador único da solicitação.</param>
    /// <param name="proprietarioId">Identificador único do proprietário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha tipada.</returns>
    Task<Result> RecusarSolicitacaoAsync(
        Guid solicitacaoId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default);
}
