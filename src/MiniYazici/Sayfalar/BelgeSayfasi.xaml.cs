using MiniYazici.Core.Goruntu;
namespace MiniYazici.Sayfalar;

public partial class BelgeSayfasi : DuzenSayfasi
{
    BelgeOkuyucu? _b; string _ad = Dil.T("Belge");
    readonly Dictionary<(int, bool, bool, string), GriResim?> _onbellek = [];
    public BelgeSayfasi()
    {
        InitializeComponent(); this.Cevir();
        Sec.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = Dil.T("Belgeler") + "|*.pdf;*.docx;*.doc;*.rtf;*.odt;*.xlsx;*.xls;*.csv;*.pptx;*.ppt|" + Dil.T("Tüm dosyalar") + "|*.*" };
            if (d.ShowDialog(App.Pencere) == true) Sec.Dene(() => Ac(d.FileName));
        };
        Sayfalar.TextChanged += (_, _) => Yenile(); Kalin.Oynadi += Yenile;
        foreach (var c in new[] { Kenar, Yan, Cizgi }) { c.Checked += (_, _) => Yenile(); c.Unchecked += (_, _) => Yenile(); }
    }

    public async Task Ac(string yol)
    {
        DosyaAdi.Text = Dil.T("Açılıyor…");
        try
        {
            var b = await BelgeOkuyucu.Ac(yol);
            _b?.Dispose(); _b = b; _onbellek.Clear(); _ad = Path.GetFileName(yol);
            Sayfalar.Text = ""; SayfaNot.Text = Dil.F("{0} sayfa", b.SayfaSayisi); Araclar.IsEnabled = true;
        }
        finally { DosyaAdi.Text = _b is null ? Dil.T("Belge açılamadı") : _ad; }
        Yenile();
    }

    public override string IsAdi => _ad;
    public override string BosYazi => _b is null ? Dil.T("Bir belge seç ya da buraya sürükle.") : Dil.T("Seçilen sayfalar boş.");
    public override int Esik => 165;

    static List<int> Coz(string s, int n)
    {
        if (string.IsNullOrWhiteSpace(s)) return [.. Enumerable.Range(0, n)];
        var l = new List<int>();
        foreach (var p in s.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var a = p.Split('-', StringSplitOptions.TrimEntries);
            if (!int.TryParse(a[0], out int x) || !int.TryParse(a[^1] == "" ? n.ToString() : a[^1], out int y) || x < 1 || y > n || x > y) throw new ArgumentException(Dil.F("Sayfa aralığı anlaşılmadı. 1 ile {0} arasında, örneğin \"1-3, 5\" yaz.", n));
            l.AddRange(Enumerable.Range(x - 1, y - x + 1));
        }
        return l;
    }

    public override async Task<List<GriResim>> Uret()
    {
        if (_b is not { } b) return [];
        var (kirp, yan, cizgi, kalin) = (Kenar.IsChecked == true, Yan.IsChecked == true, Cizgi.IsChecked == true, (int)Kalin.Deger);
        var p = new List<GriResim>();
        var secim = Coz(Sayfalar.Text, b.SayfaSayisi); var ortak = secim.Take(60).ToList(); var ad = string.Join(",", ortak);
        foreach (int i in secim)
        {
            if (!_onbellek.TryGetValue((i, kirp, yan, ad), out var s)) _onbellek[(i, kirp, yan, ad)] = s = await b.Sayfa(i, kirp, yan, ortak);
            if (s is not null) p.Add(s);
        }
        if (p.Count == 0) return [];
        return await Task.Run(() =>
        {
            var l = new List<GriResim>();
            foreach (var s in p)
            {
                if (l.Count > 0) { var c = new GriResim(BaskiVerisi.En, 33); if (cizgi) for (int x = 0; x < c.En; x++) if (x / 6 % 2 == 0) c[x, 16] = 0; l.Add(c); }
                l.Add(s.Ayarla(-kalin / 2, kalin));
            }
            return new List<GriResim> { GriResim.AltAlta(l) };
        });
    }
}
