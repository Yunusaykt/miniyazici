using System.IO;
using System.Runtime.InteropServices;
using MiniYazici.Core.Yazici;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace MiniYazici.Core.Goruntu;

/// <summary>PDF sayfalarını yazıcının çözünürlüğünde resme çevirir. Word/Excel/PowerPoint dosyaları, Office kuruluysa önce PDF'e çevrilir.</summary>
public sealed class BelgeOkuyucu : IDisposable
{
    static readonly string[] Word = [".docx", ".doc", ".rtf", ".odt"], Excel = [".xlsx", ".xls", ".xlsm", ".csv"], Sunu = [".pptx", ".ppt"];
    public static readonly string[] ResimUzantilari = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".ico", ".jfif"];
    public static bool OfisMi(string yol) => Word.Concat(Excel).Concat(Sunu).Contains(Path.GetExtension(yol).ToLowerInvariant());
    public static bool ResimMi(string yol) => ResimUzantilari.Contains(Path.GetExtension(yol).ToLowerInvariant());
    public static bool BelgeMi(string yol) => OfisMi(yol) || Path.GetExtension(yol).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    readonly PdfDocument _pdf;
    readonly InMemoryRandomAccessStream _akis;
    BelgeOkuyucu(PdfDocument p, InMemoryRandomAccessStream a) { _pdf = p; _akis = a; }
    public int SayfaSayisi => (int)_pdf.PageCount;
    public void Dispose() => _akis.Dispose();

    public static async Task<BelgeOkuyucu> Ac(string yol)
    {
        if (!OfisMi(yol)) return await Ac(await File.ReadAllBytesAsync(yol));
        var gecici = Path.Combine(Path.GetTempPath(), $"miniyazici_{Guid.NewGuid():N}.pdf");
        try { await PdfYap(yol, gecici); return await Ac(await File.ReadAllBytesAsync(gecici)); }
        finally { try { File.Delete(gecici); } catch { } }
    }

    public static async Task<BelgeOkuyucu> Ac(byte[] pdf)
    {
        var a = new InMemoryRandomAccessStream();
        using (var y = new DataWriter(a.GetOutputStreamAt(0))) { y.WriteBytes(pdf); await y.StoreAsync(); await y.FlushAsync(); y.DetachStream(); }
        try { return new(await PdfDocument.LoadFromStreamAsync(a), a); }
        catch (Exception e)
        {
            a.Dispose();
            throw new YaziciException((uint)e.HResult == 0x8007052B ? Dil.T("Bu PDF parola korumalı.") : Dil.T("PDF açılamadı; dosya bozuk olabilir."));
        }
    }

    /// <summary>
    /// Sayfayı 384 nokta genişliğe çizer. Kenar boşlukları atılır ki yazı olabildiğince büyük çıksın.
    /// 58 mm genişliğindeki sayfalar (Ctrl+P'den gelenler) birebir ölçüde kalır.
    /// </summary>
    public async Task<GriResim?> Sayfa(int no, bool kenarKirp = true, bool yanCevir = false, IReadOnlyList<int>? birlikte = null)
    {
        using var s = _pdf.GetPage((uint)no);
        double w = s.Size.Width, h = s.Size.Height; // 1/96 inç
        double mm = w / 96 * 25.4;
        if (mm is > 56 and < 60)
        {
            int tam = (int)Math.Round(mm * BaskiVerisi.NoktaMm), kenar = (tam - BaskiVerisi.En) / 2;
            var g = await Ciz(s, new Rect(0, 0, w, h), tam * 2);
            var ic = g.BeyaziKirp()!;
            if (ic is null) return null;
            var kirpik = g.BeyaziKirp(yanlar: false)!.Olcekle(tam, Math.Max(1, (int)Math.Round(g.BeyaziKirp(yanlar: false)!.Boy / 2.0)));
            var orta = kirpik.Kirp(kenar, 0, BaskiVerisi.En, kirpik.Boy);
            bool tasiyor = SiyahSay(kirpik) > SiyahSay(orta) * 1.01;
            return tasiyor ? kirpik.BeyaziKirp()!.Yerlestir(BaskiVerisi.En) : orta;
        }
        var alan = new Rect(0, 0, w, h);
        if (kenarKirp)
        {
            if (await DoluAlan(no) is not { } d) return null; // boş sayfa
            // Bütün sayfalar aynı büyüklükte yazıyla çıksın diye kağıda gelen kenar ortak hesaplanır
            foreach (int i in birlikte ?? []) if (await DoluAlan(i) is { } o)
                d = yanCevir ? d with { Y0 = Math.Min(d.Y0, o.Y0), Y1 = Math.Max(d.Y1, o.Y1) } : d with { X0 = Math.Min(d.X0, o.X0), X1 = Math.Max(d.X1, o.X1) };
            if (yanCevir) { var (y0, y1) = Genislet(d.Y0, d.Y1); d = d with { Y0 = y0, Y1 = y1 }; }
            else { var (x0, x1) = Genislet(d.X0, d.X1); d = d with { X0 = x0, X1 = x1 }; }
            alan = new Rect(d.X0 * w, d.Y0 * h, (d.X1 - d.X0) * w, (d.Y1 - d.Y0) * h);
        }
        double enNokta = yanCevir ? BaskiVerisi.En * alan.Width / alan.Height : BaskiVerisi.En;
        var r = await Ciz(s, alan, (int)Math.Clamp(enNokta * 2, 16, 6000));
        if (yanCevir) r = r.Dondur(90);
        return r.Olcekle(BaskiVerisi.En, Math.Max(1, (int)Math.Round((double)r.Boy * BaskiVerisi.En / r.En)));
    }

    readonly record struct Oran(double X0, double Y0, double X1, double Y1);
    readonly Dictionary<int, Oran?> _dolu = [];

    /// <summary>Tek satırlık sayfa devasa çıkmasın: en az yarım sayfa genişliği.</summary>
    static (double, double) Genislet(double a, double b)
    {
        double eksik = 0.5 - (b - a);
        if (eksik <= 0) return (a, b);
        double sag = Math.Min(eksik, 1 - b);
        return (a - (eksik - sag), b + sag);
    }

    /// <summary>Sayfada yazı ya da resim olan bölge, sayfa boyutuna oranla.</summary>
    async Task<Oran?> DoluAlan(int no)
    {
        if (_dolu.TryGetValue(no, out var v)) return v;
        using var s = _pdf.GetPage((uint)no);
        var k = await Ciz(s, new Rect(0, 0, s.Size.Width, s.Size.Height), 600);
        int x0 = k.En, y0 = k.Boy, x1 = -1, y1 = -1;
        for (int y = 0; y < k.Boy; y++) for (int x = 0; x < k.En; x++)
            if (k[x, y] < 245) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return _dolu[no] = x1 < 0 ? null : new Oran(Math.Max(0, x0 - 2.0) / k.En, Math.Max(0, y0 - 2.0) / k.Boy, Math.Min(k.En, x1 + 3.0) / k.En, Math.Min(k.Boy, y1 + 3.0) / k.Boy);
    }

    static long SiyahSay(GriResim r) { long t = 0; foreach (var p in r.Px) if (p < 200) t++; return t; }

    static async Task<GriResim> Ciz(PdfPage s, Rect alan, int en)
    {
        using var a = new InMemoryRandomAccessStream();
        await s.RenderToStreamAsync(a, new PdfPageRenderOptions
        {
            SourceRect = alan, DestinationWidth = (uint)en, DestinationHeight = (uint)Math.Max(1, Math.Round(en * alan.Height / alan.Width)),
            BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255)
        });
        a.Seek(0);
        using var st = a.AsStreamForRead();
        using var ms = new MemoryStream(); await st.CopyToAsync(ms); ms.Position = 0;
        return GriResim.Yukle(ms);
    }

    // ---------- Office ----------
    static Task PdfYap(string yol, string hedef)
    {
        var uz = Path.GetExtension(yol).ToLowerInvariant();
        var (prog, ad) = Word.Contains(uz) ? ("Word.Application", "Word") : Excel.Contains(uz) ? ("Excel.Application", "Excel") : ("PowerPoint.Application", "PowerPoint");
        var tur = Type.GetTypeFromProgID(prog) ?? throw new YaziciException(Dil.F("Bu dosyayı açmak için bilgisayarda {0} kurulu olmalı. Dosyayı PDF olarak kaydedip deneyebilirsiniz.", ad));
        var t = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var is_ = new Thread(() =>
        {
            dynamic? u = null;
            try
            {
                u = Activator.CreateInstance(tur)!;
                if (ad == "Word")
                {
                    u.Visible = false; u.DisplayAlerts = 0;
                    dynamic b = u.Documents.Open(yol, false, true, false);
                    b.ExportAsFixedFormat(hedef, 17); b.Close(false);
                }
                else if (ad == "Excel")
                {
                    u.DisplayAlerts = false;
                    dynamic b = u.Workbooks.Open(yol, 0, true);
                    b.ExportAsFixedFormat(0, hedef); b.Close(false);
                }
                else { dynamic b = u.Presentations.Open(yol, -1, 0, 0); b.SaveAs(hedef, 32); b.Close(); }
                t.SetResult();
            }
            catch (Exception e) { t.SetException(new YaziciException(Dil.F("{0} dosyayı açamadı: {1}", ad, e.Message))); }
            finally
            {
                // Kullanıcının açık belgeleri varsa programı kapatma
                try { if (u is not null) { int kalan = ad == "Word" ? u.Documents.Count : ad == "Excel" ? u.Workbooks.Count : u.Presentations.Count; if (kalan == 0) u.Quit(); Marshal.FinalReleaseComObject(u); } } catch { }
            }
        }) { IsBackground = true };
        is_.SetApartmentState(ApartmentState.STA); is_.Start();
        return t.Task.WaitAsync(TimeSpan.FromSeconds(90));
    }
}
