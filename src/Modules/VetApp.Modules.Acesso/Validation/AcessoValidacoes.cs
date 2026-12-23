using System.Security.Cryptography;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Results;

namespace VetApp.Modules.Acesso.Validation;

/// <summary>
/// Regras de geração e validação de códigos de convite do módulo <c>Acesso</c>.
/// </summary>
public static class AcessoValidacoes
{
    /// <summary>
    /// Tamanho exato do código alfanumérico de convite.
    /// </summary>
    public const int TamanhoCodigoAcesso = 8;

    /// <summary>
    /// Validade padrão em horas para cada convite gerado pelo proprietário.
    /// </summary>
    public const int ValidadeConviteHoras = 24;

    // Alfabeto sem caracteres visualmente ambíguos (0/O e 1/I) para facilitar digitação no campo.
    private const string AlfabetoPermitido = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>
    /// Gera um novo código alfanumérico criptograficamente seguro com 8 caracteres maiúsculos sem ambiguidade visual.
    /// </summary>
    /// <returns>Código de acesso no formato de 8 caracteres maiúsculos.</returns>
    public static string GerarCodigoAcesso()
    {
        return string.Create(TamanhoCodigoAcesso, AlfabetoPermitido, static (span, alfabeto) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = alfabeto[RandomNumberGenerator.GetInt32(alfabeto.Length)];
            }
        });
    }

    /// <summary>
    /// Normaliza e valida o formato de um código de acesso informado pelo médico veterinário.
    /// </summary>
    /// <param name="codigoAcesso">Código informado na requisição.</param>
    /// <returns><see cref="Result{T}"/> com o código normalizado em maiúsculo ou erro de validação.</returns>
    public static Result<string> ValidarENormalizarCodigoAcesso(string? codigoAcesso)
    {
        if (string.IsNullOrWhiteSpace(codigoAcesso))
        {
            return Result.Failure<string>(
                Error.Validation("Acesso.CodigoObrigatorio", "Informe o código de acesso de 8 caracteres."));
        }

        var normalizado = codigoAcesso.Trim().ToUpperInvariant();

        if (normalizado.Length != TamanhoCodigoAcesso)
        {
            return Result.Failure<string>(
                Error.Validation("Acesso.CodigoTamanhoInvalido", "O código de acesso deve conter exatamente 8 caracteres alfanuméricos."));
        }

        foreach (var c in normalizado)
        {
            if (!char.IsAsciiLetterUpper(c) && !char.IsAsciiDigit(c))
            {
                return Result.Failure<string>(
                    Error.Validation("Acesso.CodigoFormatoInvalido", "O código de acesso deve conter apenas letras e números."));
            }
        }

        return Result.Success(normalizado);
    }

    /// <summary>
    /// Valida se o nível de permissão informado corresponde a um valor definido de <see cref="NivelPermissaoAcesso"/>.
    /// </summary>
    /// <param name="nivel">Nível de permissão informado.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro de validação.</returns>
    public static Result ValidarNivelPermissao(NivelPermissaoAcesso nivel)
    {
        if (!Enum.IsDefined(nivel))
        {
            return Result.Failure(
                Error.Validation("Acesso.NivelPermissaoInvalido", "Informe um nível de permissão válido (SomenteLeitura ou EdicaoTotal)."));
        }

        return Result.Success();
    }
}
