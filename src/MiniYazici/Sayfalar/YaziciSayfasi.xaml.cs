using System.Windows;
using System.Windows.Controls;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Yazici;
namespace MiniYazici.Sayfalar;

public partial class YaziciSayfasi : UserControl
{
    public YaziciSayfasi()
    {
        InitializeComponent(); this.Cevir();
        App.Yon.Degisti += () => Dispatcher.BeginInvoke(Doldur); IsVisibleChanged += (_, _) => Doldur();
        Ileri.Click += (_, _) => Ileri.Dene(() => App.Yon.KagitSur((int)Mm.Deger)); Geri.Click += (_, _) => Geri.Dene(() => App.Yon.KagitSur(-(int)Mm.Deger));
        Sinama.Click += (_, _) => AnaSayfa.DenemeBas();
        Koyuluklar.Click += (_, _) =>
        {
            foreach (int k in new[] { 25, 50, 75, 100 })
            {
                var r = new GriResim(384, 96); r.Yapistir(Cizici.Ciz(new FisYazar().Satir(Dil.F("Koyuluk %{0}", k) + "  Aa Çç Ğğ 123").Bitir()).Resim, 0, 0);
                for (int y = 36; y < 88; y++) for (int x = 0; x < 384; x++) r[x, y] = (byte)(x < 60 ? 0 : (x - 60) * 255 / 323);
                App.Yon.Ekle(new BaskiIsi { Ad = Dil.F("Koyuluk %{0}", k), Kaynak = "Ev", Koyuluk = k, Veri = BaskiVerisi.Olustur(r, Kalite.Normal, Noktalama.FloydSteinberg) });
            }
        };
        AraDugme.Click += (_, _) => AraDugme.Dene(async () =>
        {
            Bulunan.Children.Clear(); AraNot.Text = Dil.T("Aranıyor…");
            var l = await Baglanti.Ara(TimeSpan.FromSeconds(6)); AraNot.Text = l.Count == 0 ? Dil.T("Yazıcı bulunamadı. Bağlı olan yazıcı listede görünmez.") : Dil.F("{0} yazıcı bulundu.", l.Count);
            foreach (var y in l)
            {
                var b = new Button { Content = Dil.F("{0}   {1}   (sinyal {2} dBm)", y.Ad, y.AdresMetni, y.Sinyal), HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new(0, 6, 0, 0) };
                b.Click += (_, _) => b.Dene(() => App.Yon.Baglan(y.Adres)); Bulunan.Children.Add(b);
            }
        });
    }

    void Doldur()
    {
        if (!IsVisible) return;
        var b = App.Yon.Baglanti; var d = b.SonDurum; bool bagli = b.Durum == BaglantiDurumu.Bagli; Ileri.IsEnabled = Geri.IsEnabled = bagli;
        Tablo.Children.Clear(); Tablo.RowDefinitions.Clear(); Tablo.ColumnDefinitions.Clear(); Tablo.ColumnDefinitions.Add(new() { Width = new(140) }); Tablo.ColumnDefinitions.Add(new());
        foreach (var (a, v) in new (string, string)[]
        {
            (Dil.T("Bağlantı"), bagli ? Dil.T("Bağlı (Bluetooth LE)") : Dil.T("Bağlı değil")), (Dil.T("Durum"), !bagli || d is null ? "-" : d.Hata == YaziciHatasi.Yok ? Dil.T("Hazır") : d.HataMetni), (Dil.T("Pil"), bagli && d is not null ? Yardim.Yuzde(d.Pil) : "-"), (Dil.T("Sıcaklık"), bagli && d is not null ? $"{d.Sicaklik} °C" : "-"),
            ("Model", b.Bilgi?.Ad ?? "MXW01"), (Dil.T("Yazılım"), b.Bilgi?.Surum ?? "-"), (Dil.T("Bluetooth adresi"), b.Bilgi?.Adres ?? (App.Ayar.YaziciAdresi is { Length: > 0 } s ? s : "-")), (Dil.T("Kağıt"), Dil.T("58 mm termal rulo")), (Dil.T("Baskı genişliği"), Dil.T("48 mm, 384 nokta (203 dpi)")), (Dil.T("Renk"), Dil.T("Siyah beyaz (16 gri ton isteğe bağlı)"))
        })
        {
            Tablo.RowDefinitions.Add(new()); int n = Tablo.RowDefinitions.Count - 1;
            var x = new TextBlock { Text = a, Style = (Style)FindResource("Not"), Margin = new(0, 5, 0, 5) }; var y = new TextBlock { Text = v, TextWrapping = TextWrapping.Wrap, Margin = new(0, 5, 0, 5) };
            Grid.SetRow(x, n); Grid.SetRow(y, n); Grid.SetColumn(y, 1); Tablo.Children.Add(x); Tablo.Children.Add(y);
        }
    }
}
