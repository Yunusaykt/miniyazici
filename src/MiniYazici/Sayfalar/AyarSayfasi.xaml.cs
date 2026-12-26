using System.Diagnostics;
using System.Windows.Controls;
using MiniYazici.Core.Sistem;
namespace MiniYazici.Sayfalar;

public partial class AyarSayfasi : UserControl
{
    public AyarSayfasi()
    {
        InitializeComponent(); this.Cevir(); var a = App.Ayar;
        TemaSec.Secili = (int)a.Tema; TemaSec.Secildi += i => { a.Tema = (Tema)i; a.Kaydet(); App.TemaUygula(); };
        DilSec.Secili = (int)a.Dil;
        DilSec.Secildi += i =>
        {
            a.Dil = (DilSecimi)i; a.Kaydet();
            if (App.Yon.Isler.Any(x => x.Suruyor)) App.Pencere.Bildir(Dil.T("Bekleyen baskı var. Dil, program yeniden açılınca değişecek."));
            else ((App)System.Windows.Application.Current).YenidenBaslat();
        };
        CtrlKur.SimgeVer("\uEA18", Dil.T("Windows'a ekle"));
        CtrlKur.Click += (_, _) => CtrlKur.Dene(async () => { a.CtrlP = true; a.Kaydet(); App.Yon.CtrlPUygula(); await YoneticiIsleri.Calistir("yazici-ekle"); App.Yon.VarsayilaniKoru(isGeldi: true); await Yenile(); App.Pencere.Bildir(Dil.T("\"Mini Yazıcı\" artık Ctrl+P listesinde.")); });
        CtrlKaldir.Click += (_, _) => CtrlKaldir.Dene(async () => { await YoneticiIsleri.Calistir("yazici-kaldir"); a.CtrlP = false; a.Kaydet(); App.Yon.CtrlPUygula(); await Yenile(); });
        void Bag(CheckBox c, bool v, Action<bool> yaz) { c.IsChecked = v; c.Checked += (_, _) => { yaz(true); a.Kaydet(); }; c.Unchecked += (_, _) => { yaz(false); a.Kaydet(); }; }
        Bag(CtrlSor, a.CtrlPOnceSor, v => a.CtrlPOnceSor = v); Bag(Koru, a.VarsayilaniKoru, v => a.VarsayilaniKoru = v); Bag(Oto, a.OtomatikBaglan, v => a.OtomatikBaglan = v); Bag(Baslangic, App.BaslangictaMi, App.Baslangicta); Bag(Tepsi, a.TepsiyeKucult, v => a.TepsiyeKucult = v); Bag(Bildirim, a.Bildirimler, v => a.Bildirimler = v);
        Sinir.Deger = a.GecmisSiniri; Sinir.Oynadi += () => { a.GecmisSiniri = (int)Sinir.Deger; a.Kaydet(); };
        Klasor.Click += (_, _) => { Directory.CreateDirectory(Gecmis.Klasor); Process.Start("explorer.exe", $"\"{Ayarlar.Klasor}\""); };
        GunlukAc.Click += (_, _) => { if (File.Exists(App.GunlukYolu)) Process.Start(new ProcessStartInfo(App.GunlukYolu) { UseShellExecute = true }); };
        Site.Click += (_, _) => Process.Start(new ProcessStartInfo("https://aykuttech.web.app/") { UseShellExecute = true });
        Surum.Text = "Mini Yazıcı " + typeof(App).Assembly.GetName().Version?.ToString(3);
        IsVisibleChanged += async (_, _) => { if (IsVisible) { Baslangic.IsChecked = App.BaslangictaMi; await Yenile(); } };
    }

    async Task Yenile()
    {
        bool kurulu = await Task.Run(YoneticiIsleri.YaziciKuruluMu);
        CtrlNot.Text = App.Yon.CtrlPHatasi is { Length: > 0 } h ? h : kurulu ? Dil.T("Kurulu. Word, Chrome gibi programlarda Ctrl+P'ye basıp \"Mini Yazıcı\"yı seç. Program arka planda açık olmalı.") : Dil.T("Henüz kurulu değil. Eklersen her programdan Ctrl+P ile bu yazıcıya basabilirsin.");
        CtrlKur.Visibility = kurulu ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible; CtrlKaldir.Visibility = kurulu ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }
}
