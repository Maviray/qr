namespace Qr;

internal sealed class MatrixBuilder
{
    private readonly int size;
    private readonly ErrorCorrection level;
    private readonly bool[,] reserved;
    private readonly bool[,] grid;

    public MatrixBuilder(int version, ErrorCorrection level)
    {
        this.level = level;
        size = 17 + 4*version;
        grid = new bool[size,size];
        reserved = new bool[size,size];
        for (int i = 0; i < size; i++)
        {
            Set(6,i,i%2 == 0);
            Set(i,6,i%2 == 0);
        }
        Target(3,3,4);
        Target(size-4,3,4);
        Target(3,size-4,4);
        if (version >= 2)
        {
            int count = version/7+2;
            int step = version == 32 ? 26 : (size-13+2*count-3)/(2*count-2)*2;
            int Center(int i) => i == 0 ? 6 : size-7-(count-1-i)*step;
            for (int i = 0; i < count; i++)
            for (int j = 0; j < count; j++)
            {
                if (i == 0 && (j == 0 || j == count-1) || j == 0 && i == count-1) continue;
                Target(Center(i),Center(j),2);
            }
        }
        if (version >= 7)
        {
            int bits = Bch(version,12,0x1F25);
            for (int i = 0; i < 18; i++)
            {
                int edge = size-11+i%3;
                bool dark = (bits & (1<<i)) != 0;
                Set(edge,i/3,dark);
                Set(i/3,edge,dark);
            }
        }
    }

    private void Set(int x, int y, bool dark)
    {
        grid[y,x] = dark;
        reserved[y,x] = true;
    }

    private void Target(int x, int y, int radius)
    {
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (x+dx < 0 || x+dx >= size || y+dy < 0 || y+dy >= size) continue;
            int ring = Math.Max(Math.Abs(dx),Math.Abs(dy));
            Set(x+dx,y+dy,radius == 2 ? ring != 1 : ring != 2 && ring != 4);
        }
    }

    private static int Bch(int value, int width, int polynomial)
    {
        int remainder = value << width;
        for (int i = 5; i >= 0; i--)
            if ((remainder & (1 << (i+width))) != 0) remainder ^= polynomial << i;
        return (value << width) | remainder;
    }

    private void Format(int mask)
    {
        int bits = Bch((int)level*8+mask,10,0x537) ^ 0x5412;
        for (int i = 0; i < 15; i++)
        {
            bool dark = (bits & (1<<i)) != 0;
            Set(8,i < 6 ? i : i < 8 ? i+1 : size-15+i,dark);
            Set(i < 8 ? size-1-i : i == 8 ? 7 : 14-i,8,dark);
        }
        Set(8,size-8,true);
    }

    public (bool[,], int) Build(byte[] words, int? requested)
    {
        int bestScore = int.MaxValue;
        int bestMask = 0;
        bool[,] best = grid;
        for (int mask = requested ?? 0; mask <= (requested ?? 7); mask++)
        {
            Format(mask);
            int bit = 0;
            bool up = true;
            for (int right = size-1; right > 0; right -= 2)
            {
                if (right == 6) right--; // Skip the timing column.
                for (int row = 0; row < size; row++)
                for (int x = right; x >= right-1; x--)
                {
                    int y = up ? size-1-row : row;
                    if (reserved[y,x]) continue;
                    bool dark = bit < words.Length*8 && (words[bit/8] & (128 >> (bit%8))) != 0;
                    grid[y,x] = dark ^ Invert(mask,x,y);
                    bit++;
                }
                up = !up;
            }
            if (requested.HasValue) return (grid,mask);
            int score = Penalty();
            if (score >= bestScore) continue;
            bestScore = score;
            bestMask = mask;
            best = (bool[,])grid.Clone();
        }
        return (best,bestMask);
    }

    private static bool Invert(int mask, int x, int y) => mask switch
    {
        0 => (x+y)%2 == 0,
        1 => y%2 == 0,
        2 => x%3 == 0,
        3 => (x+y)%3 == 0,
        4 => (y/2+x/3)%2 == 0,
        5 => x*y%2+x*y%3 == 0,
        6 => (x*y%2+x*y%3)%2 == 0,
        _ => ((x+y)%2+x*y%3)%2 == 0
    };

    private int Penalty()
    {
        int score = 0;
        int dark = 0;
        for (int y = 0; y < size; y++)
        {
            score += LinePenalty(y,false) + LinePenalty(y,true);
            for (int x = 0; x < size; x++)
            {
                bool color = grid[y,x];
                if (color) dark++;
                if (x > 0 && y > 0 && grid[y-1,x] == color &&
                    grid[y,x-1] == color && grid[y-1,x-1] == color) score += 3;
            }
        }
        int area = size*size;
        return score + Math.Abs(20*dark-10*area)/area*10;
    }

    private int LinePenalty(int line, bool vertical)
    {
        int score = 0, run = 0, window = 0;
        bool previous = false;
        for (int i = 0; i < size; i++)
        {
            bool color = vertical ? grid[i,line] : grid[line,i];
            run = color == previous ? run+1 : 1;
            previous = color;
            if (run >= 5) score += run == 5 ? 3 : 1;
            // Finder-like patterns with four light modules on either side.
            window = ((window<<1) | (color ? 1 : 0)) & 0x7FF;
            if (i >= 10 && window is 0b10111010000 or 0b00001011101) score += 40;
        }
        return score;
    }
}
