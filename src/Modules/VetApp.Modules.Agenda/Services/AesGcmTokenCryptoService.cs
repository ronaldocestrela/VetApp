using System.Security.Cryptography;
using System.Text;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Implementação de <see cref="ITokenCryptoService"/> usando <c>AES-256-GCM</c> com chave derivada via SHA-256
/// a partir de <c>GOOGLE_TOKEN_ENCRYPTION_KEY</c>.
/// </summary>
public sealed class AesGcmTokenCryptoService : ITokenCryptoService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly GoogleCalendarSettings _settings;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AesGcmTokenCryptoService"/>.
    /// </summary>
    /// <param name="settings">Configurações da integração Google Calendar.</param>
    public AesGcmTokenCryptoService(GoogleCalendarSettings settings)
    {
        _settings = settings;
    }

    /// <inheritdoc />
    public Result<string> Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return Result.Failure<string>(Error.Validation(
                "Agenda.TokenVazio",
                "Não é possível criptografar um token vazio."));
        }

        if (string.IsNullOrWhiteSpace(_settings.TokenEncryptionKey))
        {
            return Result.Failure<string>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A chave de criptografia GOOGLE_TOKEN_ENCRYPTION_KEY não está configurada."));
        }

        var key = SHA256.HashData(Encoding.UTF8.GetBytes(_settings.TokenEncryptionKey));
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, combined, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, combined, NonceSize + TagSize, cipherBytes.Length);

        return Result.Success(Convert.ToBase64String(combined));
    }

    /// <inheritdoc />
    public Result<string> Unprotect(string cipherTextBase64)
    {
        if (string.IsNullOrWhiteSpace(cipherTextBase64))
        {
            return Result.Failure<string>(Error.Validation(
                "Agenda.TokenInvalido",
                "Payload criptografado vazio."));
        }

        if (string.IsNullOrWhiteSpace(_settings.TokenEncryptionKey))
        {
            return Result.Failure<string>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A chave de criptografia GOOGLE_TOKEN_ENCRYPTION_KEY não está configurada."));
        }

        try
        {
            var combined = Convert.FromBase64String(cipherTextBase64);
            if (combined.Length <= NonceSize + TagSize)
            {
                return Result.Failure<string>(Error.Validation(
                    "Agenda.TokenAdulterado",
                    "Payload criptografado inválido."));
            }

            var nonce = combined.AsSpan(0, NonceSize);
            var tag = combined.AsSpan(NonceSize, TagSize);
            var cipherBytes = combined.AsSpan(NonceSize + TagSize);
            var plainBytes = new byte[cipherBytes.Length];

            var key = SHA256.HashData(Encoding.UTF8.GetBytes(_settings.TokenEncryptionKey));
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

            return Result.Success(Encoding.UTF8.GetString(plainBytes));
        }
        catch (Exception)
        {
            return Result.Failure<string>(Error.Failure(
                "Agenda.FalhaDescriptografia",
                "Não foi possível descriptografar o token armazenado. Reconecte sua conta Google Calendar."));
        }
    }
}
