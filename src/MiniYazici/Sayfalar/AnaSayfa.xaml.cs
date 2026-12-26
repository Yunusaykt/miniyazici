using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Sistem;
using MiniYazici.Core.Yazici;
namespace MiniYazici.Sayfalar;

public partial class AnaSayfa : UserControl
{
    public AnaSayfa()
    {
        InitializeComponent(); this.Cevir();
        foreach (var (ad, simge, not) in new[] { ("Resim", "\uEB9F", "Fotoğraf, ekran alıntısı"), ("Belge", "\uE8A5", "PDF, Word, Excel"), ("Metin", "\uE8D2", "Not, liste, etiket"), ("QR ve barkod", "\uED14", "Bağlantı, Wi-Fi"), ("Çizim", "\uE70F", "Elle çiz, bas") })
        {
            var p = new StackPanel(); var s = Yardim.Simge(simge, 26); s.HorizontalAlignment = HorizontalAlignment.Left; s.SetResourceReference(ForegroundProperty, "VurguKoyu"); p.Children.Add(s);
            p.Children.Add(new TextBlock { Text = Dil.T(ad), FontWeight = FontWeights.SemiBold, FontSize = 14.5, Margin = new(0, 12, 0, 2) });
            p.Children.Add(new TextBlock { Text = Dil.T(not), Style = (Style)FindResource("Not"), FontSize = 12 });
            var b = new Button { Content = p, Padding = new(16), Margin = new(6, 0, 6, 0), HorizontalContentAlignment = HorizontalAlignment.Left, BorderThickness = new(1) };
            b.SetResourceReference(BackgroundProperty, "Yuzey"); b.SetResourceReference(BorderBrushProperty, "Kenar"); System.Windows.Automation.AutomationProperties.SetName(b, Dil.T(ad));
            b.Click += (_, _) => App.Pencere.Git(ad); Kutular.Children.Add(b);
        }
        Sinama.Click += (_, _) => DenemeBas();
        Tekrar.Click += (_, _) => Tekrar.Dene(async () => { if (Gecmis.Oku().FirstOrDefault() is { } k) YenidenBas(k, await Task.Run(() => Gecmis.VeriYap(k))); });
        App.Yon.Degisti += () => Dispatcher.BeginInvoke(Ust); App.Yon.IsBitti += _ => Dispatcher.BeginInvoke(Alt);
        IsVisibleChanged += (_, _) => { if (IsVisible) { Ust(); Alt(); } };
    }

    public static void YenidenBas(GecmisKaydi k, BaskiVerisi v) => App.Yon.Ekle(new BaskiIsi { Ad = k.Ad, Kaynak = k.Kaynak, Veri = v, Koyuluk = k.Koyuluk, Ham = File.Exists(k.HamVeri) ? File.ReadAllBytes(k.HamVeri) : null, Metin = k.Metin, Uyarilar = k.Uyarilar });

    public static void DenemeBas()
    {
        var y = Cizici.Ciz(new FisYazar().Hiza(1).Kalin(true).Boyut(2, 2).Satir("Mini Yazıcı").Boyut(1, 1).Kalin(false).SatirT("Deneme sayfası").Satir(DateTime.Now.ToString("dd.MM.yyyy HH:mm")).Cizgi().Satir("ç ğ ı i ö ş ü  Ç Ğ I İ Ö Ş Ü").Bitir()).Resim;
        var g = new GriResim(384, 60); for (int i = 0; i < 384 * 60; i++) g.Px[i] = (byte)(i % 384 * 255 / 383);
        App.Yon.Ekle(new BaskiIsi { Ad = Dil.T("Deneme sayfası"), Kaynak = "Ev", Koyuluk = App.Ayar.Koyuluk, Veri = BaskiVerisi.Olustur(App.Yon.Boslukla(GriResim.AltAlta([y, g])), App.Ayar.Kalite, Noktalama.FloydSteinberg) });
    }

    void Ust()
    {
        if (!IsVisible) return;
        var b = App.Yon.Baglanti; var d = b.SonDurum; bool bagli = b.Durum == BaglantiDurumu.Bagli;
        Selam.Text = !bagli ? Dil.T("Yazıcını bağlayalım") : d?.Hata != YaziciHatasi.Yok ? d!.HataMetni : Dil.T("Yazdırmaya hazır");
        Ozet.Text = bagli ? Dil.F("{0} bağlı. Pil %{1}, sıcaklık {2} °C. 58 mm kağıt, 48 mm baskı genişliği.", b.Bilgi?.Ad, d?.Pil, d?.Sicaklik) : App.Yon.Araniyor || b.Durum == BaglantiDurumu.Baglaniyor ? Dil.T("Yazıcı aranıyor…") : (App.Yon.BaglantiHatasi is { Length: > 0 } h ? h + " " : "") + Dil.T("Yazıcıyı aç; program onu kendiliğinden bulur.");
    }

    void Alt()
    {
        if (!IsVisible) return;
        var l = Gecmis.Oku(); Sonlar.Children.Clear(); SonYok.Visibility = l.Count == 0 ? Visibility.Visible : Visibility.Collapsed; Tekrar.IsEnabled = l.Count > 0;
        foreach (var k in l.Take(6))
        {
            var r = new BitmapImage(); r.BeginInit(); r.CacheOption = BitmapCacheOption.OnLoad; r.DecodePixelWidth = 220; r.UriSource = new Uri(k.Resim); r.EndInit();
            var p = new StackPanel { Width = 132 };
            p.Children.Add(new Border { Height = 110, Background = System.Windows.Media.Brushes.White, CornerRadius = new(8), ClipToBounds = true, Child = new Image { Source = r, Stretch = System.Windows.Media.Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Margin = new(8) } });
            p.Children.Add(new TextBlock { Text = k.Ad, FontWeight = FontWeights.SemiBold, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(0, 9, 0, 1) });
            p.Children.Add(new TextBlock { Text = $"{Yardim.ZamanYaz(k.Zaman)}, {Dil.T(k.Kaynak)}", Style = (Style)FindResource("Not"), FontSize = 12 });
            var b = new Button { Content = p, Padding = new(12), Margin = new(6, 0, 6, 10), ToolTip = Dil.T("Geçmişte aç"), BorderThickness = new(1) }; b.SetResourceReference(BackgroundProperty, "Yuzey"); b.SetResourceReference(BorderBrushProperty, "Kenar"); System.Windows.Automation.AutomationProperties.SetName(b, k.Ad);
            b.Click += (_, _) => { App.Pencere.Git("Geçmiş"); App.Pencere.Sayfa<GecmisSayfasi>().Sec(k.Id); }; Sonlar.Children.Add(b);
        }
    }
}
