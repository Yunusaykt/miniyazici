using MiniYazici.Core.Goruntu;
namespace MiniYazici.Sayfalar;

public partial class ResimSayfasi : DuzenSayfasi
{
    GriResim? _r; string _ad = Dil.T("Resim"); int _don; bool _ayna;
    public ResimSayfasi()
    {
        InitializeComponent(); this.Cevir(); Poster.Secili = 0;
        Sec.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = Dil.T("Resimler") + "|" + string.Join(";", BelgeOkuyucu.ResimUzantilari.Select(u => "*" + u)) + "|" + Dil.T("Tüm dosyalar") + "|*.*" };
            if (d.ShowDialog(App.Pencere) == true) Sec.Dene(() => { Ac(d.FileName); return Task.CompletedTask; });
        };
        Pano.Click += (_, _) => { if (!App.Pencere.Yapistir()) App.Pencere.Bildir(Dil.T("Panoda resim yok. Bir resmi kopyalayıp yeniden dene.")); };
        Sola.Click += (_, _) => { _don = (_don + 270) % 360; Yenile(); }; Saga.Click += (_, _) => { _don = (_don + 90) % 360; Yenile(); }; Ayna.Click += (_, _) => { _ayna = !_ayna; Yenile(); };
        foreach (var a in new[] { Parlaklik, Karsitlik, Netlik, Boyut, KUst, KAlt, KSol, KSag }) a.Oynadi += Yenile;
        foreach (var c in new[] { Ters, Kenar }) { c.Checked += (_, _) => Yenile(); c.Unchecked += (_, _) => Yenile(); } Poster.Secildi += _ => Yenile();
        Sifirla.Click += (_, _) => { Sifir(); Yenile(); };
    }

    void Sifir() { _don = 0; _ayna = false; foreach (var a in new[] { Parlaklik, Karsitlik, Netlik, KUst, KAlt, KSol, KSag }) a.Deger = 0; Boyut.Deger = 100; Ters.IsChecked = Kenar.IsChecked = false; Poster.Secili = 0; }

    public void Ac(string yol) { try { Koy(GriResim.Yukle(yol), Path.GetFileName(yol)); } catch (Exception e) when (e is NotSupportedException or FileFormatException) { throw new Core.Yazici.YaziciException(Dil.T("Bu resim biçimi açılamadı.")); } }
    public void Koy(GriResim r, string ad) { _r = r; _ad = ad; Sifir(); DosyaAdi.Text = $"{ad}  ({r.En}×{r.Boy})"; Araclar.IsEnabled = true; Yenile(); }

    public override string IsAdi => _ad;
    public override string BosYazi => Dil.T("Bir resim seç, buraya sürükle ya da Ctrl+V ile yapıştır.");
    public override int Esik => 128;

    public override Task<List<GriResim>> Uret()
    {
        if (_r is null) return Task.FromResult(new List<GriResim>());
        var (r, don, ayna, p, k, n, boyut, ters, kenar, serit) = (_r, _don, _ayna, (int)Parlaklik.Deger, (int)Karsitlik.Deger, (int)Netlik.Deger, Boyut.Deger, Ters.IsChecked == true, Kenar.IsChecked == true, Poster.Secili + 1);
        var (ku, ka, ks, kg) = (KUst.Deger / 100, KAlt.Deger / 100, KSol.Deger / 100, KSag.Deger / 100);
        return Task.Run(() =>
        {
            var g = r.Dondur(don); if (ayna) g = g.AynaCevir();
            if (ku + ka + ks + kg > 0) g = g.Kirp((int)(ks * g.En), (int)(ku * g.Boy), (int)Math.Max(1, (1 - ks - kg) * g.En), (int)Math.Max(1, (1 - ku - ka) * g.Boy));
            if (kenar) g = g.BeyaziKirp() ?? g;
            int en = Math.Max(8, (int)(BaskiVerisi.En * serit * boyut / 100)), boy = Math.Max(1, (int)Math.Round((double)g.Boy * en / g.En));
            if (boy > 24000) throw new ArgumentException(Dil.T("Resim bu genişlikte 3 metreden uzun çıkıyor. Genişliği azalt ya da kırp."));
            g = g.Olcekle(en, boy).Ayarla(p, k, ters, n);
            if (serit == 1) return [g.Yerlestir(BaskiVerisi.En)];
            g = g.Yerlestir(BaskiVerisi.En * serit);
            return Enumerable.Range(0, serit).Select(i => g.Kirp(i * BaskiVerisi.En, 0, BaskiVerisi.En, g.Boy)).ToList();
        });
    }
}
