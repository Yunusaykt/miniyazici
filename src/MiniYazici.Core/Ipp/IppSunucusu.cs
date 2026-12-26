using System.IO;
using System.Net;
using System.Text;
using MiniYazici.Core.Yazici;

namespace MiniYazici.Core.Ipp;

public sealed record CtrlPIsi(byte[] Belge, string Tur, string Ad, int Kopya);

/// <summary>
/// Windows'un hazır "IPP Class Driver" sürücüsüyle konuşan küçük yazıcı sunucusu. Yalnızca bu bilgisayardan (127.0.0.1) erişilir.
/// Word, Chrome gibi programların Ctrl+P çıktısı buraya PDF olarak gelir.
/// </summary>
public sealed class IppSunucusu : IDisposable
{
    public const int Port = 6310;
    public static string Url => $"http://127.0.0.1:{Port}/ipp/print";

    /// <summary>Kağıtlar: ad, en, boy (1/100 mm), kenar.</summary>
    static readonly (string Ad, int En, int Boy, int Kenar)[] Kagitlar =
    [
        ("om_58x200mm_58x200mm", 5800, 20000, 500), ("om_58x100mm_58x100mm", 5800, 10000, 500), ("om_58x300mm_58x300mm", 5800, 30000, 500),
        ("iso_a5_148x210mm", 14800, 21000, 500), ("iso_a4_210x297mm", 21000, 29700, 500)
    ];

    sealed class Is { public int No; public string Ad = ""; public string Kullanici = ""; public int Kopya = 1; public int Durum = 3; public DateTime Zaman = DateTime.Now; public MemoryStream Belge = new(); public string Tur = ""; }

    HttpListener? _d;
    readonly DateTime _bas = DateTime.Now;
    readonly Dictionary<int, Is> _isler = [];
    int _no;
    public event Action<CtrlPIsi>? IsGeldi;
    public event Action<string>? Gunluk;
    public Func<YaziciDurumu?>? DurumKaynagi { get; set; }
    public bool Calisiyor => _d is not null;

    public void Baslat()
    {
        if (_d is not null) return;
        var d = new HttpListener();
        d.Prefixes.Add($"http://127.0.0.1:{Port}/");
        try { d.Start(); }
        catch (HttpListenerException e) { throw new YaziciException(Dil.F("Ctrl+P yazıcısı başlatılamadı ({0} portu): {1}", Port, e.Message)); }
        _d = d; _ = Dinle(d);
    }

    public void Dispose() { var d = _d; _d = null; try { d?.Close(); } catch { } }

    async Task Dinle(HttpListener d)
    {
        while (d.IsListening)
        {
            HttpListenerContext c;
            try { c = await d.GetContextAsync(); } catch { return; }
            _ = Task.Run(() => Isle(c));
        }
    }

    async Task Isle(HttpListenerContext c)
    {
        try
        {
            if (c.Request.HttpMethod != "POST" || c.Request.ContentType?.StartsWith("application/ipp") != true)
            {
                var m = Encoding.UTF8.GetBytes(Dil.T("Mini Yazıcı çalışıyor."));
                c.Response.ContentType = "text/plain; charset=utf-8"; c.Response.ContentLength64 = m.Length;
                await c.Response.OutputStream.WriteAsync(m); c.Response.Close(); return;
            }
            using var ms = new MemoryStream();
            await c.Request.InputStream.CopyToAsync(ms);
            byte[] y;
            IppIstek i;
            try { i = IppIstek.Oku(ms.ToArray()); }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { y = new IppYazar(2, 0, 0x0400, 0).Bitir(); await Yolla(c, y); return; }
            Gunluk?.Invoke($"IPP {i.Islem:X4} belge={i.Belge.Length} {i.Bul("document-format")?.Metin} {i.Bul("job-name")?.Metin}");
            y = Yanitla(i);
            await Yolla(c, y);
        }
        catch (Exception e) { Gunluk?.Invoke("IPP hatası: " + e.Message); try { c.Response.Abort(); } catch { } }
    }

    static async Task Yolla(HttpListenerContext c, byte[] y)
    {
        c.Response.ContentType = "application/ipp"; c.Response.ContentLength64 = y.Length;
        await c.Response.OutputStream.WriteAsync(y); c.Response.Close();
    }

