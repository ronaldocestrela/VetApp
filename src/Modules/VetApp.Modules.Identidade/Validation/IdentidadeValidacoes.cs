using System.Text.RegularExpressions;

namespace VetApp.Modules.Identidade.Validation;

/// <summary>
/// Regras de validação e normalização de campos específicos do módulo de Identidade (CRMV e UF brasileira).
/// </summary>
public static partial class IdentidadeValidacoes
{
    private static readonly HashSet<string> UfsBrasileiras = new(StringComparer.Ordinal)
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO",
        "MA", "MT", "MS", "MG", "PA", "PB", "PR", "PE", "PI",
        "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    };

    /// <summary>
    /// Normaliza e valida uma sigla de Unidade Federativa (UF) brasileira.
    /// </summary>
    /// <param name="uf">Sigla informada pelo usuário.</param>
    /// <param name="ufNormalizada">Sigla normalizada em letras maiúsculas quando válida.</param>
    /// <returns><c>true</c> se a UF corresponder a um estado brasileiro ou DF; caso contrário, <c>false</c>.</returns>
    public static bool TryNormalizarUf(string? uf, out string ufNormalizada)
    {
        ufNormalizada = string.Empty;
        if (string.IsNullOrWhiteSpace(uf))
        {
            return false;
        }

        var candidata = uf.Trim().ToUpperInvariant();
        if (!UfsBrasileiras.Contains(candidata))
        {
            return false;
        }

        ufNormalizada = candidata;
        return true;
    }

    /// <summary>
    /// Normaliza e valida o formato de um número de registro CRMV (3 a 30 caracteres alfanuméricos, hífen ou barra).
    /// </summary>
    /// <param name="crmv">Número de CRMV informado.</param>
    /// <param name="crmvNormalizado">Número normalizado em maiúsculas sem espaços nas extremidades.</param>
    /// <returns><c>true</c> se o CRMV atender ao formato esperado; caso contrário, <c>false</c>.</returns>
    public static bool TryNormalizarCrmv(string? crmv, out string crmvNormalizado)
    {
        crmvNormalizado = string.Empty;
        if (string.IsNullOrWhiteSpace(crmv))
        {
            return false;
        }

        var candidato = crmv.Trim().ToUpperInvariant();
        if (candidato.Length is < 3 or > 30 || !CrmvRegex().IsMatch(candidato))
        {
            return false;
        }

        // Exige ao menos um dígito para evitar registros puramente textuais inválidos.
        if (!candidato.Any(char.IsDigit))
        {
            return false;
        }

        crmvNormalizado = candidato;
        return true;
    }

    /// <summary>
    /// Normaliza um número de telefone removendo caracteres não numéricos e valida se possui entre 10 e 15 dígitos.
    /// </summary>
    /// <param name="telefone">Telefone informado pelo usuário.</param>
    /// <param name="telefoneNormalizado">Sequência contendo apenas os dígitos do telefone quando válido.</param>
    /// <returns><c>true</c> quando o telefone possuir entre 10 e 15 dígitos; caso contrário, <c>false</c>.</returns>
    public static bool TryNormalizarTelefone(string? telefone, out string telefoneNormalizado)
    {
        telefoneNormalizado = string.Empty;
        if (string.IsNullOrWhiteSpace(telefone))
        {
            return false;
        }

        var digitos = new string(telefone.Where(char.IsDigit).ToArray());
        if (digitos.Length is < 10 or > 15)
        {
            return false;
        }

        telefoneNormalizado = digitos;
        return true;
    }

    [GeneratedRegex("^[A-Z0-9/-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex CrmvRegex();
}
