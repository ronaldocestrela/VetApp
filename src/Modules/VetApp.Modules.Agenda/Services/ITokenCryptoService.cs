using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Serviço de criptografia autenticada para proteção de tokens OAuth 2.0 em repouso no banco de dados.
/// </summary>
public interface ITokenCryptoService
{
    /// <summary>
    /// Criptografa um segredo em texto plano retornando payload Base64 autenticado.
    /// </summary>
    /// <param name="plainText">Texto plano a criptografar.</param>
    /// <returns><see cref="Result{T}"/> com o ciphertext em Base64 ou erro.</returns>
    Result<string> Protect(string plainText);

    /// <summary>
    /// Descriptografa um payload Base64 autenticado previamente gerado por <see cref="Protect"/>.
    /// </summary>
    /// <param name="cipherTextBase64">Payload criptografado em Base64.</param>
    /// <returns><see cref="Result{T}"/> com o texto plano original ou erro em caso de chave inválida ou adulteração.</returns>
    Result<string> Unprotect(string cipherTextBase64);
}
