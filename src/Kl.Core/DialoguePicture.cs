using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Kl.Core;

public sealed class DialoguePicture
{
    public string Name { get; }
    public byte[] Bytes { get; }
    public string Hash { get; }
    private DialoguePicture(string name, byte[] bytes)
    {
        Name = name;
        Bytes = bytes;
        Hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    public static DialoguePicture Read(string file) => Read(file, false);
    internal static DialoguePicture Read(string file, bool preview) => Decode(file, Load(file), preview);

    internal static byte[] Load(string file)
    {
        if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("PNG 파일을 선택하세요.");
        ContentUnit.RejectLink(file);
        using var input = File.OpenRead(file);
        if (input.Length > 8388608) throw new InvalidDataException("8 MB 이하의 PNG를 선택하세요.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    internal static DialoguePicture Decode(string file, byte[] bytes, bool preview = false)
    {
        Validate(bytes, preview);
        return new(Path.GetFileName(file), bytes);
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int j = 0; j < 8; j++) c = (c >> 1) ^ ((c & 1) == 0 ? 0 : 0xedb88320u);
        return c;
    }).ToArray();

    // 압축을 풀기 전에 픽셀 수와 청크 길이를 제한하고 끝 행까지 검사한다.
    private static void Validate(ReadOnlySpan<byte> png, bool preview)
    {
        static uint Number(ReadOnlySpan<byte> s) => BinaryPrimitives.ReadUInt32BigEndian(s);
        static InvalidDataException Bad() => new("손상되었거나 지원하지 않는 PNG입니다.");
        if (png.Length < 8 || !png[..8].SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})) throw Bad();
        png = png[8..];
        int stride = 0, rows = 0;
        bool ended = false, afterData = false, indexed = false, palette = false;
        using var compressed = new MemoryStream();
        while (png.Length >= 12)
        {
            int n = (int)Number(png);
            if (n < 0 || n > png.Length - 12) throw Bad();
            uint crc = uint.MaxValue;
            foreach (byte b in png.Slice(4, n + 4)) crc = CrcTable[(crc ^ b) & 255] ^ (crc >> 8);
            if (~crc != Number(png[(8 + n)..])) throw Bad();
            var kind = png.Slice(4, 4);
            var data = png.Slice(8, n);
            png = png[(n + 12)..];
            if (stride == 0)
            {
                if (!kind.SequenceEqual("IHDR"u8) || n != 13) throw Bad();
                int width = (int)Number(data);
                rows = (int)Number(data[4..]);
                indexed = preview && data[9] == 3;
                if (width is < 1 or > 4096 || rows is < 1 or > 2048 || data[8] != 8 ||
                    !indexed && data[9] is not (2 or 6) || (data[10] | data[11] | data[12]) != 0)
                    throw new InvalidDataException("4096×2048 이하의 8비트 RGB 또는 RGBA PNG가 필요합니다. 인터레이스를 꺼 주세요.");
                stride = 1 + width * (indexed ? 1 : data[9] == 2 ? 3 : 4);
            }
            else if (kind.SequenceEqual("IDAT"u8))
            {
                if (afterData) throw Bad();
                compressed.Write(data);
            }
            else if (kind.SequenceEqual("IEND"u8))
            {
                ended = n == 0 && png.IsEmpty;
                break;
            }
            else
            {
                afterData |= compressed.Length != 0;
                if (kind.SequenceEqual("PLTE"u8))
                {
                    if (palette || afterData || n is < 3 or > 768 || n % 3 != 0) throw Bad();
                    palette = true;
                }
                else if (kind.SequenceEqual("acTL"u8) || kind[0] < 97) throw Bad();
            }
        }
        if (!ended || indexed && !palette || compressed.Length < 6) throw Bad();
        compressed.Position = 0;
        using var z = new ZLibStream(compressed, CompressionMode.Decompress);
        var line = new byte[stride];
        uint a = 1, bsum = 0;
        for (int i = 0; i < rows; ++i)
        {
            z.ReadExactly(line);
            if (line[0] > 4) throw Bad();
            foreach (byte value in line) { a = (a + value) % 65521; bsum = (bsum + a) % 65521; }
        }
        if (z.ReadByte() != -1 || Number(compressed.GetBuffer().AsSpan((int)compressed.Length - 4)) != (bsum << 16 | a))
            throw Bad();
    }
}
