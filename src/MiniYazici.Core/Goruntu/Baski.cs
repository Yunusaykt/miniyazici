namespace MiniYazici.Core.Goruntu;

public enum Kalite { Hizli, Normal, Hd }

/// <summary>Gri16: başın 16 ton kipi. Yumuşak ama bu yazıcıda belirgin soluk; yalnızca istenirse.</summary>
public enum Noktalama { Otomatik, FloydSteinberg, Atkinson, Desen, Esik, Gri16 }

/// <summary>Yazıcıya gidecek hazır satırlar. Önizleme de bundan üretilir; ekranda görülen ile basılan aynıdır.</summary>
public sealed class BaskiVerisi
{
    public const int En = 384;
    public const int EnAzSatir = 90;
    /// <summary>Baş 8 nokta/mm basar.</summary>
    public const double NoktaMm = 8.0;

    public int Boy { get; }
    public bool GriTon { get; }
    /// <summary>1 bit: satır başına 48 bayt. 4 bit: satır başına 192 bayt. 1 bitte soldaki nokta düşük bitte, 4 bitte yüksek dörtlükte; dolu = siyah.</summary>
    public byte[] Veri { get; }
    public int SatirBayt => GriTon ? En / 2 : En / 8;
    public double BoyMm => Boy / NoktaMm;

    BaskiVerisi(int boy, bool gri, byte[] veri) { Boy = boy; GriTon = gri; Veri = veri; }

    /// <param name="guclendir">Eşikle basılan yazıda ince çizgileri ve küçük işaretleri kalınlaştır.</param>
    public static BaskiVerisi Olustur(GriResim r, Kalite kalite, Noktalama n = Noktalama.Otomatik, int esik = 128, bool guclendir = false)
    {
        if (r.En != En) r = r.Yerlestir(En);
        if (r.Boy > ushort.MaxValue) throw new InvalidOperationException(Dil.T("Baskı çok uzun (en fazla 8 metre). Parçalara bölün."));
        if (n == Noktalama.Gri16)
        {
            // 16 tona yuvarlarken oluşan küçük hatayı dağıt: gökyüzü gibi yumuşak geçişlerde bant oluşmaz
            var v = new byte[r.Boy * En / 2];
            float[] bu = new float[En + 2], alt = new float[En + 2];
            for (int y = 0; y < r.Boy; y++)
            {
                for (int x = 0; x < En; x++)
                {
                    float g = Math.Clamp(255 - r.Px[y * En + x] + bu[x + 1], 0, 255);
                    int t = (int)(g / 17 + 0.5f);
                    float e = g - t * 17;
                    bu[x + 2] += e * 7 / 16; alt[x] += e * 3 / 16; alt[x + 1] += e * 5 / 16; alt[x + 2] += e / 16;
                    v[y * En / 2 + (x >> 1)] |= (byte)(t << ((x & 1) == 0 ? 4 : 0));
                }
                (bu, alt) = (alt, bu);
                Array.Clear(alt);
            }
            return new(r.Boy, true, v);
        }
        if (n == Noktalama.Otomatik)
            n = !r.FotografGibi() ? Noktalama.Esik : kalite == Kalite.Hizli ? Noktalama.Desen : Noktalama.FloydSteinberg;
        if (kalite == Kalite.Hd && n != Noktalama.Esik) r = r.TonlariAc().Ayarla(0, 0, netlik: 45);
        var ikili = Noktala(r, n, esik);
        if (guclendir && n == Noktalama.Esik) ikili = Guclendir(ikili, En, r.Boy);
        var b = new byte[r.Boy * En / 8];
        for (int y = 0; y < r.Boy; y++)
            for (int x = 0; x < En; x++)
                if (ikili[y * En + x]) b[y * En / 8 + (x >> 3)] |= (byte)(1 << (x & 7));
        return new(r.Boy, false, b);
    }

    public GriResim Onizleme()
    {
        var r = new GriResim(En, Boy);
        for (int y = 0; y < Boy; y++)
            for (int x = 0; x < En; x++)
                r.Px[y * En + x] = GriTon
                    ? (byte)(255 - ((Veri[y * En / 2 + (x >> 1)] >> ((x & 1) == 0 ? 4 : 0)) & 15) * 17)
                    : (Veri[y * En / 8 + (x >> 3)] >> (x & 7) & 1) != 0 ? (byte)0 : (byte)255;
        return r;
    }

    /// <summary>Kağıdın ne kadarının siyah olduğu (0..1). Uzun koyu baskı uyarısı için.</summary>
    public double Doluluk()
    {
        long t = 0;
        foreach (var b in Veri) t += GriTon ? (b & 15) + (b >> 4) : System.Numerics.BitOperations.PopCount(b);
        return t / (GriTon ? 15.0 : 1.0) / ((double)En * Boy);
    }

