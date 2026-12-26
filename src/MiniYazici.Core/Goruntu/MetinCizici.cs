using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiniYazici.Core.Goruntu;

public sealed record MetinAyari(string Yazi = "Segoe UI", double Punto = 26, bool Kalin = false, bool Italik = false, int Hiza = 0, double SatirAraligi = 1.25, bool Afis = false);

/// <summary>
/// Metni kağıt genişliğinde resme çevirir. Satır başı işaretleri: "# " başlık, "[ ] " / "[x] " kutucuk, "- " madde, "---" çizgi.
/// </summary>
public static class MetinCizici
{
    public static GriResim? Ciz(string metin, MetinAyari a)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        var gv = new DrawingVisual();
        TextOptions.SetTextRenderingMode(gv, TextRenderingMode.Grayscale);
        RenderOptions.SetEdgeMode(gv, EdgeMode.Unspecified);
        double en = a.Afis ? 40_000 : BaskiVerisi.En, y = 0, enGenis = 1;
        using (var c = gv.RenderOpen())
        {
            foreach (var ham in metin.Replace("\r", "").TrimEnd().Split('\n'))
            {
                var s = ham; double p = a.Punto, sol = 0; bool kalin = a.Kalin; int hiza = a.Hiza;
                if (s.Trim() is { Length: >= 3 } t && t.All(h => h == '-') && !a.Afis)
                {
                    c.DrawRectangle(Brushes.Black, null, new Rect(0, Math.Round(y + p * 0.5), en, 2)); y += Math.Round(p); continue;
                }
                if (s.StartsWith("# ")) { s = s[2..]; p *= 1.5; kalin = true; }
                else if (s.StartsWith("[ ]") || s.StartsWith("[x]", StringComparison.OrdinalIgnoreCase))
                {
                    bool dolu = s[1] != ' '; s = s[3..].TrimStart(); sol = Math.Round(p * 1.45); hiza = 0;
                    double k = Math.Round(p * 0.85), ky = Math.Round(y + p * a.SatirAraligi * 0.5 - k * 0.42);
                    c.DrawRectangle(null, new Pen(Brushes.Black, 2), new Rect(1, ky, k, k));
                    if (dolu) { var kl = new Pen(Brushes.Black, 3); c.DrawLine(kl, new(1 + k * 0.2, ky + k * 0.5), new(1 + k * 0.42, ky + k * 0.75)); c.DrawLine(kl, new(1 + k * 0.42, ky + k * 0.75), new(1 + k * 0.85, ky + k * 0.2)); }
                }
                else if (s.StartsWith("- ")) { s = s[2..]; sol = Math.Round(p * 0.9); hiza = 0; double r = Math.Max(2, p * 0.11); c.DrawEllipse(Brushes.Black, null, new(r + 3, y + p * a.SatirAraligi * 0.55), r, r); }
                var f = new FormattedText(s.Length == 0 ? " " : s, CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight,
                    new Typeface(new FontFamily(a.Yazi + ", Segoe UI, Segoe UI Emoji, Segoe UI Symbol"), a.Italik ? FontStyles.Italic : FontStyles.Normal, kalin ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                    p, Brushes.Black, null, TextFormattingMode.Display, 1)
                {
                    LineHeight = Math.Round(p * a.SatirAraligi),
                    TextAlignment = a.Afis ? TextAlignment.Left : hiza switch { 1 => TextAlignment.Center, 2 => TextAlignment.Right, _ => TextAlignment.Left }
                };
                if (!a.Afis) f.MaxTextWidth = en - sol;
                c.DrawText(f, new Point(sol, y));
                y += Math.Max(f.Height, Math.Round(p * a.SatirAraligi));
                enGenis = Math.Max(enGenis, sol + f.WidthIncludingTrailingWhitespace + p * 0.2);
            }
        }
        int w = a.Afis ? (int)Math.Ceiling(Math.Min(enGenis, 30_000)) : BaskiVerisi.En, h = (int)Math.Ceiling(Math.Min(y + 2, 30_000));
        var rt = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rt.Render(gv);
        var arka = new DrawingVisual(); // saydam zemini beyaza yerleştir
        using (var c = arka.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h)); c.DrawImage(rt, new Rect(0, 0, w, h)); }
        var son = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); son.Render(arka);
        var g = GriResim.Donustur(son);
        if (!a.Afis) return g;
        // Afiş: yazı kağıt boyunca akar, harf yüksekliği kağıdın enini doldurur
        g = g.BeyaziKirp(pay: 2) ?? g;
        return g.Olcekle(Math.Max(1, (int)((double)g.En * BaskiVerisi.En / g.Boy)), BaskiVerisi.En).Dondur(90);
    }
}
