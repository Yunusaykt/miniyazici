using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiniYazici.Core.Goruntu;

/// <summary>8 bit gri resim. 0 = siyah, 255 = beyaz.</summary>
public sealed class GriResim
{
    public int En { get; }
    public int Boy { get; }
    public byte[] Px { get; }

    public GriResim(int en, int boy, byte[]? px = null)
    {
        if (en < 1 || boy < 1) throw new ArgumentOutOfRangeException(nameof(en), "Resim boyutu sıfır olamaz.");
        En = en; Boy = boy;
        if (px is null) { px = new byte[en * boy]; Array.Fill(px, (byte)255); }
        else if (px.Length != en * boy) throw new ArgumentException("Piksel sayısı boyutla uyuşmuyor.");
        Px = px;
    }

    public byte this[int x, int y] { get => Px[y * En + x]; set => Px[y * En + x] = value; }

    // ---------- yükleme ----------
    public static GriResim Yukle(string yol)
    {
        using var fs = File.OpenRead(yol);
        return Yukle(fs);
    }

    /// <summary>JPG, PNG, BMP, GIF, TIFF, WebP, HEIC (Windows'taki çözücülerle). Saydam yerler beyaz olur, EXIF yönü uygulanır.</summary>
    public static GriResim Yukle(Stream s)
    {
        var kare = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var g = Donustur(kare);
        int yon = 1;
        try { if (kare.Metadata is BitmapMetadata m && m.GetQuery("System.Photo.Orientation") is ushort o) yon = o; } catch { /* bilgi yoksa düz kabul et */ }
        return yon switch { 3 => g.Dondur(180), 6 => g.Dondur(90), 8 => g.Dondur(270), _ => g };
    }

    public static GriResim Donustur(BitmapSource kaynak)
    {
        var b = new FormatConvertedBitmap(kaynak, PixelFormats.Bgra32, null, 0);
        int w = b.PixelWidth, h = b.PixelHeight;
        var ham = new byte[w * h * 4];
        b.CopyPixels(ham, w * 4, 0);
        return Bgra(ham, w, h, w * 4);
    }

    public static GriResim Bgra(byte[] ham, int w, int h, int adim)
    {
        var px = new byte[w * h];
        Parallel.For(0, h, y =>
        {
            int i = y * adim;
            for (int x = 0; x < w; x++, i += 4)
            {
                int l = (ham[i] * 29 + ham[i + 1] * 150 + ham[i + 2] * 77) >> 8, a = ham[i + 3];
                px[y * w + x] = (byte)(255 - (255 - l) * a / 255);
            }
        });
        return new GriResim(w, h, px);
    }

