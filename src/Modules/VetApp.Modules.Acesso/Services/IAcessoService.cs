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
}