    byte[] Yanitla(IppIstek i)
    {
        IppYazar Y(int durum = 0) => new(i.Buyuk == 1 ? (byte)1 : (byte)2, i.Buyuk == 1 ? (byte)1 : (byte)0, (ushort)durum, i.No);
        lock (_isler)
        {
            Is? j = null;
            if (i.Bul("job-id") is { } id) _isler.TryGetValue(id.Sayi, out j);
            else if (i.Bul("job-uri") is { } u && int.TryParse(u.Metin.Split('/').Last(), out int n)) _isler.TryGetValue(n, out j);
            switch (i.Islem)
            {
                case 0x000B: { var y = Y(); y.Grup(4); YaziciOzellikleri(y, Istenen(i)); return y.Bitir(); }
                case 0x0004: return Y().Bitir();
                case 0x0002 or 0x0005:
                    j = new Is { No = ++_no, Ad = i.Bul("job-name")?.Metin ?? Dil.T("Belge"), Kullanici = i.Bul("requesting-user-name")?.Metin ?? "", Kopya = Math.Clamp(i.Bul("copies")?.Sayi ?? 1, 1, 50) };
                    _isler[j.No] = j;
                    foreach (var e in _isler.Keys.Where(k => k < _no - 50).ToList()) _isler.Remove(e);
                    if (i.Islem == 2) { BelgeAl(j, i); Bitir(j); }
                    return Yaz(Y(), j);
                case 0x0006:
                    if (j is null) return Y(0x0406).Bitir();
                    BelgeAl(j, i);
                    if (i.Bul("last-document") is not { } l || l.Degerler[0][0] != 0) Bitir(j);
                    return Yaz(Y(), j);
                case 0x0008 or 0x0039: if (j is { Durum: < 7 }) j.Durum = 7; return Y().Bitir();
                case 0x0009: return j is null ? Y(0x0406).Bitir() : Yaz(Y(), j);
                case 0x000A:
                {
                    var y = Y(); bool biten = i.Bul("which-jobs")?.Metin == "completed";
                    foreach (var k in _isler.Values.Where(k => k.Durum >= 7 == biten).Reverse()) { y.Grup(2); IsOzellikleri(y, k); }
                    return y.Bitir();
                }
                case 0x003B: if (j is not null) Bitir(j); return Y().Bitir();
                case 0x003C: return Y().Bitir();
                default: return Y(0x0501).Bitir();
            }
        }
    }

    void BelgeAl(Is j, IppIstek i)
    {
        j.Belge.Write(i.Belge);
        if (i.Bul("document-format")?.Metin is { Length: > 0 } t) j.Tur = t;
    }

    void Bitir(Is j)
    {
        if (j.Durum >= 7) return;
        j.Durum = 9;
        if (j.Belge.Length == 0) return;
        var b = j.Belge.ToArray(); j.Belge = new();
        var tur = b.AsSpan().StartsWith("%PDF"u8) ? "application/pdf" : b.AsSpan().StartsWith("RaS2"u8) ? "image/pwg-raster" : j.Tur;
        Task.Run(() => IsGeldi?.Invoke(new(b, tur, j.Ad, j.Kopya)));
    }

    byte[] Yaz(IppYazar y, Is j) { y.Grup(2); IsOzellikleri(y, j); return y.Bitir(); }

    void IsOzellikleri(IppYazar y, Is j) => y
        .Sayi("job-id", j.No).Ekle(0x45, "job-uri", $"ipp://127.0.0.1:{Port}/ipp/print/{j.No}").Ekle(0x45, "job-printer-uri", $"ipp://127.0.0.1:{Port}/ipp/print")
        .Sira("job-state", j.Durum).Anahtar("job-state-reasons", j.Durum == 9 ? "job-completed-successfully" : j.Durum == 7 ? "job-canceled-by-user" : "none")
        .Ekle(0x42, "job-name", j.Ad).Ekle(0x42, "job-originating-user-name", j.Kullanici)
        .Sayi("time-at-creation", Sn(j.Zaman)).Sayi("time-at-processing", Sn(j.Zaman)).Sayi("time-at-completed", Sn(j.Zaman)).Sayi("job-printer-up-time", Sn(DateTime.Now));

    int Sn(DateTime t) => Math.Max(1, (int)(t - _bas).TotalSeconds + 1);

    static HashSet<string>? Istenen(IppIstek i)
    {
        var o = i.Bul("requested-attributes");
        if (o is null) return null;
        var s = o.Degerler.Select(Encoding.UTF8.GetString).ToHashSet();
        return s.Contains("all") && !s.Contains("media-col-database") ? null : s;
    }

