using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Sistem;
using MiniYazici.Core.Yazici;
namespace MiniYazici.Sayfalar;

public partial class IsSayfasi : UserControl
{
    readonly Dictionary<BaskiIsi, (Border Kart, TextBlock Durum, StackPanel Dugme)> _kart = [];

    public IsSayfasi()
    {
        InitializeComponent(); this.Cevir(); var a = App.Ayar;
        Tur.Secili = (int)a.IpTuru; Davranis.Secili = (int)a.IsDavranisi; En.Secili = (int)a.KagitEni; Koyuluk.Deger = a.FisKoyulugu; Sigdir.IsChecked = a.SatirSigdir; Cizgi.IsChecked = a.KesimCizgisi; Ince.IsChecked = a.InceGuclendir; Ip.Text = a.SanalIp;
        Kur.SimgeVer("\uEA18", Dil.T("Kur"));
        Tur.Secildi += i => { a.IpTuru = (IpTuru)i; a.Kaydet(); _ = App.Yon.AgiUygula(); Yenile(); };
        Davranis.Secildi += i => { a.IsDavranisi = (IsDavranisi)i; a.Kaydet(); Yenile(); }; En.Secildi += i => { a.KagitEni = (KagitEni)i; a.Kaydet(); };
        Koyuluk.Oynadi += () => { a.FisKoyulugu = (int)Koyuluk.Deger; a.Kaydet(); }; Sigdir.Checked += (_, _) => { a.SatirSigdir = true; a.Kaydet(); }; Sigdir.Unchecked += (_, _) => { a.SatirSigdir = false; a.Kaydet(); }; Cizgi.Checked += (_, _) => { a.KesimCizgisi = true; a.Kaydet(); }; Cizgi.Unchecked += (_, _) => { a.KesimCizgisi = false; a.Kaydet(); };
        Tasarruf.Checked += (_, _) => { a.KagitTasarrufu = true; a.Kaydet(); }; Tasarruf.Unchecked += (_, _) => { a.KagitTasarrufu = false; a.Kaydet(); };
        Ince.Checked += (_, _) => { a.InceGuclendir = true; a.Kaydet(); }; Ince.Unchecked += (_, _) => { a.InceGuclendir = false; a.Kaydet(); };
        Ac.Click += (_, _) => App.Pencere.ModDegistir(Mod.Is);
        Kopyala.Click += (_, _) => { try { Clipboard.SetText(AdresYazi.Text); App.Pencere.Bildir(Dil.T("IP adresi kopyalandı.")); } catch (System.Runtime.InteropServices.COMException) { } };
        Oner.Click += (_, _) => Oner.Dene(Bul);
        Kur.Click += (_, _) => Kur.Dene(async () =>
        {
            if (Ip.Text.Trim() == "") await Bul();
            if (!IPAddress.TryParse(Ip.Text.Trim(), out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || ip.ToString() != Ip.Text.Trim()) throw new YaziciException(Dil.T("Geçerli bir IP yaz, örneğin 192.168.1.240."));
            if (Ag.Birincil(a.SanalIp)?.Ip.Equals(ip) == true) throw new YaziciException(Dil.F("{0} zaten bilgisayarın kendi adresi. Boş bir adres seç ya da yukarıdan \"Bilgisayar\" seçeneğini kullan.", ip));
            if (!(YoneticiIsleri.KuruluIp == ip.ToString() && Ag.BuBilgisayarda(ip.ToString()))) // kuruluysa yeniden izin isteme
                await YoneticiIsleri.Calistir("ip-ekle", ip.ToString());
            a.SanalIp = ip.ToString(); a.Kaydet(); await App.Yon.AgiUygula(); App.Pencere.Bildir(Dil.F("Sanal IP hazır: {0}", ip));
        });
        Kaldir.Click += (_, _) => Kaldir.Dene(async () => { await YoneticiIsleri.Calistir("ip-kaldir", "duvar-kapat"); a.SanalIp = ""; a.Kaydet(); Ip.Text = ""; await App.Yon.AgiUygula(); });
        Duvar.IsChecked = a.DuvarAcik;
        void DuvarDegis(bool ac) { if (ac != a.DuvarAcik) Duvar.Dene(async () => // reddedilince eski haline döner, o dönüş buraya takılmaz
        {
            try { if (ac) await YoneticiIsleri.Calistir("duvar-ac", (App.Yon.HedefIp() ?? throw new YaziciException(Dil.T("Önce yazıcının adresini kur."))).ToString(), a.IsPortu.ToString()); else await YoneticiIsleri.Calistir("duvar-kapat"); a.DuvarAcik = ac; a.Kaydet(); }
            catch { Duvar.IsChecked = !ac; throw; }
        }); }
        Duvar.Checked += (_, _) => DuvarDegis(true); Duvar.Unchecked += (_, _) => DuvarDegis(false);
        foreach (var (ad, uret) in Ornekler.Hepsi) { var b = new Button { Content = Dil.T(ad), Margin = new(3) }; b.Click += (_, _) => b.Dene(() => Gonder(uret(), Dil.T(ad))); Ornek.Children.Add(b); }
        App.Yon.IsEklendi += i => { if (i.Kaynak == "İş") Dispatcher.BeginInvoke(() => KartEkle(i)); };
        App.Yon.Degisti += () => Dispatcher.BeginInvoke(Yenile); IsVisibleChanged += (_, _) => Yenile();
    }

    async Task Bul()
    {
        var ag = Ag.Birincil(App.Ayar.SanalIp) ?? throw new YaziciException(Dil.T("Ağ bağlantısı yok. Önce Wi-Fi'ye ya da kabloya bağlan."));
        Ip.Text = (await Ag.BosAdresBul(ag))?.ToString() ?? throw new YaziciException(Dil.T("Boş adres bulunamadı, elle yazabilirsin."));
    }

    static async Task Gonder(byte[] v, string ad)
    {
        if (App.Yon.AgYazicisi.Adres is not { } u) { App.Yon.FisGeldi(v, ad); return; } // iş modu kapalıyken doğrudan
        using var c = new TcpClient(); await c.ConnectAsync(u).WaitAsync(TimeSpan.FromSeconds(4)); await c.GetStream().WriteAsync(v);
    }

    void Yenile()
    {
        if (!IsVisible) return; Tasarruf.IsChecked = App.Ayar.KagitTasarrufu; if (Ip.Text == "" && !Ip.IsKeyboardFocused) Ip.Text = App.Ayar.SanalIp;
        var y = App.Yon; var u = y.AgYazicisi.Adres; bool isModu = App.Ayar.Mod == Mod.Is;
        Isik.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, u is not null ? "VurguKoyu" : isModu ? "Hata" : "Soluk");
        DurumBaslik.Text = u is not null ? Dil.T("Yazıcı ağda hazır") : isModu ? Dil.T("Yazıcı ağda görünmüyor") : Dil.T("İş modu kapalı");
        AdresKap.Visibility = u is null ? Visibility.Collapsed : Visibility.Visible; Ac.Visibility = isModu ? Visibility.Collapsed : Visibility.Visible;
        if (u is not null) { AdresYazi.Text = u.Address.ToString(); PortYazi.Text = $"Port {u.Port} (ESC/POS, RAW)"; }
        DurumNot.Text = u is null ? (isModu ? y.AgHatasi : Dil.T("Açınca yazıcı, iş sitesinin fiş gönderebileceği bir ağ yazıcısı olur.")) : y.Baglanti.Durum == BaglantiDurumu.Bagli ? "" : Dil.T("Yazıcı Bluetooth'a bağlı değil; gelen fişler bağlanınca basılır.");
        DurumNot.Visibility = DurumNot.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        SanalKap.Visibility = App.Ayar.IpTuru == IpTuru.Sanal ? Visibility.Visible : Visibility.Collapsed; Duvar.Visibility = App.Ayar.IpTuru == IpTuru.YalnizBuBilgisayar ? Visibility.Collapsed : Visibility.Visible;
        TurNot.Text = App.Ayar.IpTuru switch { IpTuru.Sanal => Dil.T("Yazıcının ağda kendi sabit adresi olur. Kurarken bir kez yönetici izni istenir."), IpTuru.Bilgisayar => Dil.T("Bilgisayarın kendi IP'si kullanılır; modem IP'yi değiştirirse sitede yeniden eklemen gerekir."), _ => Dil.T("127.0.0.1. Yalnızca bu bilgisayardaki programlar yazdırabilir.") };
        DavranisNot.Text = App.Ayar.IsDavranisi switch { IsDavranisi.HemenBas => Dil.T("Fişler sırayla kağıda basılır."), IsDavranisi.OnceSor => Dil.T("Her fiş için onayın beklenir."), _ => Dil.T("Kağıt harcanmaz, fiş yalnızca burada görünür.") };
        foreach (var i in _kart.Keys) KartYenile(i);
    }