    /// <summary>
    /// Termal başta 1-2 noktalık çizgiler ile İ noktası, ç kuyruğu gibi küçük işaretler yeterince ısınmayıp silik çıkıyor.
    /// Dik çizgileri 3, yatık çizgileri 2 noktaya tamamlar. Yanda en az iki nokta boşluk kalmıyorsa eklemez; harf içleri kapanmaz.
    /// Barkod çubuklarına (5 mm'den uzun dik çizgi) ve noktalı resimlere dokunmaz.
    /// </summary>
    static bool[] Guclendir(bool[] s, int w, int h)
    {
        bool D(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && s[y * w + x];
        int Uzun(int x, int y, int dx, int dy, int enCok) { int n = 0; while (n < enCok && D(x + dx * (n + 1), y + dy * (n + 1))) n++; return n; }
        // Boşluk: bu yönde kaç beyaz nokta var (kağıt kenarı sınırdır)
        int Bos(int x, int y, int dx, int dy) { int n = 0; while (n < 3) { int a = x + dx * (n + 1), b = y + dy * (n + 1); if (a < 0 || b < 0 || a >= w || b >= h || s[b * w + a]) break; n++; } return n; }
        bool Yer(int x, int y, int dx, int dy) { int n = Bos(x, y, dx, dy); return n >= 3 || n >= 1 && (x + dx * (n + 1) < 0 || x + dx * (n + 1) >= w || y + dy * (n + 1) < 0 || y + dy * (n + 1) >= h); }

        const int K = 16; // kare kare bak: sık siyah-beyaz geçiş noktalı resimdir
        int kw = (w + K - 1) / K, kh = (h + K - 1) / K; var resim = new bool[kw * kh];
        for (int ky = 0; ky < kh; ky++)
            for (int kx = 0; kx < kw; kx++)
            {
                int gecis = 0, top = 0;
                for (int y = ky * K; y < Math.Min(h, ky * K + K); y++) for (int x = kx * K + 1; x < Math.Min(w, kx * K + K); x++) { top++; if (s[y * w + x] != s[y * w + x - 1]) gecis++; }
                resim[ky * kw + kx] = gecis > top * 0.42;
            }

        var o = (bool[])s.Clone();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!s[y * w + x] || resim[y / K * kw + x / K]) continue;
                if (!D(x - 1, y)) // yatay koşunun başı
                {
                    int n = 1 + Uzun(x, y, 1, 0, 3);
                    if (n <= 2 && Uzun(x, y, 0, 1, 40) + Uzun(x, y, 0, -1, 40) < 40)
                    {
                        bool sag = Yer(x + n - 1, y, 1, 0), sol = Yer(x, y, -1, 0);
                        if (sag) o[y * w + x + n] = true;
                        if (sol && (n == 1 || !sag)) o[y * w + x - 1] = true;
                    }
                }
                if (!D(x, y - 1))
                {
                    int n = 1 + Uzun(x, y, 0, 1, 3);
                    bool kucuk = n == 2 && 1 + Uzun(x, y, 1, 0, 5) + Uzun(x, y, -1, 0, 5) <= 4; // nokta, kuyruk
                    if (n == 1 || kucuk)
                    {
                        if (Yer(x, y + n - 1, 0, 1)) o[(y + n) * w + x] = true;
                        else if (Yer(x, y, 0, -1)) o[(y - 1) * w + x] = true;
                    }
                }
            }
        return o;
    }

    static readonly byte[] Bayer8 =
    [
        0,32,8,40,2,34,10,42, 48,16,56,24,50,18,58,26, 12,44,4,36,14,46,6,38, 60,28,52,20,62,30,54,22,
        3,35,11,43,1,33,9,41, 51,19,59,27,49,17,57,25, 15,47,7,39,13,45,5,37, 63,31,55,23,61,29,53,21
    ];

    static bool[] Noktala(GriResim r, Noktalama n, int esik)
    {
        int w = r.En, h = r.Boy;
        var s = new bool[w * h];
        if (n == Noktalama.Esik)
        {
            for (int i = 0; i < s.Length; i++) s[i] = r.Px[i] < esik;
            return s;
        }
        if (n == Noktalama.Desen)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) s[y * w + x] = r.Px[y * w + x] < Bayer8[(y & 7) * 8 + (x & 7)] * 4 + 2;
            return s;
        }
        // Hata dağıtma: üç satırlık döner tampon
        var a = new float[3][]; for (int i = 0; i < 3; i++) a[i] = new float[w + 4];
        for (int y = 0; y < h; y++)
        {
            var b0 = a[y % 3]; var b1 = a[(y + 1) % 3]; var b2 = a[(y + 2) % 3];
            for (int x = 0; x < w; x++)
            {
                float v = r.Px[y * w + x] + b0[x + 2];
                bool siyah = v < 128; s[y * w + x] = siyah;
                float e = v - (siyah ? 0 : 255);
                if (n == Noktalama.Atkinson)
                {
                    e /= 8;
                    b0[x + 3] += e; if (x + 4 < w + 4) b0[x + 4] += e;
                    b1[x + 1] += e; b1[x + 2] += e; b1[x + 3] += e; b2[x + 2] += e;
                }
                else
                {
                    b0[x + 3] += e * 7 / 16; b1[x + 1] += e * 3 / 16; b1[x + 2] += e * 5 / 16; b1[x + 3] += e / 16;
                }
            }
            Array.Clear(b0);
        }
        return s;
    }
}
