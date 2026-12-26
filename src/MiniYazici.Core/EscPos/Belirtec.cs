namespace MiniYazici.Core.EscPos;

/// <summary>Akıştaki tek bir ESC/POS parçası: komut ya da düz yazı baytı. Grup: 0 yazı, 1 denetim, 0x10 DLE, 0x1B ESC, 0x1C FS, 0x1D GS.</summary>
public readonly record struct Belirtec(byte Grup, byte Kod, int Bas, int Uzunluk);

/// <summary>
/// ESC/POS akışını parçalara ayırır. Komut uzunluklarını bildiği için resim verisinin içindeki
/// baytları komut sanmaz ve veri parça parça gelirken de çalışır.
/// </summary>
public static class Ayirici
{
    /// <returns>false: komut henüz tamamlanmadı, daha çok veri gerekir.</returns>
    public static bool Sonraki(ReadOnlySpan<byte> d, int i, out Belirtec b)
    {
        b = default;
        if (i >= d.Length) return false;
        byte c = d[i];
        if (c is not (0x10 or 0x1B or 0x1C or 0x1D))
        {
            b = new(c < 0x20 ? (byte)1 : (byte)0, c, i, 1);
            return true;
        }
        if (i + 1 >= d.Length) return false;
        byte k = d[i + 1];
        long n = c switch { 0x10 => Dle(d, i, k), 0x1B => Esc(d, i, k), 0x1C => Fs(d, i, k), _ => Gs(d, i, k) };
        if (n < 0 || i + n > d.Length) return false;
        b = new(c, k, i, (int)n);
        return true;
    }

    static int Bayt(ReadOnlySpan<byte> d, int i) => i < d.Length ? d[i] : -1;
    static int Kelime(ReadOnlySpan<byte> d, int i) => i + 1 < d.Length ? d[i] | d[i + 1] << 8 : -1;

    static long Dle(ReadOnlySpan<byte> d, int i, byte k)
    {
        int n = Bayt(d, i + 2);
        switch (k)
        {
            case 0x04: return n < 0 ? -1 : n is 7 or 8 or 18 ? 4 : 3;
            case 0x05: return 3;
            case 0x14: return n < 0 ? -1 : n == 8 ? 10 : 5;
            default: return 1; // tek başına DLE
        }
    }

    static long Esc(ReadOnlySpan<byte> d, int i, byte k)
    {
        switch ((char)k)
        {
            case '@' or '2' or 'L' or 'S' or 'i' or 'm' or 'v' or '<' or '\x0c': return 2;
            case '$' or '\\' or 'c' or 'B': return 4;
            case 'p': return 5;
            case 'W': return 10;
            case 'D':
                for (int j = i + 2; j < d.Length && j < i + 40; j++) if (d[j] == 0) return j - i + 1;
                return d.Length >= i + 40 ? 2 : -1;
            case '*':
            {
                int m = Bayt(d, i + 2), n = Kelime(d, i + 3);
                return n < 0 ? -1 : 5 + (long)n * (m >= 32 ? 3 : 1);
            }
            case '(':
            {
                int n = Kelime(d, i + 3);
                return n < 0 ? -1 : 5 + n;
            }
            case '&':
            {
                int y = Bayt(d, i + 2), c1 = Bayt(d, i + 3), c2 = Bayt(d, i + 4), p = i + 5;
                if (c2 < 0) return -1;
                for (int c = c1; c <= c2; c++) { int x = Bayt(d, p); if (x < 0) return -1; p += 1 + x * y; }
                return p - i;
            }
            default: return 3; // kalan ESC komutları tek parametreli
        }
    }

    static long Fs(ReadOnlySpan<byte> d, int i, byte k)
    {
        switch ((char)k)
        {
            case '&' or '.': return 2;
            case 'S' or 'p': return 4;
            case '(':
            {
                int n = Kelime(d, i + 3);
                return n < 0 ? -1 : 5 + n;
            }
            case 'q':
            {
                int n = Bayt(d, i + 2), p = i + 3;
                if (n < 0) return -1;
                for (int r = 0; r < n; r++)
                {
                    int x = Kelime(d, p), y = Kelime(d, p + 2);
                    if (x < 0 || y < 0) return -1;
                    long s = p + 4 + (long)x * y * 8;
                    if (s > int.MaxValue) return -1;
                    p = (int)s;
                }
                return p - i;
            }
            default: return 3;
        }
    }

    static long Gs(ReadOnlySpan<byte> d, int i, byte k)
    {
        int m = Bayt(d, i + 2);
        switch ((char)k)
        {
            case ':' or 'c': return 2;
            case '$' or 'L' or 'P' or 'W' or '\\': return 4;
            case '^': return 5;
            case 'g': return 6;
            case 'z': return 5;
            case 'V': return m < 0 ? -1 : m >= 65 ? 4 : 3;
            case '(':
            {
                int n = Kelime(d, i + 3);
                return n < 0 ? -1 : 5 + n;
            }
            case '8': // GS 8 L p1..p4
            {
                if (i + 6 >= d.Length) return -1;
                long n = (uint)(d[i + 3] | d[i + 4] << 8 | d[i + 5] << 16 | d[i + 6] << 24);
                return 7 + n;
            }
            case 'v':
            {
                int x = Kelime(d, i + 4), y = Kelime(d, i + 6);
                return x < 0 || y < 0 ? -1 : 8 + (long)x * y;
            }
            case '*':
            {
                int x = m, y = Bayt(d, i + 3);
                return y < 0 ? -1 : 4 + (long)x * y * 8;
            }
            case 'k':
                if (m < 0) return -1;
                if (m >= 65) { int n = Bayt(d, i + 3); return n < 0 ? -1 : 4 + n; }
                for (int j = i + 3; j < d.Length; j++) if (d[j] == 0) return j - i + 1;
                return -1;
            default: return 3;
        }
    }
}
