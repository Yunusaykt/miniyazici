using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Sistem;
using MiniYazici.Core.Yazici;
using MiniYazici.Sayfalar;

namespace MiniYazici;

public partial class MainWindow : Window
{
    readonly ResimSayfasi _resim = new(); readonly BelgeSayfasi _belge = new(); readonly MetinSayfasi _metin = new();
    readonly Dictionary<string, FrameworkElement> _sayfalar;
    readonly DispatcherTimer _bildirimSaati = new() { Interval = TimeSpan.FromSeconds(7) };
    int _bekleyenYenileme;
    public bool GercektenKapat { get; set; }

    static readonly (string Ad, string Simge)[] Menuler =
    [
        ("Ana sayfa", "\uE80F"), ("Resim", "\uEB9F"), ("Belge", "\uE8A5"), ("Metin", "\uE8D2"), ("QR ve barkod", "\uED14"), ("Çizim", "\uE70F"),
        ("İş modu", "\uE821"), ("Geçmiş", "\uE81C"), ("Yazıcı", "\uE749"), ("Ayarlar", "\uE713")
    ];

    public MainWindow()
    {
        InitializeComponent(); this.Cevir();
        _sayfalar = new()
        {
            ["Ana sayfa"] = new AnaSayfa(), ["Resim"] = new BaskiEkrani(_resim), ["Belge"] = new BaskiEkrani(_belge), ["Metin"] = new BaskiEkrani(_metin), ["QR ve barkod"] = new BaskiEkrani(new KodSayfasi()),
            ["Çizim"] = new BaskiEkrani(new CizimSayfasi()), ["İş modu"] = new IsSayfasi(), ["Geçmiş"] = new GecmisSayfasi(), ["Yazıcı"] = new YaziciSayfasi(), ["Ayarlar"] = new AyarSayfasi()
        };
        foreach (var (ad, s) in Menuler)
        {
            var i = new ListBoxItem { Content = Yardim.SimgeYazi(s, Dil.T(ad)), Tag = ad };
            System.Windows.Automation.AutomationProperties.SetName(i, Dil.T(ad));
            Menu.Items.Add(i);
            if (ad is "Çizim" or "Geçmiş") i.Margin = new(0, 1, 0, 14);
        }
        Menu.SelectionChanged += (_, _) => { if (Menu.SelectedItem is ListBoxItem { Tag: string ad }) Icerik.Content = _sayfalar[ad]; };
        Menu.SelectedIndex = App.Ayar.Mod == Mod.Is ? 6 : 0;
        ModSec.Secili = (int)App.Ayar.Mod; ModSec.Secildi += m => ModDegistir((Mod)m);
        BaglanDugme.Click += (_, _) => BaglanDugme.Dene(async () =>
        {
            if (App.Yon.Baglanti.Durum == BaglantiDurumu.Bagli) await App.Yon.Kes(); else await App.Yon.Baglan();
        });
        BildirimKapat.Click += (_, _) => Bildirim.Visibility = Visibility.Collapsed;
        _bildirimSaati.Tick += (_, _) => { _bildirimSaati.Stop(); Bildirim.Visibility = Visibility.Collapsed; };
        App.Yon.Degisti += () => { if (Interlocked.Exchange(ref _bekleyenYenileme, 1) == 0) Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _bekleyenYenileme = 0; Yenile(); }); };
        SourceInitialized += (_, _) => BaslikRengi();
        PreviewKeyDown += Kisayol;
        DragEnter += Surukle; DragOver += Surukle; DragLeave += (_, _) => Birak.Visibility = Visibility.Collapsed; Drop += Birakildi;
        Yenile();
    }

    public void Git(string ad) => Menu.SelectedItem = Menu.Items.Cast<ListBoxItem>().First(i => (string)i.Tag == ad);
    public T Sayfa<T>() where T : class => _sayfalar.Values.OfType<T>().First();

    public void ModDegistir(Mod m)
    {
        if (App.Ayar.Mod != m) { App.Ayar.Mod = m; App.Ayar.Kaydet(); _ = App.Yon.AgiUygula(); }
        ModSec.Secili = (int)m; Git(m == Mod.Is ? "İş modu" : "Ana sayfa");
    }

    // ---------- üst çubuk ve iş çubuğu ----------
    void Yenile()
    {
        var y = App.Yon; var d = y.Baglanti.SonDurum; bool bagli = y.Baglanti.Durum == BaglantiDurumu.Bagli;
        bool hata = bagli && d is not null && d.Hata != YaziciHatasi.Yok, araniyor = !bagli && (y.Araniyor || y.Baglanti.Durum == BaglantiDurumu.Baglaniyor);
        DurumYazi.Text = hata ? d!.HataMetni : bagli ? Dil.T("Bağlı") : araniyor ? Dil.T("Yazıcı aranıyor…") : Dil.T("Bağlı değil");
        DurumYazi.ToolTip = bagli ? null : y.BaglantiHatasi is { Length: > 0 } h ? h : null;
        Isik.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, hata ? "Hata" : bagli ? "VurguKoyu" : araniyor ? "Uyari" : "Soluk");
        PilKap.Visibility = bagli && d is not null ? Visibility.Visible : Visibility.Collapsed;
        if (d is not null) { PilYazi.Text = Yardim.Yuzde(d.Pil); PilSimge.Text = ((char)(0xE850 + Math.Clamp(d.Pil / 10, 0, 9))).ToString(); IsiYazi.Text = $"{d.Sicaklik} °C"; }
        BaglanDugme.Content = bagli ? Dil.T("Bağlantıyı kes") : Dil.T("Bağlan");
        ((App)Application.Current).TepsiYazisi($"Mini Yazıcı: {DurumYazi.Text}" + (bagli ? Dil.F(", pil %{0}", d?.Pil) : ""));

        var isler = y.Isler; var i = isler.LastOrDefault(x => x.Durum == IsDurumu.Basiliyor) ?? isler.LastOrDefault(x => x.Durum == IsDurumu.OnayBekliyor) ?? isler.LastOrDefault(x => x.Durum == IsDurumu.Sirada)
            ?? isler.FirstOrDefault(x => x.Durum == IsDurumu.Hata && (DateTime.Now - x.Zaman).TotalMinutes < 10 && !_gizlenen.Contains(x));
        IsCubugu.Visibility = i is null ? Visibility.Collapsed : Visibility.Visible;
        if (i is null) return;
        int kalan = isler.Count(x => x.Suruyor) - 1;
        IsAd.Text = i.Ad + (kalan > 0 ? Dil.F("  (+{0} iş daha)", kalan) : ""); IsDurum.Text = i.DurumYazisi(); IsIlerleme.Value = i.Ilerleme;
        IsIlerleme.Visibility = i.Durum == IsDurumu.Basiliyor ? Visibility.Visible : Visibility.Collapsed;
        var anahtar = (i, i.Durum);
        if (anahtar.Equals(IsDugmeler.Tag)) return;
        IsDugmeler.Tag = anahtar; IsDugmeler.Children.Clear();
        void D(string s, bool ana, Action a) { var b = new Button { Content = s, Margin = new(8, 0, 0, 0) }; if (ana) b.Style = (Style)FindResource("Ana"); b.Click += (_, _) => a(); IsDugmeler.Children.Add(b); }
        if (i.Durum == IsDurumu.OnayBekliyor) { D(Dil.T("Bas"), true, () => y.Onayla(i)); D(Dil.T("Vazgeç"), false, () => y.IptalEt(i)); }
        else if (i.Durum == IsDurumu.Hata) { D(Dil.T("Yeniden bas"), true, () => y.Onayla(i)); D(Dil.T("Kapat"), false, () => { _gizlenen.Add(i); Yenile(); }); }
        else D(Dil.T("İptal"), false, () => y.IptalEt(i));
    }
    readonly HashSet<BaskiIsi> _gizlenen = [];

    public void Bildir(string s, bool hata = false)
    {
        BildirimYazi.Text = s; BildirimYazi.SetResourceReference(TextBlock.ForegroundProperty, hata ? "Hata" : "Metin");
        Bildirim.SetResourceReference(Border.BackgroundProperty, hata ? "HataZemin" : "VurguAcik"); Bildirim.Visibility = Visibility.Visible;
        _bildirimSaati.Stop(); _bildirimSaati.Start();
    }

    // ---------- dosya, pano, kısayol ----------
    public async Task DosyaAc(string[] yollar)
    {
        foreach (var f in yollar.Where(File.Exists).Take(1))
            try
            {
                if (BelgeOkuyucu.BelgeMi(f)) { Git("Belge"); await _belge.Ac(f); }
                else if (BelgeOkuyucu.ResimMi(f)) { Git("Resim"); _resim.Ac(f); }
                else if (Path.GetExtension(f).ToLowerInvariant() is ".txt" or ".md" or ".log" or ".json" or ".xml" or ".ini") { Git("Metin"); _metin.MetinAc(await File.ReadAllTextAsync(f)); }
                else if (Path.GetExtension(f).ToLowerInvariant() is ".bin" or ".prn" or ".escpos") { Git("İş modu"); App.Yon.FisGeldi(await File.ReadAllBytesAsync(f), Dil.T("Dosya")); }
                else Bildir(Dil.T("Bu dosya türü desteklenmiyor. Programında açıp Ctrl+P ile \"Mini Yazıcı\"yı seçebilirsin."), true);
            }
            catch (Exception e) { App.Gunluk("Dosya: " + e); Bildir(e is YaziciException ? e.Message : Dil.F("Dosya açılamadı: {0}", e.Message), true); }
    }

    void Kisayol(object _, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        if (e.Key == Key.P && Icerik.Content is BaskiEkrani b) { b.Bas(); e.Handled = true; }
        else if (e.Key == Key.V && Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase) e.Handled = Yapistir();
    }

    public bool Yapistir()
    {
        try
        {
            if (Clipboard.ContainsFileDropList()) { _ = DosyaAc([.. Clipboard.GetFileDropList().Cast<string>()]); return true; }
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } r) { Git("Resim"); _resim.Koy(GriResim.Donustur(new System.Windows.Media.Imaging.FormatConvertedBitmap(r, PixelFormats.Bgr32, null, 0)), Dil.T("Pano resmi")); return true; }
            if (Clipboard.ContainsText()) { Git("Metin"); _metin.MetinAc(Clipboard.GetText()); return true; }
        }
        catch (COMException) { Bildir(Dil.T("Pano şu an başka bir program tarafından kullanılıyor, yeniden dene."), true); }
        return false;
    }

    void Surukle(object _, DragEventArgs e)
    {
        bool uygun = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = uygun ? DragDropEffects.Copy : DragDropEffects.None; Birak.Visibility = uygun ? Visibility.Visible : Visibility.Collapsed; e.Handled = true;
    }
    async void Birakildi(object _, DragEventArgs e) { Birak.Visibility = Visibility.Collapsed; if (e.Data.GetData(DataFormats.FileDrop) is string[] f) { Activate(); await DosyaAc(f); } }

    // ---------- pencere ----------
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    public void BaslikRengi()
    {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
        int koyu = App.KoyuTema ? 1 : 0; DwmSetWindowAttribute(h, 20, ref koyu, 4);
        var c = ((SolidColorBrush)Application.Current.Resources["Zemin"]).Color; int renk = c.R | c.G << 8 | c.B << 16; DwmSetWindowAttribute(h, 35, ref renk, 4);
    }

    bool _tepsiSoylendi;
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!GercektenKapat)
        {
            e.Cancel = true;
            if (App.Ayar.TepsiyeKucult) { Hide(); if (!_tepsiSoylendi) { _tepsiSoylendi = true; ((App)Application.Current).Balon(Dil.T("Mini Yazıcı arka planda çalışıyor"), Dil.T("Kapatmak için saat yanındaki simgeye sağ tıkla.")); } }
            else Dispatcher.BeginInvoke(((App)Application.Current).Kapat);
        }
        base.OnClosing(e);
    }
}
