using System.Text;
using VetApp.Shared.Results;

namespace VetApp.Shared.QrCode;

/// <summary>
/// Gerador nativo em C# de códigos QR (ISO/IEC 18004, modo Byte, correção de erro Nível M, versões 1 a 12)
/// em formato SVG, sem dependências externas e compatível com execução 100% offline no Blazor WebAssembly.
/// </summary>
public static class QrCodeSvgGenerator
{
    private const int QuietZone = 4;

    // Capacidade de codewords de dados (Nível M) para versões 1..12: (totalDataCodewords, ecCodewordsPerBlock, numBlocks)
    private static readonly (int DataCodewords, int EcPerBlock, int NumBlocks)[] VersionSpecs =
    [
        (0, 0, 0),       // índice 0 não usado
        (16, 10, 1),     // v1 (21x21) — até 14 bytes
        (28, 16, 1),     // v2 (25x25) — até 26 bytes
        (44, 26, 1),     // v3 (29x29) — até 42 bytes
        (64, 18, 2),     // v4 (33x33) — até 62 bytes
        (86, 24, 2),     // v5 (37x37) — até 84 bytes
        (108, 16, 4),    // v6 (41x41) — até 106 bytes
        (124, 18, 4),    // v7 (45x45) — até 122 bytes
        (154, 22, 4),    // v8 (49x49) — até 152 bytes
        (182, 22, 5),    // v9 (53x53) — até 180 bytes
        (216, 26, 5),    // v10 (57x57) — até 213 bytes (contagem 16 bits)
        (254, 30, 5),    // v11 (61x61) — até 251 bytes (contagem 16 bits)
        (290, 22, 8)     // v12 (65x65) — até 287 bytes (contagem 16 bits)
    ];

    // Coordenadas dos padrões de alinhamento conforme ISO/IEC 18004 para versões 1..12
    private static readonly int[][] AlignmentCoords =
    [
        [],
        [],
        [6, 18],
        [6, 22],
        [6, 26],
        [6, 30],
        [6, 34],
        [6, 22, 38],
        [6, 24, 42],
        [6, 26, 46],
        [6, 28, 50],
        [6, 30, 54],
        [6, 32, 58]
    ];