    public static GriResim Donustur(Bitmap bmp)
    {
        var d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            var ham = new byte[d.Stride * d.Height];
            Marshal.Copy(d.Scan0, ham, 0, ham.Length);
            return Bgra(ham, bmp.Width, bmp.Height, d.Stride);
        }
        finally { bmp.UnlockBits(d); }
    }

    public BitmapSource BitmapYap()
    {
        var b = BitmapSource.Create(En, Boy, 96, 96, PixelFormats.Gray8, null, Px, En);
        b.Freeze();
        return b;
    }

    public void PngKaydet(string yol)
    {
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(BitmapYap()));
        using var fs = File.Create(yol);
        e.Save(fs);
    }

    // ---------- geometri ----------
    public GriResim Dondur(int derece)
    {
        derece = ((derece % 360) + 360) % 360;
        if (derece == 0) return this;
        bool yan = derece is 90 or 270;
        var r = new GriResim(yan ? Boy : En, yan ? En : Boy);
        for (int y = 0; y < Boy; y++)
            for (int x = 0; x < En; x++)
            {
                var (nx, ny) = derece switch { 90 => (Boy - 1 - y, x), 180 => (En - 1 - x, Boy - 1 - y), _ => (y, En - 1 - x) };
                r.Px[ny * r.En + nx] = Px[y * En + x];
            }
        return r;
    }

    public GriResim AynaCevir()
    {
        var r = new GriResim(En, Boy);
        for (int y = 0; y < Boy; y++)
            for (int x = 0; x < En; x++) r.Px[y * En + x] = Px[y * En + En - 1 - x];
        return r;
    }

    public GriResim Kirp(int x, int y, int en, int boy)
    {
        x = Math.Clamp(x, 0, En - 1); y = Math.Clamp(y, 0, Boy - 1);
        en = Math.Clamp(en, 1, En - x); boy = Math.Clamp(boy, 1, Boy - y);
        if (x == 0 && y == 0 && en == En && boy == Boy) return this;
        var r = new GriResim(en, boy);
        for (int s = 0; s < boy; s++) Buffer.BlockCopy(Px, (y + s) * En + x, r.Px, s * en, en);
        return r;
    }

    /// <summary>Beyaz kenarları atar. Tamamen beyazsa null döner.</summary>
    public GriResim? BeyaziKirp(bool yanlar = true, int esik = 245, int pay = 0)
    {
        int ust = Boy, alt = -1, sol = En, sag = -1;
        for (int y = 0; y < Boy; y++)
            for (int x = 0; x < En; x++)
                if (Px[y * En + x] < esik)
                {
                    if (y < ust) ust = y;
                    alt = y;
                    if (x < sol) sol = x;
                    if (x > sag) sag = x;
                }
        if (alt < 0) return null;
        if (!yanlar) { sol = 0; sag = En - 1; }
        int x0 = Math.Max(0, sol - pay), y0 = Math.Max(0, ust - pay);
        return Kirp(x0, y0, Math.Min(En, sag + 1 + pay) - x0, Math.Min(Boy, alt + 1 + pay) - y0);
    }

    /// <summary>Küçültürken alan ortalaması, büyütürken iki yönlü doğrusal ara değer.</summary>
    public GriResim Olcekle(int en, int boy)
    {
        en = Math.Max(1, en); boy = Math.Max(1, boy);
        if (en == En && boy == Boy) return this;
        var (xb, xa) = Agirlik(En, en);
        var (yb, ya) = Agirlik(Boy, boy);
        var ara = new float[en * Boy];
        Parallel.For(0, Boy, y =>
        {
            for (int x = 0; x < en; x++)
            {
                float t = 0; var a = xa[x]; int b = xb[x];
                for (int k = 0; k < a.Length; k++) t += Px[y * En + b + k] * a[k];
                ara[y * en + x] = t;
            }
        });
        var r = new GriResim(en, boy);
        Parallel.For(0, boy, y =>
        {
            var a = ya[y]; int b = yb[y];
            for (int x = 0; x < en; x++)
            {
                float t = 0;
                for (int k = 0; k < a.Length; k++) t += ara[(b + k) * en + x] * a[k];
                r.Px[y * en + x] = (byte)Math.Clamp(t + 0.5f, 0, 255);
            }
        });
        return r;
    }

    static (int[] bas, float[][] ag) Agirlik(int kaynak, int hedef)
    {
        var bas = new int[hedef]; var ag = new float[hedef][];
        double oran = (double)kaynak / hedef;
        for (int i = 0; i < hedef; i++)
        {
            if (oran >= 1)
            {
                double b = i * oran, s = Math.Min(kaynak, (i + 1) * oran);
                int ib = (int)b, son = Math.Min(kaynak, (int)Math.Ceiling(s - 1e-9));
                var a = new float[Math.Max(1, son - ib)];
                double top = 0;
                for (int k = 0; k < a.Length; k++) { double v = Math.Min(s, ib + k + 1) - Math.Max(b, ib + k); a[k] = (float)v; top += v; }
                for (int k = 0; k < a.Length; k++) a[k] = (float)(a[k] / top);
                bas[i] = ib; ag[i] = a;
            }
            else
            {
                double m = Math.Clamp((i + 0.5) * oran - 0.5, 0, kaynak - 1);
                int ib = Math.Min((int)m, Math.Max(0, kaynak - 2));
                float f = (float)(m - ib);
                bas[i] = ib; ag[i] = kaynak == 1 ? [1f] : [1 - f, f];
            }
        }
        return (bas, ag);
    }

    /// <summary>Resmi verilen genişlikte beyaz kağıda yerleştirir. hiza: 0 sol, 1 orta, 2 sağ.</summary>
    public GriResim Yerlestir(int en, int hiza = 1)
    {
        if (En == en) return this;
        if (En > en) return Olcekle(en, Math.Max(1, (int)Math.Round((double)Boy * en / En)));
        var r = new GriResim(en, Boy);
        r.Yapistir(this, hiza == 0 ? 0 : hiza == 1 ? (en - En) / 2 : en - En, 0);
        return r;
    }

    public void Yapistir(GriResim k, int x0, int y0)
    {
        for (int y = Math.Max(0, -y0); y < k.Boy && y + y0 < Boy; y++)
            for (int x = Math.Max(0, -x0); x < k.En && x + x0 < En; x++)
            {
                int i = (y + y0) * En + x + x0; byte v = k.Px[y * k.En + x];
                if (v < Px[i]) Px[i] = v;
            }
    }

    /// <summary>Boydan boya boş kalan kısımları en çok <paramref name="enCok"/> satıra indirir (kağıt tasarrufu).</summary>
    public GriResim BoslukDaralt(int enCok, int esik = 245)
    {
        var kalan = new List<int>(Boy); int bos = 0;
        for (int y = 0; y < Boy; y++)
        {
            bos = Px.AsSpan(y * En, En).IndexOfAnyInRange((byte)0, (byte)(esik - 1)) < 0 ? bos + 1 : 0;
            if (bos <= enCok) kalan.Add(y);
        }
        if (kalan.Count == Boy) return this;
        var r = new GriResim(En, kalan.Count);
        for (int i = 0; i < kalan.Count; i++) Buffer.BlockCopy(Px, kalan[i] * En, r.Px, i * En, En);
        return r;
    }

    public static GriResim AltAlta(IReadOnlyList<GriResim> p, int bosluk = 0)
    {
        if (p.Count == 1) return p[0];
        int en = p.Max(a => a.En), boy = p.Sum(a => a.Boy) + bosluk * (p.Count - 1), y = 0;
        var r = new GriResim(en, boy);
        foreach (var a in p) { r.Yapistir(a, (en - a.En) / 2, y); y += a.Boy + bosluk; }
        return r;
    }

    // ---------- ton ----------
    /// <summary>parlaklik ve karsitlik -100..100, netlik 0..100.</summary>
    public GriResim Ayarla(int parlaklik, int karsitlik, bool ters = false, int netlik = 0)
    {
        if (parlaklik == 0 && karsitlik == 0 && !ters && netlik == 0) return this;
        var kaynak = netlik > 0 ? Keskinlestir(netlik / 100f) : this;
        double gama = Math.Pow(2, -parlaklik / 50.0), k = karsitlik >= 0 ? 1 + karsitlik / 33.0 : 1 + karsitlik / 110.0;
        var tablo = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            double v = Math.Pow(i / 255.0, gama);
            v = (v - 0.5) * k + 0.5;
            int s = (int)Math.Round(Math.Clamp(v, 0, 1) * 255);
            tablo[i] = (byte)(ters ? 255 - s : s);
        }
        var r = new GriResim(En, Boy);
        for (int i = 0; i < Px.Length; i++) r.Px[i] = tablo[kaynak.Px[i]];
        return r;
    }

    GriResim Keskinlestir(float g)
    {
        var r = new GriResim(En, Boy);
        Parallel.For(0, Boy, y =>
        {
            int u = Math.Max(0, y - 1) * En, a = Math.Min(Boy - 1, y + 1) * En, o = y * En;
            for (int x = 0; x < En; x++)
            {
                int s = Math.Max(0, x - 1), d = Math.Min(En - 1, x + 1), m = Px[o + x];
                float ort = (Px[u + s] + Px[u + x] + Px[u + d] + Px[o + s] + Px[o + d] + Px[a + s] + Px[a + x] + Px[a + d]) / 8f;
                r.Px[o + x] = (byte)Math.Clamp(m + (m - ort) * g * 2, 0, 255);
            }
        });
        return r;
    }

    /// <summary>Soluk ya da karanlık fotoğrafta en koyu ve en açık tonu uçlara çeker; zaten geniş tonlu resmi değiştirmez.</summary>
    public GriResim TonlariAc()
    {
        var say = new int[256]; foreach (var v in Px) say[v]++;
        int Yuzde(double p) { long h = (long)(Px.Length * p), t = 0; for (int i = 0; i < 256; i++) if ((t += say[i]) > h) return i; return 255; }
        int alt = Math.Min(Yuzde(0.01), 80), ust = Math.Max(Yuzde(0.99), 175);
        if (alt < 6 && ust > 249) return this;
        var r = new GriResim(En, Boy);
        for (int i = 0; i < Px.Length; i++) r.Px[i] = (byte)Math.Clamp((Px[i] - alt) * 255 / (ust - alt), 0, 255);
        return r;
    }

    /// <summary>Resmin fotoğraf mı (ara ton çok) yazı/çizim mi olduğunu kestirir.</summary>
    public bool FotografGibi()
    {
        int ara = 0, dolu = 0;
        foreach (var v in Px) { if (v < 250) dolu++; if (v is > 40 and < 215) ara++; }
        return dolu > 0 && ara > dolu * 0.45;
    }
}