    void KartEkle(BaskiIsi i)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new());
        var k = new Kagit { Olcek = 0.62, Margin = new(0, 0, 16, 0), Kaynak = i.Veri.Onizleme().BitmapYap() }; g.Children.Add(k);
        var p = new StackPanel(); Grid.SetColumn(p, 1); g.Children.Add(p);
        p.Children.Add(new TextBlock { Text = i.Ad, FontWeight = FontWeights.SemiBold, FontSize = 14, TextWrapping = TextWrapping.Wrap });
        p.Children.Add(new TextBlock { Text = Dil.F("{0:HH:mm:ss}, {1:N0} bayt, {2:0} mm", i.Zaman, i.Ham?.Length ?? 0, i.Veri.BoyMm), Style = (Style)FindResource("Not"), Margin = new(0, 3, 0, 3) });
        var d = new TextBlock { TextWrapping = TextWrapping.Wrap }; p.Children.Add(d);
        if (i.Uyarilar.Count > 0) { var t = new TextBlock { Text = string.Join("\n", i.Uyarilar), TextWrapping = TextWrapping.Wrap, FontSize = 12.5 }; t.SetResourceReference(ForegroundProperty, "Uyari"); p.Children.Add(new Border { Style = (Style)FindResource("UyariKutusu"), Child = t }); }
        var dg = new StackPanel { Margin = new(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left }; p.Children.Add(dg);
        var b = new Border { Style = (Style)FindResource("Kart"), Margin = new(0, 0, 0, 12), Child = g }; Gelen.Children.Insert(0, b); _kart[i] = (b, d, dg);
        while (Gelen.Children.Count > 30) { var s = (Border)Gelen.Children[^1]; Gelen.Children.RemoveAt(Gelen.Children.Count - 1); _kart.Remove(_kart.First(x => x.Value.Kart == s).Key); }
        Yok.Visibility = Visibility.Collapsed; Sayac.Text = Dil.F("{0} fiş", _kart.Count); KartYenile(i);
    }

    void KartYenile(BaskiIsi i)
    {
        var (_, d, dg) = _kart[i]; d.Text = i.DurumYazisi(); d.SetResourceReference(TextBlock.ForegroundProperty, i.Durum == IsDurumu.Hata ? "Hata" : "Soluk");
        if (dg.Tag is IsDurumu e && e == i.Durum) return;
        dg.Tag = i.Durum; dg.Children.Clear();
        void D(string s, bool ana, Action a) { var b = new Button { Content = s, Margin = new(0, 0, 0, 6), MinWidth = 120 }; if (ana) b.Style = (Style)FindResource("Ana"); b.Click += (_, _) => a(); dg.Children.Add(b); }
        if (i.Durum is IsDurumu.OnayBekliyor or IsDurumu.Ekranda) D(Dil.T("Bas"), true, () => App.Yon.Onayla(i));
        if (i.Durum is IsDurumu.Bitti or IsDurumu.Hata or IsDurumu.Iptal) D(Dil.T("Yeniden bas"), false, () => App.Yon.Ekle(new BaskiIsi { Ad = i.Ad, Kaynak = "İş", Veri = i.Veri, Koyuluk = App.Ayar.FisKoyulugu, Ham = i.Ham, Metin = i.Metin, Uyarilar = i.Uyarilar }));
        if (i.Suruyor) D(Dil.T("İptal"), false, () => App.Yon.IptalEt(i));
    }
}
