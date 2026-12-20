namespace VetApp.Modules.Identidade.Configuration;

/// <summary>
/// Parâmetros de emissão e validação de tokens JWT injetados no módulo de Identidade a partir do <c>.env</c>.
/// </summary>
/// <param name="SecretKey">Chave simétrica HMAC-SHA256 (mínimo 32 bytes UTF-8).</param>
/// <param name="Issuer">Emissor (<c>iss</c>) do token JWT.</param>
/// <param name="Audience">Audiência (<c>aud</c>) do token JWT.</param>
/// <param name="ExpirationMinutes">Tempo de validade do token em minutos.</param>
public sealed record JwtSettings(
    string SecretKey,
    string Issuer,
    string Audience,
    int ExpirationMinutes);
