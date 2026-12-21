using System.Globalization;
using System.Text;

namespace VetApp.Shared.Contracts.AtendimentoClinico;

/// <summary>
/// Utilitário para gerar nomes de arquivo amigáveis e seguros para exportação de fichas clínicas em PDF.
/// </summary>
public static class PdfArquivoHelper
{
    /// <summary>
    /// Gera o nome de arquivo padronizado no formato <c>atendimento-{nomeAnimal}-{yyyyMMdd}.pdf</c>.
    /// </summary>
    /// <param name="nomeAnimal">Nome do animal atendido.</param>
    /// <param name="dataAtendimentoUtc">Data/hora UTC do atendimento clínico.</param>
    /// <returns>Nome de arquivo seguro contendo apenas caracteres ASCII alfanuméricos minúsculos e hífens.</returns>
    public static string GerarNomeArquivo(string? nomeAnimal, DateTime dataAtendimentoUtc)
    {
        var slug = GerarSlug(nomeAnimal);
        var dataFormatada = dataAtendimentoUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return $"atendimento-{slug}-{dataFormatada}.pdf";
    }

    /// <summary>
    /// Converte um texto arbitrário em um slug ASCII minúsculo seguro para nomes de arquivo.
    /// </summary>
    /// <param name="valor">Texto de entrada.</param>
    /// <returns>Slug normalizado ou <c>"animal"</c> quando o valor de entrada não contém caracteres válidos.</returns>
    public static string GerarSlug(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return "animal";
        }

        var normalizado = valor.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalizado.Length);
        var ultimoFoiHifen = false;

        foreach (var ch in normalizado)
        {
            var categoria = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (categoria == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
                ultimoFoiHifen = false;
            }
            else if ((char.IsWhiteSpace(ch) || ch is '-' or '_' or '/' or '.') && sb.Length > 0 && !ultimoFoiHifen)
            {
                sb.Append('-');
                ultimoFoiHifen = true;
            }
        }

        var resultado = sb.ToString().Trim('-');
        return string.IsNullOrEmpty(resultado) ? "animal" : resultado;
    }
}
