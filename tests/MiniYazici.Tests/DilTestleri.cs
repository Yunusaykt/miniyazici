using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MiniYazici.Core.Sistem;

/// <summary>Kaynaktaki her kullanıcı metninin çevirisi var mı? Yeni metin eklenip çeviri unutulursa burada kalır.</summary>
public class DilTestleri
{
    static string Kok([CallerFilePath] string f = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f)!, "..", "..", "src"));

    static IEnumerable<string> Dosyalar(string uz) => Directory.EnumerateFiles(Kok(), uz, SearchOption.AllDirectories).Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"));

    static bool Yazi(string s) => (s.Any(char.IsLetter) || s.Contains('%')) && !s.StartsWith("{Dynamic") && !s.StartsWith("{Static") && !s.StartsWith("{Template") && !s.StartsWith("{Binding") && !(s.Length == 1 && s[0] > '\uE000');

    static HashSet<string> Metinler()
    {
        var m = new HashSet<string>();
        foreach (var f in Dosyalar("*.xaml").Where(f => !f.Contains(@"\Tema\")))
        {
            var x = File.ReadAllText(f);
            foreach (Match a in Regex.Matches(x, @"\s(?:Text|Content|ToolTip|Ad|Header|AutomationProperties\.Name)=""([^""]*)""")) m.Add(WebUtility.HtmlDecode(a.Groups[1].Value));
            foreach (Match a in Regex.Matches(x, @"<ComboBoxItem>([^<]*)<")) m.Add(WebUtility.HtmlDecode(a.Groups[1].Value));
            foreach (Match a in Regex.Matches(x, @"Secenekler=""([^""]*)""")) m.UnionWith(a.Groups[1].Value.Split('|'));
        }
        foreach (var f in Dosyalar("*.cs"))
            foreach (Match a in Regex.Matches(File.ReadAllText(f), @"(?:Dil\.[TF]|SatirT|IkiUcT)\(""((?:[^""\\]|\\.)*)""")) m.Add(Regex.Unescape(a.Groups[1].Value));
        // Değişkenle çevrilenler: menü adları, kaynaklar, iş sonuçları, örnek fişler, metin şablonları
        m.UnionWith(["Ana sayfa", "Resim", "Belge", "Metin", "QR ve barkod", "Çizim", "İş modu", "Geçmiş", "Yazıcı", "Ayarlar", "Ev", "İş", "Basıldı", "İptal edildi", "Yalnızca ekranda"]);
        m.UnionWith(["Fotoğraf, ekran alıntısı", "PDF, Word, Excel", "Not, liste, etiket", "Bağlantı, Wi-Fi", "Elle çiz, bas"]);
        m.UnionWith(["Hazır şablon seç", "Yapılacaklar", "Alışveriş listesi", "Haftalık plan", "Kargo etiketi", "Not", "İlaç takibi", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar"]);
        m.UnionWith(MiniYazici.Core.EscPos.Ornekler.Hepsi.Select(o => o.Ad));
        return [.. m.Where(Yazi)];
    }

    /// <summary>İki dilde de aynı yazılanlar.</summary>
    static readonly HashSet<string> Ayni = ["Mini Yazıcı", "PDF, Word, Excel", "Normal", "HD", "Poster", "English", "Türkçe", "58 mm", "80 mm", "ç ğ ı i ö ş ü", "Ç Ğ I İ Ö Ş Ü", "aykuttech.web.app"];

    [Fact]
    public void HerMetninIngilizcesiVar()
    {
        var s = Dil.Sozluk("en"); var eksik = Metinler().Where(m => !Ayni.Contains(m) && !s.ContainsKey(m)).Order().ToList();
        if (Environment.GetEnvironmentVariable("EKSIK_METINLER") is { Length: > 0 } y) File.WriteAllText(y, System.Text.Json.JsonSerializer.Serialize(eksik, new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.True(eksik.Count == 0, "Diller/en.json içinde eksik: " + string.Join(" | ", eksik));
    }

    [Fact]
    public void KullanilmayanCeviriYok() { var m = Metinler(); Assert.All(Dil.Sozluk("en").Keys, k => Assert.Contains(k, m)); }

    [Fact]
    public void YerTutucularKorunur()
    {
        static string Y(string s) => string.Join(" ", Regex.Matches(s, @"\{\d[^}]*\}").Select(m => m.Value.Split(':')[0]).Order());
        Assert.All(Dil.Sozluk("en"), c => { Assert.Equal(Y(c.Key), Y(c.Value)); Assert.False(string.IsNullOrWhiteSpace(c.Value)); });
    }
}
