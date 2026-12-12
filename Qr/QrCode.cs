using System.Text;

namespace Qr;

public sealed class QrCode
{
    private QrCode(int version, ErrorCorrection level, int? mask, byte[] words)
    {
        Version = version;
        (modules, Mask) = new MatrixBuilder(version, level).Build(words, mask);
    }

    private readonly bool[,] modules;
    public int Version { get; }
    public int Size => 17 + Version * 4;
    public int Mask { get; }
    public bool this[int x, int y] => modules[y, x];

    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    public static QrCode Encode(string text, ErrorCorrection level = ErrorCorrection.M,
        int? version = null, int? mask = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > 7089) throw new ArgumentException("Text exceeds QR capacity.", nameof(text));
        int mode = text.All(char.IsAsciiDigit) ? 1 : text.All(Alphabet.Contains) ? 2 : 4;
        return Create(new UTF8Encoding(false, true).GetBytes(text), mode,
            text.Any(c => c > 127), level, version, mask);
    }

    public static QrCode EncodeBytes(ReadOnlySpan<byte> data, ErrorCorrection level = ErrorCorrection.M,
        int? version = null, int? mask = null) => Create(data, 4, false, level, version, mask);

    private static QrCode Create(ReadOnlySpan<byte> data, int mode, bool utf8,
        ErrorCorrection level, int? version, int? mask)
    {
        if (!Enum.IsDefined(level)) throw new ArgumentOutOfRangeException(nameof(level));
        if (version is < 1 or > 40) throw new ArgumentOutOfRangeException(nameof(version));
        if (mask is < 0 or > 7) throw new ArgumentOutOfRangeException(nameof(mask));

        int n = data.Length;
        long payload = mode switch { 1 => (10L*n+2)/3, 2 => (11L*n+1)/2, _ => 8L*n };
        for (int v = version ?? 1; v <= (version ?? 40); v++)
        {
            int group = v < 10 ? 0 : v < 27 ? 1 : 2;
            int width = mode switch { 1 => 10+2*group, 2 => 9+2*group, _ => v < 10 ? 8 : 16 };
            var layout = new Layout(v, level);
            if (payload + width + 4 + (utf8 ? 12 : 0) > layout.Capacity * 8) continue;

            byte[] buffer = new byte[layout.Capacity];
            int pos = 0;
            void Write(int value, int bits)
            {
                while (bits-- > 0)
                {
                    buffer[pos/8] |= (byte)(((value >> bits) & 1) << (7-pos%8));
                    pos++;
                }
            }

            if (utf8) Write(0x71A, 12); // ECI assignment 26
            Write(mode, 4);
            Write(n, width);
            int chunk = mode == 1 ? 3 : mode == 2 ? 2 : 1;
            for (int i = 0; i < n; i += chunk)
            {
                int count = Math.Min(n-i, chunk);
                int value = 0;
                foreach (byte b in data.Slice(i, count))
                    value = mode switch
                    {
                        1 => value*10 + b-'0',
                        2 => value*45 + Alphabet.IndexOf((char)b),
                        _ => b
                    };
                Write(value, mode switch { 1 => 3*count+1, 2 => 5*count+1, _ => 8 });
            }
            // Zero-initialized buffer supplies up to four terminator bits and byte alignment.
            int start = (pos+4+7)/8;
            for (int i = start; i < buffer.Length; i++)
                buffer[i] = (byte)((i-start)%2 == 0 ? 0xEC : 0x11);
            return new QrCode(v, level, mask, layout.Interleave(buffer));
        }
        throw new ArgumentException("Data exceeds capacity for the selected QR settings.");
    }

    public string ToSvg(int scale = 8, int border = 4)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        ArgumentOutOfRangeException.ThrowIfNegative(border);
        int size = checked(Size + 2*border);
        int pixels = checked(size*scale);
        var svg = new StringBuilder();
        svg.Append(System.Globalization.CultureInfo.InvariantCulture, $"<svg xmlns='http://www.w3.org/2000/svg' width='{pixels}' height='{pixels}' viewBox='0 0 {size} {size}' shape-rendering='crispEdges'>");
        svg.Append("<rect width='100%' height='100%' fill='white'/><path fill='black' d='");
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size;)
        {
            if (!this[x,y]) { x++; continue; }
            int left = x;
            while (x < Size && this[x,y]) x++;
            svg.Append(System.Globalization.CultureInfo.InvariantCulture, $"M{left+border} {y+border}h{x-left}v1h-{x-left}z");
        }
        return svg.Append("'/></svg>").ToString();
    }
}