    // Tabela de logs/antilogs em GF(256) com polinômio primitivo 0x11D
    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];

    static QrCodeSvgGenerator()
    {
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0)
            {
                x ^= 0x11D;
            }
        }

        for (var i = 255; i < 512; i++)
        {
            GfExp[i] = GfExp[i - 255];
        }
    }

    /// <summary>
    /// Gera a matriz booleana de módulos de um QR Code para o texto informado.
    /// </summary>
    /// <param name="texto">Conteúdo textual UTF-8 a ser codificado (até 106 bytes).</param>
    /// <returns><see cref="Result{T}"/> com a matriz quadrada de módulos escuros ou erro de validação.</returns>
    public static Result<bool[,]> GerarMatriz(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Result.Failure<bool[,]>(
                Error.Validation("QrCode.TextoObrigatorio", "Informe um conteúdo válido para gerar o QR Code."));
        }

        var payload = Encoding.UTF8.GetBytes(texto.Trim());
        var version = EscolherVersao(payload.Length);
        if (version == 0)
        {
            return Result.Failure<bool[,]>(
                Error.Validation("QrCode.TextoMuitoLongo", "O conteúdo informado excede o limite suportado para o QR Code (287 bytes)."));
        }

        var codewords = ConstruirCodewords(payload, version);
        var size = 17 + (version * 4);
        var modules = new bool[size, size];
        var isFunction = new bool[size, size];

        DesenharPadroesFuncao(modules, isFunction, version, size);
        PreencherDados(modules, isFunction, codewords, size);

        // Seleciona a máscara (0..7) com menor penalidade visual conforme ISO/IEC 18004.
        var melhorMascara = 0;
        var menorPenalidade = int.MaxValue;
        bool[,]? melhorMatriz = null;

        for (var mask = 0; mask < 8; mask++)
        {
            var candidata = (bool[,])modules.Clone();
            AplicarMascara(candidata, isFunction, mask, size);
            EscreverInformacaoFormato(candidata, mask, size);

            var penalidade = CalcularPenalidade(candidata, size);
            if (penalidade < menorPenalidade)
            {
                menorPenalidade = penalidade;
                melhorMascara = mask;
                melhorMatriz = candidata;
            }
        }

        _ = melhorMascara;
        return Result.Success(melhorMatriz!);
    }

    /// <summary>
    /// Gera uma string SVG autocontida representando o QR Code para o conteúdo informado.
    /// </summary>
    /// <param name="texto">Conteúdo textual UTF-8 a ser codificado.</param>
    /// <param name="corEscura">Cor hexadecimal/CSS dos módulos escuros (padrão: <c>#111827</c>).</param>
    /// <param name="corFundo">Cor hexadecimal/CSS do fundo (padrão: <c>#FFFFFF</c>).</param>
    /// <returns><see cref="Result{T}"/> com o markup SVG pronto para renderização.</returns>
    public static Result<string> GerarSvg(string? texto, string corEscura = "#111827", string corFundo = "#FFFFFF")
    {
        var matrizResult = GerarMatriz(texto);
        if (matrizResult.IsFailure)
        {
            return Result.Failure<string>(matrizResult.Error);
        }

        var matriz = matrizResult.Value;
        var size = matriz.GetLength(0);
        var viewBoxSize = size + (QuietZone * 2);

        var path = new StringBuilder(size * size * 4);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (matriz[y, x])
                {
                    path.Append('M')
                        .Append(x + QuietZone)
                        .Append(',')
                        .Append(y + QuietZone)
                        .Append("h1v1h-1z");
                }
            }
        }

        var svg = new StringBuilder(path.Length + 256);
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ")
            .Append(viewBoxSize).Append(' ').Append(viewBoxSize)
            .Append("\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"QR Code\">")
            .Append("<rect width=\"100%\" height=\"100%\" fill=\"").Append(corFundo).Append("\"/>")
            .Append("<path fill=\"").Append(corEscura).Append("\" d=\"").Append(path).Append("\"/>")
            .Append("</svg>");

        return Result.Success(svg.ToString());
    }

    private static int EscolherVersao(int byteLength)
    {
        // Modo Byte (4 bits) + contagem (8 bits para v1..v9; 16 bits para v10..v12) + payload*8 bits <= dataCodewords*8
        for (var v = 1; v < VersionSpecs.Length; v++)
        {
            var overheadBytes = v <= 9 ? 2 : 3;
            var maxBytes = VersionSpecs[v].DataCodewords - overheadBytes;
            if (byteLength <= maxBytes)
            {
                return v;
            }
        }

        return 0;
    }

    private static byte[] ConstruirCodewords(byte[] payload, int version)
    {
        var (dataCodewords, ecPerBlock, numBlocks) = VersionSpecs[version];

        // 1. Fluxo de bits: indicador modo Byte (0100), comprimento (8 ou 16 bits), bytes do payload, terminador (até 4 zeros)
        var bits = new List<bool>(dataCodewords * 8);
        AdicionarBits(bits, 0b0100, 4);
        AdicionarBits(bits, payload.Length, version <= 9 ? 8 : 16);
        foreach (var b in payload)
        {
            AdicionarBits(bits, b, 8);
        }

        var maxBits = dataCodewords * 8;
        var terminatorLen = Math.Min(4, maxBits - bits.Count);
        for (var i = 0; i < terminatorLen; i++)
        {
            bits.Add(false);
        }

        while (bits.Count % 8 != 0)
        {
            bits.Add(false);
        }

        var data = new byte[dataCodewords];
        var byteIdx = 0;
        for (var i = 0; i < bits.Count; i += 8)
        {
            byte val = 0;
            for (var j = 0; j < 8; j++)
            {
                val = (byte)((val << 1) | (bits[i + j] ? 1 : 0));
            }

            data[byteIdx++] = val;
        }

        // Pad bytes alternados 0xEC e 0x11
        byte[] padBytes = [0xEC, 0x11];
        var padIdx = 0;
        while (byteIdx < dataCodewords)
        {
            data[byteIdx++] = padBytes[padIdx];
            padIdx ^= 1;
        }

        // 2. Divisão em blocos e cálculo de Reed-Solomon
        var generator = ConstruirPolinomioGerador(ecPerBlock);
        var baseBlockSize = dataCodewords / numBlocks;
        var extraBlocks = dataCodewords % numBlocks;

        var dataBlocks = new byte[numBlocks][];
        var ecBlocks = new byte[numBlocks][];
        var offset = 0;

        for (var b = 0; b < numBlocks; b++)
        {
            var blockLen = baseBlockSize + (b >= numBlocks - extraBlocks ? 1 : 0);
            var block = new byte[blockLen];
            Array.Copy(data, offset, block, 0, blockLen);
            offset += blockLen;

            dataBlocks[b] = block;
            ecBlocks[b] = CalcularReedSolomon(block, generator);
        }

        // 3. Intercalação (interleaving) de dados e EC
        var result = new List<byte>(dataCodewords + (numBlocks * ecPerBlock));
        var maxDataLen = dataBlocks.Max(x => x.Length);
        for (var i = 0; i < maxDataLen; i++)
        {
            for (var b = 0; b < numBlocks; b++)
            {
                if (i < dataBlocks[b].Length)
                {
                    result.Add(dataBlocks[b][i]);
                }
            }
        }

        for (var i = 0; i < ecPerBlock; i++)
        {
            for (var b = 0; b < numBlocks; b++)
            {
                result.Add(ecBlocks[b][i]);
            }
        }

        return [.. result];
    }

    private static void AdicionarBits(List<bool> bits, int value, int count)
    {
        for (var i = count - 1; i >= 0; i--)
        {
            bits.Add(((value >> i) & 1) != 0);
        }
    }

    private static byte[] ConstruirPolinomioGerador(int degree)
    {
        var poly = new byte[degree];
        poly[degree - 1] = 1;
        var root = 1;

        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                poly[j] = GfMul(poly[j], (byte)root);
                if (j + 1 < degree)
                {
                    poly[j] ^= poly[j + 1];
                }
            }

            root = GfMul((byte)root, 2);
        }

        return poly;
    }

    private static byte[] CalcularReedSolomon(byte[] data, byte[] generator)
    {
        var ec = new byte[generator.Length];
        foreach (var b in data)
        {
            var factor = (byte)(b ^ ec[0]);
            Array.Copy(ec, 1, ec, 0, ec.Length - 1);
            ec[^1] = 0;

            for (var i = 0; i < generator.Length; i++)
            {
                ec[i] ^= GfMul(generator[i], factor);
            }
        }

        return ec;
    }

    private static byte GfMul(byte a, byte b) =>
        a == 0 || b == 0 ? (byte)0 : GfExp[GfLog[a] + GfLog[b]];

    private static void DesenharPadroesFuncao(bool[,] modules, bool[,] isFunction, int version, int size)
    {
        // Timing patterns
        for (var i = 0; i < size; i++)
        {
            DefinirFuncao(modules, isFunction, 6, i, i % 2 == 0);
            DefinirFuncao(modules, isFunction, i, 6, i % 2 == 0);
        }

        // Finder patterns + separadores nos 3 cantos
        DesenharFinder(modules, isFunction, 3, 3, size);
        DesenharFinder(modules, isFunction, size - 4, 3, size);
        DesenharFinder(modules, isFunction, 3, size - 4, size);

        // Alignment patterns (versões 2..12 conforme produto cartesiano de AlignmentCoords)
        if (version >= 2)
        {
            var coords = AlignmentCoords[version];
            var lastCoord = coords[^1];
            foreach (var cy in coords)
            {
                foreach (var cx in coords)
                {
                    // Ignora os 3 cantos já ocupados pelos Finder Patterns.
                    if ((cx == 6 && cy == 6) || (cx == 6 && cy == lastCoord) || (cx == lastCoord && cy == 6))
                    {
                        continue;
                    }

                    for (var dy = -2; dy <= 2; dy++)
                    {
                        for (var dx = -2; dx <= 2; dx++)
                        {
                            var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                            DefinirFuncao(modules, isFunction, cx + dx, cy + dy, dist != 1);
                        }
                    }
                }
            }
        }

        // Version Information (18 bits com Golay(18,6) obrigatório para versões >= 7)
        if (version >= 7)
        {
            var rem = version;
            for (var i = 0; i < 12; i++)
            {
                rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            }

            var versionBits = (version << 12) | rem;
            for (var i = 0; i < 6; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    var bit = ((versionBits >> ((i * 3) + j)) & 1) != 0;
                    DefinirFuncao(modules, isFunction, i, size - 11 + j, bit);
                    DefinirFuncao(modules, isFunction, size - 11 + j, i, bit);
                }
            }
        }

        // Reserva área de Format Information (15 bits em duas cópias) + Dark Module
        for (var i = 0; i <= 5; i++)
        {
            DefinirFuncao(modules, isFunction, 8, i, false);
            DefinirFuncao(modules, isFunction, i, 8, false);
        }

        DefinirFuncao(modules, isFunction, 8, 7, false);
        DefinirFuncao(modules, isFunction, 8, 8, false);
        DefinirFuncao(modules, isFunction, 7, 8, false);

        for (var i = 0; i < 8; i++)
        {
            DefinirFuncao(modules, isFunction, size - 1 - i, 8, false);
        }

        for (var i = 0; i < 7; i++)
        {
            DefinirFuncao(modules, isFunction, 8, size - 1 - i, false);
        }

        // Dark module obrigatório em (8, 4*version + 9)
        DefinirFuncao(modules, isFunction, 8, size - 8, true);
    }

    private static void DesenharFinder(bool[,] modules, bool[,] isFunction, int cx, int cy, int size)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                var x = cx + dx;
                var y = cy + dy;
                if (x >= 0 && x < size && y >= 0 && y < size)
                {
                    var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    var escuro = dist is 0 or 1 or 3;
                    DefinirFuncao(modules, isFunction, x, y, escuro);
                }
            }
        }
    }

    private static void DefinirFuncao(bool[,] modules, bool[,] isFunction, int x, int y, bool escuro)
    {
        modules[y, x] = escuro;
        isFunction[y, x] = true;
    }

    private static void PreencherDados(bool[,] modules, bool[,] isFunction, byte[] codewords, int size)
    {
        var bitIndex = 0;
        var totalBits = codewords.Length * 8;

        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var vert = 0; vert < size; vert++)
            {
                var upward = ((right + 1) & 2) == 0;
                var y = upward ? size - 1 - vert : vert;

                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    if (isFunction[y, x])
                    {
                        continue;
                    }

                    var dark = false;
                    if (bitIndex < totalBits)
                    {
                        dark = ((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                        bitIndex++;
                    }

                    modules[y, x] = dark;
                }
            }
        }
    }

    private static void AplicarMascara(bool[,] modules, bool[,] isFunction, int mask, int size)
    {
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (isFunction[y, x])
                {
                    continue;
                }

                var inverter = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => ((y / 2) + (x / 3)) % 2 == 0,
                    5 => ((x * y) % 2) + ((x * y) % 3) == 0,
                    6 => (((x * y) % 2) + ((x * y) % 3)) % 2 == 0,
                    7 => (((x + y) % 2) + ((x * y) % 3)) % 2 == 0,
                    _ => false
                };

                if (inverter)
                {
                    modules[y, x] = !modules[y, x];
                }
            }
        }
    }

    private static void EscreverInformacaoFormato(bool[,] modules, int mask, int size)
    {
        // Nível M = 00 em bits de formato (EC level M = 0b00)
        var data = (0b00 << 3) | mask;
        var rem = data;
        for (var i = 0; i < 10; i++)
        {
            rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        }

        var bits = ((data << 10) | rem) ^ 0x5412;

        // Cópia 1 (ao redor do finder superior esquerdo)
        for (var i = 0; i <= 5; i++)
        {
            modules[i, 8] = ((bits >> i) & 1) != 0;
        }

        modules[7, 8] = ((bits >> 6) & 1) != 0;
        modules[8, 8] = ((bits >> 7) & 1) != 0;
        modules[8, 7] = ((bits >> 8) & 1) != 0;

        for (var i = 9; i < 15; i++)
        {
            modules[8, 14 - i] = ((bits >> i) & 1) != 0;
        }

        // Cópia 2 (inferior esquerdo e superior direito)
        for (var i = 0; i < 8; i++)
        {
            modules[8, size - 1 - i] = ((bits >> i) & 1) != 0;
        }

        for (var i = 8; i < 15; i++)
        {
            modules[size - 15 + i, 8] = ((bits >> i) & 1) != 0;
        }
    }

    private static int CalcularPenalidade(bool[,] modules, int size)
    {
        var penalty = 0;

        // Regra 1: sequências horizontais e verticais >= 5
        for (var y = 0; y < size; y++)
        {
            var runLen = 1;
            for (var x = 1; x < size; x++)
            {
                if (modules[y, x] == modules[y, x - 1])
                {
                    runLen++;
                    if (runLen == 5)
                    {
                        penalty += 3;
                    }
                    else if (runLen > 5)
                    {
                        penalty += 1;
                    }
                }
                else
                {
                    runLen = 1;
                }
            }
        }

        for (var x = 0; x < size; x++)
        {
            var runLen = 1;
            for (var y = 1; y < size; y++)
            {
                if (modules[y, x] == modules[y - 1, x])
                {
                    runLen++;
                    if (runLen == 5)
                    {
                        penalty += 3;
                    }
                    else if (runLen > 5)
                    {
                        penalty += 1;
                    }
                }
                else
                {
                    runLen = 1;
                }
            }
        }

        // Regra 2: blocos 2x2 da mesma cor
        for (var y = 0; y < size - 1; y++)
        {
            for (var x = 0; x < size - 1; x++)
            {
                var c = modules[y, x];
                if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1])
                {
                    penalty += 3;
                }
            }
        }

        return penalty;
    }
}
