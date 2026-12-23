using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Modules.Identidade.Services;

/// <summary>
/// Caso de uso de autenticação, cadastro de perfis e consulta do usuário autenticado no módulo de Identidade.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Registra um novo proprietário, atribui a role <c>Proprietario</c> e cria seu <c>ProprietarioPerfil</c>.
    /// </summary>
    /// <param name="request">Dados de cadastro do proprietário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o token JWT e dados do usuário em caso de sucesso.</returns>
    Task<Result<AuthResponseDto>> RegistrarProprietarioAsync(
        RegistrarProprietarioRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra um novo veterinário, valida a unicidade composta de <c>(CRMV, UF_CRMV)</c>, atribui a role <c>Veterinario</c> e cria seu <c>VeterinarioPerfil</c>.
    /// </summary>
    /// <param name="request">Dados de cadastro do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o token JWT e dados do usuário em caso de sucesso.</returns>
    Task<Result<AuthResponseDto>> RegistrarVeterinarioAsync(
        RegistrarVeterinarioRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Autentica um usuário existente via e-mail e senha, retornando um token JWT válido.
    /// </summary>
    /// <param name="request">Credenciais de acesso.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o token JWT ou erro <see cref="ErrorType.Unauthorized"/>.</returns>
    Task<Result<AuthResponseDto>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o perfil completo do usuário autenticado, incluindo dados de proprietário ou veterinário.
    /// </summary>
    /// <param name="userId">Identificador do usuário extraído do token JWT.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo <see cref="UsuarioMeDto"/>.</returns>
    Task<Result<UsuarioMeDto>> ObterPerfilAtualAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza os dados de recebimento via Pix no perfil do médico veterinário autenticado.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário autenticado.</param>
    /// <param name="request">Chave Pix, nome do beneficiário e cidade opcional.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="VeterinarioPerfilDto"/> atualizado.</returns>
    Task<Result<VeterinarioPerfilDto>> AtualizarDadosPixVeterinarioAsync(
        Guid veterinarioId,
        AtualizarDadosPixVeterinarioRequest request,
        CancellationToken cancellationToken = default);
}
