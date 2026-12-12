namespace Qr;

internal sealed class Layout
{
    // QR Model 2 block parameters, rows M/L/H/Q and columns versions 1..40.
    private static readonly byte[,] Blocks = {
        {1,1,1,2,2,4,4,4,5,5,5,8,9,9,10,10,11,13,14,16,17,17,18,20,21,23,25,26,28,29,31,33,35,37,38,40,43,45,47,49},
        {1,1,1,1,1,2,2,2,2,4,4,4,4,4,6,6,6,6,7,8,8,9,9,10,12,12,12,13,14,15,16,17,18,19,19,20,21,22,24,25},
        {1,1,2,4,4,4,5,6,8,8,11,11,16,16,18,16,19,21,25,25,25,34,30,32,35,37,40,42,45,48,51,54,57,60,63,66,70,74,77,81},
        {1,1,2,2,4,4,6,6,8,8,8,10,12,16,12,17,16,18,21,20,23,23,25,27,29,34,34,35,38,40,43,45,48,51,53,56,59,62,65,68}
    };
    private static readonly byte[,] Parity = {
        {10,16,26,18,24,16,18,22,22,26,30,22,22,24,24,28,28,26,26,26,26,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28},
        {7,10,15,20,26,18,20,24,30,18,20,24,26,30,22,24,28,30,28,28,28,28,30,30,26,28,30,30,30,30,30,30,30,30,30,30,30,30,30,30},
        {17,28,22,16,22,28,26,26,24,28,24,28,22,24,24,30,28,28,26,28,30,24,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30},
        {13,22,18,26,18,24,18,22,20,24,28,26,24,20,30,24,28,28,26,30,28,30,30,30,30,28,30,30,30,30,30,30,30,30,30,30,30,30,30,30}
    };

    private readonly int blocks;
    private readonly int parity;
    public int Capacity { get; }

    public Layout(int version, ErrorCorrection level)
    {
        blocks = Blocks[(int)level,version-1];
        parity = Parity[(int)level,version-1];
        int available = 16*version*version + 128*version + 64;
        int centers = version/7 + 2;
        if (version >= 2) available -= 25*(centers*centers-3) - 10*(centers-2);
        if (version >= 7) available -= 36;
        Capacity = available/8 - blocks*parity;
    }

    // GF(256) with primitive polynomial x^8 + x^4 + x^3 + x^2 + 1.
    private static byte Multiply(int a, int b)
    {
        int result = 0;
        while (b != 0)
        {
            if ((b & 1) != 0) result ^= a;
            a <<= 1;
            if (a >= 256) a ^= 0x11D;
            b >>= 1;
        }
        return (byte)result;
    }

    public byte[] Interleave(ReadOnlySpan<byte> data)
    {
        // Build the monic Reed-Solomon generator from consecutive powers of two.
        byte[] generator = new byte[parity+1];
        generator[0] = 1;
        byte root = 1;
        for (int degree = 1; degree <= parity; degree++)
        {
            for (int i = degree; i > 0; i--)
                generator[i] ^= Multiply(generator[i-1], root);
            root = Multiply(root,2);
        }

        byte[] words = new byte[Capacity + parity*blocks];
        int shortLength = Capacity/blocks;
        int shortCount = blocks - Capacity%blocks;
        for (int block = 0; block < blocks; block++)
        {
            int length = shortLength + (block >= shortCount ? 1 : 0);
            byte[] work = new byte[length+parity];
            data[..length].CopyTo(work);
            for (int i = 0; i < length; i++)
            {
                int index = i*blocks + block - (i == shortLength ? shortCount : 0);
                words[index] = data[i];
                for (int j = 1; j <= parity; j++)
                    work[i+j] ^= Multiply(work[i], generator[j]);
            }
            for (int i = 0; i < parity; i++)
                words[Capacity+i*blocks+block] = work[length+i];
            data = data[length..];
        }
        return words;
    }
}
