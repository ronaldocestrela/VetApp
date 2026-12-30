using System.Globalization;
using System.Text;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Financeiro;

/// <summary>
/// Gerador nativo de payload Pix Estático no padrão BR Code (EMVCo MPM — Banco Central do Brasil)
/// com cálculo oficial de CRC-16/CCITT-FALSE (<c>0x1021</c>), utilizável no backend (PDF) e offline no Blazor WASM.
/// </summary>
public static class PixPayloadGenerator
{
    private const string GuiPix = "br.gov.bcb.pix";
    private const string MoedaBrl = "986";
    private const string PaisBrasil = "BR";
    private const string CidadePadrao = "BRASIL";
    private const string TxIdPadrao = "***";

    /// <summary>
    /// Gera o payload BR Code ("Pix Copia e Cola") para uma cobrança estática.
    /// </summary>
    /// <param name="chavePix">Chave Pix do beneficiário (obrigatória, máximo 150 caracteres).</param>
    /// <param name="nomeBeneficiario">Nome do beneficiário (obrigatório; sanitizado para até 25 caracteres ASCII conforme EMVCo).</param>
    /// <param name="cidadeBeneficiario">Cidade do beneficiário (opcional; fallback <c>BRASIL</c>, até 15 caracteres ASCII).</param>
    /// <param name="valor">Valor opcional da cobrança em reais (quando informado, deve ser maior ou igual a zero).</param>
    /// <param name="txId">Identificador opcional da transação (alfanumérico até 25 caracteres; padrão <c>***</c>).</param>
    /// <returns><see cref="Result{T}"/> contendo o payload Pix completo com CRC-16 ou erro de validação.</returns>
    public static Result<string> GerarPayload(
        string? chavePix,
        string? nomeBeneficiario,
        string? cidadeBeneficiario = null,
        decimal? valor = null,
        string? txId = null)
    {
        if (string.IsNullOrWhiteSpace(chavePix))
        {
            return Result.Failure<string>(
                Error.Validation("Pix.ChaveObrigatoria", "A chave Pix do veterinário é obrigatória para gerar o pagamento."));
        }

        var chaveLimpa = chavePix.Trim();
        if (chaveLimpa.Length > 150)
        {
            return Result.Failure<string>(
                Error.Validation("Pix.ChaveMuitoLonga", "A chave Pix deve ter no máximo 150 caracteres."));
        }

        if (valor.HasValue && valor.Value < 0m)
        {
            return Result.Failure<string>(
                Error.Validation("Pix.ValorNegativo", "O valor do pagamento Pix não pode ser negativo."));
        }

        var nomeSanitizado = SanitizarAscii(nomeBeneficiario, 25);
        if (string.IsNullOrWhiteSpace(nomeSanitizado))
        {
            nomeSanitizado = "VETPORTE";
        }

        var cidadeSanitizada = SanitizarAscii(cidadeBeneficiario, 15);
        if (string.IsNullOrWhiteSpace(cidadeSanitizada))
        {
            cidadeSanitizada = CidadePadrao;
        }

        var txIdSanitizado = SanitizarTxId(txId);

        // Campo 26: Merchant Account Information (GUI BCB + Chave Pix)
        var merchantAccount = FormatarCampo("00", GuiPix) + FormatarCampo("01", chaveLimpa);

        var sb = new StringBuilder(220);
        sb.Append(FormatarCampo("00", "01")); // Payload Format Indicator
        sb.Append(FormatarCampo("26", merchantAccount)); // Merchant Account Info
        sb.Append(FormatarCampo("52", "0000")); // Merchant Category Code
        sb.Append(FormatarCampo("53", MoedaBrl)); // Transaction Currency (BRL)

        if (valor.HasValue && valor.Value > 0m)
        {
            var valorTexto = valor.Value.ToString("0.00", CultureInfo.InvariantCulture);
            sb.Append(FormatarCampo("54", valorTexto));
        }

        sb.Append(FormatarCampo("58", PaisBrasil));
        sb.Append(FormatarCampo("59", nomeSanitizado));
        sb.Append(FormatarCampo("60", cidadeSanitizada));

        // Campo 62: Additional Data Field Template (subcampo 05 = txid)
        var additionalData = FormatarCampo("05", txIdSanitizado);
        sb.Append(FormatarCampo("62", additionalData));

        // Campo 63: CRC-16/CCITT-FALSE
        sb.Append("6304");
        var crc = CalcularCrc16Ccitt(sb.ToString());
        sb.Append(crc);

        return Result.Success(sb.ToString());
    }

    /// <summary>
    /// Calcula o checksum CRC-16/CCITT-FALSE (polinômio <c>0x1021</c>, valor inicial <c>0xFFFF</c>) em hexadecimal maiúsculo (4 dígitos).
    /// </summary>
    /// <param name="texto">Texto ASCII/UTF-8 incluindo o prefixo <c>6304</c>.</param>
    /// <returns>String hexadecimal de 4 caracteres representando o CRC-16.</returns>
    public static string CalcularCrc16Ccitt(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);

        ushort crc = 0xFFFF;
        var bytes = Encoding.UTF8.GetBytes(texto);

        foreach (var b in bytes)
        {
            crc ^= (ushort)(b << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                if ((crc & 0x8000) != 0)
                {
                    crc = (ushort)((crc << 1) ^ 0x1021);
                }
                else
                {
                    crc <<= 1;
                }
            }
        }

        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }

    private static string FormatarCampo(string id, string valor) =>
        $"{id}{valor.Length:00}{valor}";

    private static string SanitizarAscii(string? texto, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var normalized = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '.')
            {
                sb.Append(char.ToUpperInvariant(c));
            }
        }

        var limpo = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return limpo.Length <= maxLength ? limpo : limpo[..maxLength].TrimEnd();
    }

    private static string SanitizarTxId(string? txId)
    {
        if (string.IsNullOrWhiteSpace(txId))
        {
            return TxIdPadrao;
        }

        var sb = new StringBuilder(25);
        foreach (var c in txId.Trim())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                sb.Append(c);
                if (sb.Length == 25)
                {
                    break;
                }
            }
        }

        return sb.Length > 0 ? sb.ToString() : TxIdPadrao;
    }
}
