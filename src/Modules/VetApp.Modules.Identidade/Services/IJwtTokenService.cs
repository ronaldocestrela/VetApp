using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Modules.Identidade.Services;

/// <summary>
/// Dados do usuário necessários para emissão de um token JWT assinado.
/// </summary>
/// <param name="UserId">Identificador único do usuário (<c>sub</c>).</param>
/// <param name="Email">Endereço de e-mail (<c>email</c>).</param>
/// <param name="NomeCompleto">Nome de exibição (<c>name</c>).</param>
/// <param name="Role">Role principal (<c>role</c>).</param>
/// <param name="Crmv">Número do CRMV quando aplicável ao perfil veterinário (<c>crmv</c>).</param>
/// <param name="StatusPlano">Status efetivo do plano/trial emitido na claim <c>plan_status</c>.</param>
/// <param name="DataFimTrialUtc">Data UTC de término do período de teste emitida na claim <c>trial_ends_at</c>.</param>
public sealed record JwtTokenUserData(
    Guid UserId,
    string Email,
    string NomeCompleto,
    string Role,
    string? Crmv = null,
    StatusPlano StatusPlano = StatusPlano.Trial,
    DateTime? DataFimTrialUtc = null);

/// <summary>
/// Resultado da emissão de um token JWT contendo o token serializado e sua data de expiração UTC.
/// </summary>
/// <param name="AccessToken">Token JWT assinado.</param>
/// <param name="ExpiraEmUtc">Instante UTC em que o token expira.</param>
public sealed record JwtTokenResult(
    string AccessToken,
    DateTimeOffset ExpiraEmUtc);

/// <summary>
/// Serviço responsável por gerar tokens JWT assinados com HMAC-SHA256 para usuários autenticados.
/// </summary>
public interface IJwtTokenService
{
    /// <summary>
    /// Gera um novo token JWT contendo as claims obrigatórias do VetApp.
    /// </summary>
    /// <param name="userData">Dados do usuário autenticado.</param>
    /// <returns>Token JWT assinado e sua data/hora UTC de expiração.</returns>
    JwtTokenResult GerarToken(JwtTokenUserData userData);
}