    static void Boyut(IppYazar y, (string Ad, int En, int Boy, int Kenar) k)
    {
        y.UyeKol("media-size", b => b.Uye("x-dimension", 0x21, IppYazar.B(k.En)).Uye("y-dimension", 0x21, IppYazar.B(k.Boy)));
        foreach (var (ad, v) in new[] { ("media-bottom-margin", 0), ("media-left-margin", k.Kenar), ("media-right-margin", k.Kenar), ("media-top-margin", 0) }) y.Uye(ad, 0x21, IppYazar.B(v));
        y.Uye("media-source", 0x44, "main-roll"u8.ToArray()).Uye("media-type", 0x44, "continuous"u8.ToArray());
    }

    void YaziciOzellikleri(IppYazar y, HashSet<string>? istenen)
    {
        var s = DurumKaynagi?.Invoke(); bool hata = s is not null && s.Hata != YaziciHatasi.Yok;
        var l = new List<(string Grup, string Ad, Action<string> Yaz)>();
        void A(string ad, Action<string> yaz) => l.Add(("printer-description", ad, yaz));
        void T(string ad, Action<string> yaz) => l.Add(("job-template", ad, yaz));

        A("charset-configured", a => y.Ekle(0x47, a, "utf-8")); A("charset-supported", a => y.Ekle(0x47, a, "utf-8"));
        A("color-supported", a => y.Mantik(a, false)); A("compression-supported", a => y.Anahtar(a, "none"));
        A("document-format-default", a => y.Ekle(0x49, a, "application/pdf"));
        A("document-format-supported", a => y.Ekle(0x49, a, "application/pdf", "image/pwg-raster", "application/octet-stream"));
        A("generated-natural-language-supported", a => y.Ekle(0x48, a, "tr", "en")); A("natural-language-configured", a => y.Ekle(0x48, a, "tr"));
        A("identify-actions-default", a => y.Anahtar(a, "display")); A("identify-actions-supported", a => y.Anahtar(a, "display"));
        A("ipp-features-supported", a => y.Anahtar(a, "ipp-everywhere")); A("ipp-versions-supported", a => y.Anahtar(a, "1.1", "2.0"));
        A("job-creation-attributes-supported", a => y.Anahtar(a, "copies", "media", "media-col", "orientation-requested", "print-color-mode", "print-quality", "printer-resolution", "sides"));
        A("job-ids-supported", a => y.Mantik(a, true)); A("multiple-document-jobs-supported", a => y.Mantik(a, false));
        A("multiple-operation-time-out", a => y.Sayi(a, 120)); A("multiple-operation-time-out-action", a => y.Anahtar(a, "process-job"));
        A("operations-supported", a => y.Sira(a, 2, 4, 5, 6, 8, 9, 10, 11, 0x39, 0x3B, 0x3C));
        A("pages-per-minute", a => y.Sayi(a, 5)); A("pdl-override-supported", a => y.Anahtar(a, "attempted"));
        A("pdf-versions-supported", a => y.Anahtar(a, "adobe-1.7", "iso-32000-1_2008"));
        A("printer-device-id", a => y.Ekle(0x41, a, "MFG:Polosmart;MDL:Mini Yazici;CMD:PDF,PWGRaster;"));
        A("printer-info", a => y.Ekle(0x41, a, "Mini Yazıcı")); A("printer-name", a => y.Ekle(0x42, a, "Mini Yazıcı"));
        A("printer-is-accepting-jobs", a => y.Mantik(a, true)); A("printer-kind", a => y.Anahtar(a, "receipt", "document"));
        A("printer-location", a => y.Ekle(0x41, a, Dil.T("Bu bilgisayar"))); A("printer-geo-location", a => y.Ham(0x12, a, [[]]));
        A("printer-make-and-model", a => y.Ekle(0x41, a, "Polosmart Mini Yazici")); A("printer-more-info", a => y.Ekle(0x45, a, $"http://127.0.0.1:{Port}/"));
        A("printer-organization", a => y.Ekle(0x41, a, "")); A("printer-organizational-unit", a => y.Ekle(0x41, a, ""));
        A("printer-state", a => y.Sira(a, hata ? 5 : 3));
        A("printer-state-reasons", a => y.Anahtar(a, s?.Hata switch { null or YaziciHatasi.Yok => "none", YaziciHatasi.KagitYok => "media-empty-error", _ => "other-error" }));
        A("printer-state-message", a => y.Ekle(0x41, a, s?.HataMetni is { Length: > 0 } h ? h : Dil.T("Hazır")));
        A("printer-up-time", a => y.Sayi(a, Sn(DateTime.Now))); A("printer-current-time", a => y.Zaman(a, DateTime.Now));
        A("printer-config-change-time", a => y.Sayi(a, 1)); A("printer-state-change-time", a => y.Sayi(a, 1));
        A("printer-uri-supported", a => y.Ekle(0x45, a, $"ipp://127.0.0.1:{Port}/ipp/print")); A("printer-uuid", a => y.Ekle(0x45, a, "urn:uuid:6d696e69-7961-4a69-8369-4d5857303100"));
        A("uri-authentication-supported", a => y.Anahtar(a, "none")); A("uri-security-supported", a => y.Anahtar(a, "none"));
        A("queued-job-count", a => y.Sayi(a, _isler.Values.Count(k => k.Durum < 7))); A("which-jobs-supported", a => y.Anahtar(a, "completed", "not-completed"));
        A("pwg-raster-document-resolution-supported", a => y.Cozunurluk(a, 203)); A("pwg-raster-document-type-supported", a => y.Anahtar(a, "sgray_8")); A("pwg-raster-document-sheet-back", a => y.Anahtar(a, "normal"));
        A("media-bottom-margin-supported", a => y.Sayi(a, 0)); A("media-top-margin-supported", a => y.Sayi(a, 0));
        A("media-left-margin-supported", a => y.Sayi(a, 500)); A("media-right-margin-supported", a => y.Sayi(a, 500));
        A("media-source-supported", a => y.Anahtar(a, "main-roll")); A("media-type-supported", a => y.Anahtar(a, "continuous"));
        A("media-size-supported", a => y.Koleksiyon(a, [.. Kagitlar.Select(k => (Action<IppYazar>)(b => b.Uye("x-dimension", 0x21, IppYazar.B(k.En)).Uye("y-dimension", 0x21, IppYazar.B(k.Boy))))]));
        A("media-col-supported", a => y.Anahtar(a, "media-size", "media-bottom-margin", "media-left-margin", "media-right-margin", "media-top-margin", "media-source", "media-type"));

        T("copies-default", a => y.Sayi(a, 1)); T("copies-supported", a => y.Aralik(a, 1, 50));
        T("finishings-default", a => y.Sira(a, 3)); T("finishings-supported", a => y.Sira(a, 3));
        T("media-default", a => y.Anahtar(a, Kagitlar[0].Ad)); T("media-supported", a => y.Anahtar(a, [.. Kagitlar.Select(k => k.Ad)])); T("media-ready", a => y.Anahtar(a, [.. Kagitlar.Select(k => k.Ad)]));
        T("media-col-default", a => y.Koleksiyon(a, b => Boyut(b, Kagitlar[0]))); T("media-col-ready", a => y.Koleksiyon(a, [.. Kagitlar.Select(k => (Action<IppYazar>)(b => Boyut(b, k)))]));
        T("orientation-requested-default", a => y.Sira(a, 3)); T("orientation-requested-supported", a => y.Sira(a, 3, 4));
        T("output-bin-default", a => y.Anahtar(a, "face-up")); T("output-bin-supported", a => y.Anahtar(a, "face-up"));
        T("print-color-mode-default", a => y.Anahtar(a, "monochrome")); T("print-color-mode-supported", a => y.Anahtar(a, "monochrome", "auto"));
        T("print-content-optimize-default", a => y.Anahtar(a, "auto")); T("print-content-optimize-supported", a => y.Anahtar(a, "auto"));
        T("print-quality-default", a => y.Sira(a, 4)); T("print-quality-supported", a => y.Sira(a, 3, 4, 5));
        T("print-scaling-default", a => y.Anahtar(a, "auto")); T("print-scaling-supported", a => y.Anahtar(a, "auto", "fit", "none"));
        T("printer-resolution-default", a => y.Cozunurluk(a, 203)); T("printer-resolution-supported", a => y.Cozunurluk(a, 203));
        T("sides-default", a => y.Anahtar(a, "one-sided")); T("sides-supported", a => y.Anahtar(a, "one-sided"));

        foreach (var (g, ad, yaz) in l) if (istenen is null || istenen.Contains(ad) || istenen.Contains(g) || istenen.Contains("all")) yaz(ad);
        if (istenen?.Contains("media-col-database") == true) y.Koleksiyon("media-col-database", [.. Kagitlar.Select(k => (Action<IppYazar>)(b => Boyut(b, k)))]);
    }
}
