using System.Windows;
using System.Windows.Controls;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Yazici;

namespace MiniYazici;

public partial class BaskiEkrani : UserControl
{
    readonly DuzenSayfasi _s;
    List<BaskiVerisi> _veri = [];
    int _surum; bool _hazir; double _olcek = 0.8;

    public BaskiEkrani(DuzenSayfasi s)
    {
        InitializeComponent(); this.Cevir();
        _s = s; Editor.Content = s; Bos.Text = s.BosYazi;
        Yazdir.SimgeVer("\uE749", Dil.T("Yazdır"));
        KaliteSec.IpucuVer(Dil.T("En çabuk; fotoğrafta desen belirgin"), Dil.T("Günlük kullanım"), Dil.T("Keskin ve ayrıntılı; fotoğraf için"));
        KaliteSec.Secili = (int)App.Ayar.Kalite; Koyuluk.Deger = App.Ayar.Koyuluk; Bosluk.Deger = App.Ayar.SonBosluk; Nokta.SelectedIndex = 0;
        KaliteSec.Secildi += k => { App.Ayar.Kalite = (Kalite)k; App.Ayar.Kaydet(); Yenile(); };
        Koyuluk.Oynadi += () => { App.Ayar.Koyuluk = (int)Koyuluk.Deger; };
        Bosluk.Oynadi += () => { App.Ayar.SonBosluk = (int)Bosluk.Deger; Yenile(); };
        Nokta.SelectionChanged += (_, _) => Yenile();
        Tasarruf.IsChecked = App.Ayar.KagitTasarrufu; Tasarruf.Checked += (_, _) => { App.Ayar.KagitTasarrufu = true; Yenile(); }; Tasarruf.Unchecked += (_, _) => { App.Ayar.KagitTasarrufu = false; Yenile(); };
        Kucult.Click += (_, _) => Olcekle(-0.1); Buyut.Click += (_, _) => Olcekle(0.1);
        Yazdir.Click += (_, _) => Bas(); Kaydet.Click += (_, _) => Disari();
        s.Degisti += Yenile;
        _hazir = true;
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { App.Ayar.Kaydet(); return; }
            KaliteSec.Secili = (int)App.Ayar.Kalite; Koyuluk.Deger = App.Ayar.Koyuluk; Bosluk.Deger = App.Ayar.SonBosluk; Tasarruf.IsChecked = App.Ayar.KagitTasarrufu;
            s.Gosterildi(); Yenile();
        };
    }

    void Olcekle(double d) { _olcek = Math.Clamp(_olcek + d, 0.3, 1.6); foreach (Kagit k in Kagitlar.Children) k.Olcek = _olcek; }

    async void Yenile()
    {
        if (!_hazir || !IsVisible) return;
        int s = ++_surum;
        KaliteNot.Text = App.Ayar.Kalite switch { Kalite.Hizli => Dil.T("Taslak ve not için."), Kalite.Normal => Dil.T("Yazı ve resim için dengeli."), _ => Dil.T("Fotoğrafta ayrıntıyı ve karşıtlığı artırır.") };
        await Task.Delay(70);
        if (s != _surum) return;
        try
        {
            var p = await _s.Uret();
            if (s != _surum) return;
            var (k, n, e) = (App.Ayar.Kalite, (Noktalama)Math.Max(0, Nokta.SelectedIndex), _s.Esik);
            var (v, r) = await Task.Run(() =>
            {
                var l = p.Select(x => BaskiVerisi.Olustur(App.Yon.Boslukla(x), k, n, e, guclendir: App.Ayar.InceGuclendir)).ToList();
                return (l, l.Select(x => x.Onizleme().BitmapYap()).ToList());
            });
            if (s != _surum) return;
            _veri = v; Goster(r);
        }
        catch (Exception x) { if (s != _surum) return; _veri = []; Goster([]); Bos.Text = x is YaziciException or ArgumentException ? x.Message : Dil.F("Önizleme hazırlanamadı: {0}", x.Message); }
    }

    void Goster(List<System.Windows.Media.Imaging.BitmapSource> r)
    {
        while (Kagitlar.Children.Count > r.Count) Kagitlar.Children.RemoveAt(Kagitlar.Children.Count - 1);
        while (Kagitlar.Children.Count < r.Count) Kagitlar.Children.Add(new Kagit { Olcek = _olcek, Margin = new(6, 0, 6, 0) });
        for (int i = 0; i < r.Count; i++) ((Kagit)Kagitlar.Children[i]).Kaynak = r[i];
        bool bos = r.Count == 0;
        if (bos) Bos.Text = _s.BosYazi;
        Bos.Visibility = bos ? Visibility.Visible : Visibility.Collapsed; AltCubuk.Visibility = bos ? Visibility.Collapsed : Visibility.Visible;
        Yazdir.IsEnabled = Kaydet.IsEnabled = !bos;
        double mm = _veri.Sum(v => v.BoyMm);
        Olcu.Text = _veri.Count > 1 ? Dil.F("{0} şerit, toplam {1:0.#} cm", _veri.Count, mm / 10) : $"48 × {mm:0} mm";
        bool koyu = _veri.Any(v => v.BoyMm > 60 && v.Doluluk() > 0.5);
        UyariKap.Visibility = koyu ? Visibility.Visible : Visibility.Collapsed;
        UyariYazi.Text = Dil.T("Uzun ve çok koyu bir baskı. Yazıcı ısınıp duraklayabilir; koyuluğu azaltmak iyi olur.");
    }

    public void Bas()
    {
        if (_veri.Count == 0) return;
        for (int i = 0; i < _veri.Count; i++)
            App.Yon.Ekle(new BaskiIsi { Ad = _veri.Count > 1 ? $"{_s.IsAdi} ({i + 1}/{_veri.Count})" : _s.IsAdi, Kaynak = "Ev", Veri = _veri[i], Koyuluk = App.Ayar.Koyuluk, Kopya = (int)Kopya.Deger });
        App.Ayar.Kaydet();
    }

    void Disari()
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = Dil.T("PNG resmi") + "|*.png", FileName = string.Concat(_s.IsAdi.Split(Path.GetInvalidFileNameChars())) + ".png" };
        if (d.ShowDialog(App.Pencere) != true) return;
        try { GriResim.AltAlta([.. _veri.Select(v => v.Onizleme())]).PngKaydet(d.FileName); App.Pencere.Bildir(Dil.T("Resim kaydedildi.")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Pencere.Bildir(Dil.F("Kaydedilemedi: {0}", e.Message), true); }
    }
}
