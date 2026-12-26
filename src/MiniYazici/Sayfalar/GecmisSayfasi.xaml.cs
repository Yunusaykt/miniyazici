using System.Windows;
using System.Windows.Controls;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Sistem;
namespace MiniYazici.Sayfalar;

public partial class GecmisSayfasi : UserControl
{
    GecmisKaydi? _k;
    public GecmisSayfasi()
    {
        InitializeComponent(); this.Cevir();
        IsVisibleChanged += (_, _) => { if (IsVisible) Doldur(); }; App.Yon.IsBitti += _ => Dispatcher.BeginInvoke(() => { if (IsVisible) Doldur(); });
        Ara.TextChanged += (_, _) => { AraYazi.Visibility = Ara.Text == "" ? Visibility.Visible : Visibility.Collapsed; Doldur(); }; Liste.SelectionChanged += (_, _) => Goster((Liste.SelectedItem as ListBoxItem)?.Tag as GecmisKaydi);
        Bas.Click += (_, _) => { var k = _k!; Bas.Dene(async () => AnaSayfa.YenidenBas(k, await Task.Run(() => Gecmis.VeriYap(k)))); };
        Png.Click += (_, _) => Kopyala(_k!.Resim, Dil.T("PNG resmi") + "|*.png", ".png"); Ham.Click += (_, _) => Kopyala(_k!.HamVeri, Dil.T("ESC/POS verisi") + "|*.bin", ".bin");
        Sil.Click += (_, _) => { Gecmis.Sil(_k!.Id); Doldur(); };
        Hepsi.Click += (_, _) => { if (MessageBox.Show(App.Pencere, Dil.T("Geçmişteki tüm kayıtlar silinsin mi? Bu geri alınamaz."), "Mini Yazıcı", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { foreach (var k in Gecmis.Oku()) Gecmis.Sil(k.Id); Doldur(); } };
    }

    static void Kopyala(string f, string filtre, string uz)
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = filtre, FileName = "mini-yazici-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + uz };
        if (d.ShowDialog(App.Pencere) == true) try { File.Copy(f, d.FileName, true); App.Pencere.Bildir(Dil.T("Kaydedildi.")); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Pencere.Bildir(Dil.F("Kaydedilemedi: {0}", e.Message), true); }
    }

    public void Sec(string id) { Doldur(); Liste.SelectedItem = Liste.Items.Cast<ListBoxItem>().FirstOrDefault(i => ((GecmisKaydi)i.Tag).Id == id); (Liste.SelectedItem as ListBoxItem)?.BringIntoView(); }

    void Doldur()
    {
        var sec = _k?.Id; Liste.Items.Clear(); var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        foreach (var k in Gecmis.Oku().Where(k => Ara.Text == "" || tr.IndexOf(k.Ad + "\n" + k.Metin, Ara.Text, System.Globalization.CompareOptions.IgnoreCase) >= 0))
        {
            var p = new StackPanel(); p.Children.Add(new TextBlock { Text = k.Ad, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            p.Children.Add(new TextBlock { Text = $"{Yardim.ZamanYaz(k.Zaman)}, {Dil.T(k.Kaynak)}, {Dil.T(k.Sonuc)}", Style = (Style)FindResource("Not"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap });
            var i = new ListBoxItem { Content = p, Tag = k }; System.Windows.Automation.AutomationProperties.SetName(i, k.Ad); Liste.Items.Add(i); if (k.Id == sec) Liste.SelectedItem = i;
        }
        Yok.Visibility = Liste.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed; if (Liste.SelectedItem is null) Goster(null);
    }

    void Goster(GecmisKaydi? k)
    {
        _k = k; Ayrinti.Visibility = k is null ? Visibility.Collapsed : Visibility.Visible; SecYazi.Visibility = k is null && Liste.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed; if (k is null) return;
        try
        {
            var r = GriResim.Yukle(k.Resim); Onizleme.Kaynak = r.BitmapYap(); Ad.Text = k.Ad;
            Bilgi.Text = Dil.F("{0:d MMMM yyyy HH:mm}\nKaynak: {1}\nUzunluk: {2:0} mm\nKoyuluk: %{3}\nSonuç: {4}", k.Zaman, Dil.T(k.Kaynak), r.Boy / 8.0, k.Koyuluk, Dil.T(k.Sonuc));
            Ham.Visibility = File.Exists(k.HamVeri) ? Visibility.Visible : Visibility.Collapsed; UyariKap.Visibility = k.Uyarilar.Count > 0 ? Visibility.Visible : Visibility.Collapsed; UyariYazi.Text = string.Join("\n", k.Uyarilar);
        }
        catch (Exception e) when (e is IOException or NotSupportedException) { App.Pencere.Bildir(Dil.T("Kayıt açılamadı."), true); }
    }
}
