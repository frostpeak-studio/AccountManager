using System.Text;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public static class QrCodeGenerator
{

    private static readonly (int TotalDataCodewords, int EcPerBlock, int Group1Blocks, int Group1Data, int Group2Blocks, int Group2Data)[] VersionSpecs =
    [
        (0, 0, 0, 0, 0, 0),
        (19, 7, 1, 19, 0, 0),
        (34, 10, 1, 34, 0, 0),
        (55, 15, 1, 55, 0, 0),
        (80, 20, 1, 80, 0, 0),
        (108, 26, 1, 108, 0, 0),
        (136, 18, 2, 68, 0, 0),
        (156, 20, 2, 78, 0, 0),
        (194, 24, 2, 97, 0, 0),
        (232, 30, 2, 116, 0, 0),
        (274, 18, 2, 68, 2, 69),
    ];

    private static readonly int[][] AlignmentCenters =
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
        [6, 28, 50]
    ];

    public static string RenderSvg(string payload, int quietModules = 4)
    {
        var modules = EncodeMatrix(payload);
        var n = modules.GetLength(0);
        var total = n + quietModules * 2;

        var path = new StringBuilder();
        for (var y = 0; y < n; y++)
        {
            var x = 0;
            while (x < n)
            {
                if (!modules[y, x])
                {
                    x++;
                    continue;
                }

                var startX = x;
                while (x < n && modules[y, x])
                {
                    x++;
                }

                var runLen = x - startX;
                path.Append($"M{startX + quietModules},{y + quietModules}h{runLen}v1h-{runLen}z");
            }
        }

        return $"""<svg viewBox="0 0 {total} {total}" role="img" aria-label="Authenticator QR Code"><rect width="{total}" height="{total}" fill="#ffffff"/><path d="{path}" fill="#000000"/></svg>""";
    }

    public static bool[,] EncodeMatrix(string payload)
    {
        var utf8 = Encoding.UTF8.GetBytes(payload);
        var version = SelectVersion(utf8.Length);
        var spec = VersionSpecs[version];

        var bits = new List<int>(spec.TotalDataCodewords * 8);
        AppendBits(bits, 0b0100, 4);
        AppendBits(bits, utf8.Length, version >= 10 ? 16 : 8);
        foreach (var b in utf8)
        {
            AppendBits(bits, b, 8);
        }

        var capacityBits = spec.TotalDataCodewords * 8;
        var terminatorBits = Math.Min(4, capacityBits - bits.Count);
        AppendBits(bits, 0, terminatorBits);
        while (bits.Count % 8 != 0)
        {
            bits.Add(0);
        }

        var dataBytes = new List<byte>(spec.TotalDataCodewords);
        for (var i = 0; i < bits.Count; i += 8)
        {
            byte val = 0;
            for (var b = 0; b < 8; b++)
            {
                val = (byte)((val << 1) | bits[i + b]);
            }
            dataBytes.Add(val);
        }

        byte[] padBytes = [0xec, 0x11];
        var padIdx = 0;
        while (dataBytes.Count < spec.TotalDataCodewords)
        {
            dataBytes.Add(padBytes[padIdx]);
            padIdx ^= 1;
        }

        var blocks = new List<byte[]>();
        var ecBlocks = new List<byte[]>();
        var offset = 0;

        void AddGroup(int count, int len)
        {
            for (var i = 0; i < count; i++)
            {
                var blk = dataBytes.GetRange(offset, len).ToArray();
                offset += len;
                blocks.Add(blk);
                ecBlocks.Add(ComputeReedSolomon(blk, spec.EcPerBlock));
            }
        }

        AddGroup(spec.Group1Blocks, spec.Group1Data);
        AddGroup(spec.Group2Blocks, spec.Group2Data);

        var finalStream = new List<byte>();
        var maxDataLen = Math.Max(spec.Group1Data, spec.Group2Data);
        for (var col = 0; col < maxDataLen; col++)
        {
            foreach (var blk in blocks)
            {
                if (col < blk.Length)
                {
                    finalStream.Add(blk[col]);
                }
            }
        }

        for (var col = 0; col < spec.EcPerBlock; col++)
        {
            foreach (var ec in ecBlocks)
            {
                finalStream.Add(ec[col]);
            }
        }

        var size = version * 4 + 17;
        var isFunction = new bool[size, size];
        var baseModules = new bool[size, size];

        DrawFinderPattern(baseModules, isFunction, 0, 0);
        DrawFinderPattern(baseModules, isFunction, size - 7, 0);
        DrawFinderPattern(baseModules, isFunction, 0, size - 7);

        for (var i = 8; i < size - 8; i++)
        {
            var dark = i % 2 == 0;
            baseModules[6, i] = dark;
            baseModules[i, 6] = dark;
            isFunction[6, i] = true;
            isFunction[i, 6] = true;
        }

        var centers = AlignmentCenters[version];
        foreach (var cy in centers)
        {
            foreach (var cx in centers)
            {
                if ((cx == 6 && cy == 6) ||
                    (cx == 6 && cy == size - 7) ||
                    (cx == size - 7 && cy == 6))
                {
                    continue;
                }
                DrawAlignmentPattern(baseModules, isFunction, cx, cy);
            }
        }

        baseModules[size - 8, 8] = true;
        isFunction[size - 8, 8] = true;
        ReserveFormatModules(isFunction, size);
        if (version >= 7)
        {
            DrawVersionInfo(baseModules, isFunction, version, size);
        }

        PlaceCodewords(baseModules, isFunction, finalStream, size);

        bool[,]? bestMatrix = null;
        var bestPenalty = int.MaxValue;

        for (var mask = 0; mask < 8; mask++)
        {
            var candidate = (bool[,])baseModules.Clone();
            ApplyMask(candidate, isFunction, mask, size);
            DrawFormatInfo(candidate, mask, size);
            var penalty = EvaluatePenalty(candidate, size);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMatrix = candidate;
            }
        }

        return bestMatrix!;
    }

    private static int SelectVersion(int byteLength)
    {
        for (var v = 1; v < VersionSpecs.Length; v++)
        {
            var headerBits = 4 + (v >= 10 ? 16 : 8);
            var availableBytes = (VersionSpecs[v].TotalDataCodewords * 8 - headerBits) / 8;
            if (byteLength <= availableBytes)
            {
                return v;
            }
        }

        throw new InvalidOperationException("QR payload exceeds supported length.");
    }

    private static void AppendBits(List<int> bits, int value, int bitCount)
    {
        for (var i = bitCount - 1; i >= 0; i--)
        {
            bits.Add((value >> i) & 1);
        }
    }

    private static byte[] ComputeReedSolomon(byte[] data, int ecCount)
    {
        var generator = BuildRsGenerator(ecCount);
        var rem = new byte[ecCount];

        foreach (var b in data)
        {
            var factor = (byte)(b ^ rem[0]);
            Buffer.BlockCopy(rem, 1, rem, 0, ecCount - 1);
            rem[ecCount - 1] = 0;
            for (var i = 0; i < ecCount; i++)
            {
                rem[i] ^= GfMultiply(generator[i], factor);
            }
        }

        return rem;
    }

    private static byte[] BuildRsGenerator(int ecCount)
    {
        var poly = new byte[ecCount];
        poly[ecCount - 1] = 1;
        byte root = 1;
        for (var i = 0; i < ecCount; i++)
        {
            for (var j = 0; j < ecCount; j++)
            {
                poly[j] = GfMultiply(poly[j], root);
                if (j + 1 < ecCount)
                {
                    poly[j] ^= poly[j + 1];
                }
            }
            root = GfMultiply(root, 0x02);
        }

        return poly;
    }

    private static byte GfMultiply(byte x, byte y)
    {
        int z = 0;
        for (var i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11d);
            z ^= ((y >> i) & 1) * x;
        }
        return (byte)z;
    }

    private static void DrawFinderPattern(bool[,] modules, bool[,] isFunction, int x0, int y0)
    {
        for (var dy = -1; dy <= 7; dy++)
        {
            for (var dx = -1; dx <= 7; dx++)
            {
                var x = x0 + dx;
                var y = y0 + dy;
                if (x < 0 || y < 0 || x >= modules.GetLength(0) || y >= modules.GetLength(0))
                {
                    continue;
                }

                var dark =
                    dx >= 0 && dx <= 6 && dy >= 0 && dy <= 6 &&
                    (dx == 0 || dx == 6 || dy == 0 || dy == 6 || (dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4));
                modules[y, x] = dark;
                isFunction[y, x] = true;
            }
        }
    }

    private static void DrawAlignmentPattern(bool[,] modules, bool[,] isFunction, int cx, int cy)
    {
        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                var dark = Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1;
                modules[cy + dy, cx + dx] = dark;
                isFunction[cy + dy, cx + dx] = true;
            }
        }
    }

    private static void ReserveFormatModules(bool[,] isFunction, int size)
    {
        for (var i = 0; i <= 8; i++)
        {
            if (i != 6)
            {
                isFunction[8, i] = true;
                isFunction[i, 8] = true;
            }
        }
        for (var i = size - 8; i < size; i++)
        {
            isFunction[8, i] = true;
            isFunction[i, 8] = true;
        }
    }

    private static void DrawVersionInfo(bool[,] modules, bool[,] isFunction, int version, int size)
    {
        var rem = version;
        for (var i = 0; i < 12; i++)
        {
            rem = (rem << 1) ^ ((rem >> 11) * 0x1f25);
        }
        var bits = (version << 12) | rem;

        for (var i = 0; i < 18; i++)
        {
            var dark = ((bits >> i) & 1) == 1;
            var a = size - 11 + i % 3;
            var b = i / 3;
            modules[b, a] = dark;
            modules[a, b] = dark;
            isFunction[b, a] = true;
            isFunction[a, b] = true;
        }
    }

    private static void PlaceCodewords(bool[,] modules, bool[,] isFunction, List<byte> stream, int size)
    {
        var bitIndex = 0;
        var totalBits = stream.Count * 8;

        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var vert = 0; vert < size; vert++)
            {
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    var upward = ((right + 1) & 2) == 0;
                    var y = upward ? size - 1 - vert : vert;
                    if (!isFunction[y, x] && bitIndex < totalBits)
                    {
                        var byteVal = stream[bitIndex >> 3];
                        modules[y, x] = ((byteVal >> (7 - (bitIndex & 7))) & 1) == 1;
                        bitIndex++;
                    }
                }
            }
        }
    }

    private static void ApplyMask(bool[,] modules, bool[,] isFunction, int mask, int size)
    {
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (isFunction[y, x])
                {
                    continue;
                }

                var invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    7 => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    _ => false
                };
                if (invert)
                {
                    modules[y, x] = !modules[y, x];
                }
            }
        }
    }

    private static void DrawFormatInfo(bool[,] modules, int mask, int size)
    {

        var data = (0b01 << 3) | mask;
        var rem = data;
        for (var i = 0; i < 10; i++)
        {
            rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        }
        var bits = ((data << 10) | rem) ^ 0x5412;

        bool Bit(int idx) => ((bits >> idx) & 1) == 1;

        for (var x = 0; x <= 5; x++) modules[8, x] = Bit(14 - x);
        modules[8, 7] = Bit(8);
        modules[8, 8] = Bit(7);
        modules[7, 8] = Bit(6);
        for (var y = 0; y <= 5; y++) modules[y, 8] = Bit(y);

        for (var i = 0; i < 7; i++) modules[size - 1 - i, 8] = Bit(14 - i);
        for (var i = 0; i < 8; i++) modules[8, size - 8 + i] = Bit(7 - i);
    }

    private static int EvaluatePenalty(bool[,] modules, int size)
    {
        var penalty = 0;

        for (var y = 0; y < size; y++)
        {
            var runColor = modules[y, 0];
            var runLen = 1;
            for (var x = 1; x < size; x++)
            {
                if (modules[y, x] == runColor)
                {
                    runLen++;
                }
                else
                {
                    if (runLen >= 5) penalty += 3 + (runLen - 5);
                    runColor = modules[y, x];
                    runLen = 1;
                }
            }
            if (runLen >= 5) penalty += 3 + (runLen - 5);
        }

        for (var x = 0; x < size; x++)
        {
            var runColor = modules[0, x];
            var runLen = 1;
            for (var y = 1; y < size; y++)
            {
                if (modules[y, x] == runColor)
                {
                    runLen++;
                }
                else
                {
                    if (runLen >= 5) penalty += 3 + (runLen - 5);
                    runColor = modules[y, x];
                    runLen = 1;
                }
            }
            if (runLen >= 5) penalty += 3 + (runLen - 5);
        }

        for (var y = 0; y < size - 1; y++)
        {
            for (var x = 0; x < size - 1; x++)
            {
                var c = modules[y, x];
                if (modules[y, x + 1] == c && modules[y + 1, x] == c && modules[y + 1, x + 1] == c)
                {
                    penalty += 3;
                }
            }
        }

        return penalty;
    }
}
