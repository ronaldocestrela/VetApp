using System.Security.Claims;
using System.Text.Json;

namespace VetApp.Shared.Auth;

/// <summary>
/// Utilitário leve para decodificação do payload de tokens JWT no cliente (Blazor WASM) e verificação de expiração.
/// </summary>
public static class JwtPayloadParser
{
    /// <summary>
    /// Extrai as claims do payload Base64Url de um token JWT e indica se o token ainda está dentro da validade.
    /// </summary>
    /// <param name="jwtToken">Token JWT no formato <c>header.payload.signature</c>.</param>
    /// <param name="utcNow">Instante UTC de referência para validação da claim <c>exp</c>.</param>
    /// <param name="claims">Lista de claims extraídas quando o token é válido e não expirado.</param>
    /// <returns><c>true</c> se o payload foi lido com sucesso e o token não está expirado; caso contrário, <c>false</c>.</returns>
    public static bool TryParseClaims(
        string? jwtToken,
        DateTimeOffset utcNow,
        out IReadOnlyList<Claim> claims)
    {
        claims = [];

        if (string.IsNullOrWhiteSpace(jwtToken))
        {
            return false;
        }

        var parts = jwtToken.Split('.');
        if (parts.Length != 3 || string.IsNullOrWhiteSpace(parts[1]))
        {
            return false;
        }

        try
        {
            var payloadBytes = DecodeBase64Url(parts[1]);
            using var document = JsonDocument.Parse(payloadBytes);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var parsedClaims = new List<Claim>();
            long? expUnixSeconds = null;

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name.Equals("exp", StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind == JsonValueKind.Number &&
                    property.Value.TryGetInt64(out var expValue))
                {
                    expUnixSeconds = expValue;
                }

                // Mapeia o nome curto "role" e "name" para compatibilidade total com ClaimsPrincipal e [Authorize(Roles = ...)].
                var claimType = MapClaimType(property.Name);

                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in property.Value.EnumerateArray())
                    {
                        var itemValue = item.ToString();
                        if (!string.IsNullOrEmpty(itemValue))
                        {
                            parsedClaims.Add(new Claim(claimType, itemValue));
                        }
                    }
                }
                else
                {
                    var stringValue = property.Value.ValueKind == JsonValueKind.String
                        ? property.Value.GetString()
                        : property.Value.ToString();

                    if (!string.IsNullOrEmpty(stringValue))
                    {
                        parsedClaims.Add(new Claim(claimType, stringValue));

                        // Preserva também o nome curto original (ex.: "role", "name", "sub") para consultas diretas.
                        if (!string.Equals(claimType, property.Name, StringComparison.Ordinal))
                        {
                            parsedClaims.Add(new Claim(property.Name, stringValue));
                        }
                    }
                }
            }

            // Se houver claim "exp", garante que o token ainda não expirou.
            if (expUnixSeconds.HasValue && DateTimeOffset.FromUnixTimeSeconds(expUnixSeconds.Value) <= utcNow)
            {
                return false;
            }

            claims = parsedClaims;
            return parsedClaims.Count > 0;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string MapClaimType(string claimName) =>
        claimName switch
        {
            "role" => ClaimTypes.Role,
            "name" => ClaimTypes.Name,
            "email" => ClaimTypes.Email,
            "sub" => ClaimTypes.NameIdentifier,
            _ => claimName
        };

    private static byte[] DecodeBase64Url(string input)
    {
        var base64 = input.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2:
                base64 += "==";
                break;
            case 3:
                base64 += "=";
                break;
            case 1:
                throw new FormatException("Payload Base64Url inválido.");
        }

        return Convert.FromBase64String(base64);
    }
}
