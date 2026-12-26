using System.IO.Pipes;
using System.Windows;
using Microsoft.Win32;
using MiniYazici.Core.Sistem;
using MiniYazici.Core.Yazici;
using WF = System.Windows.Forms;

namespace MiniYazici;

public partial class App : Application
{
    /// <summary>Aynı anda tek kopya çalışır. Ayrı ayar klasörüyle açılan deneme kopyası bunun dışındadır.</summary>
    static readonly string Kimlik = "MiniYazici.TekKopya" + (Environment.GetEnvironmentVariable("MINIYAZICI_KLASOR") is { Length: > 0 } ? ".Deneme" : "");
    static Mutex? _tek;
    public static Ayarlar Ayar { get; private set; } = new();
    public static Yonetici Yon { get; private set; } = null!;
    public static MainWindow Pencere { get; private set; } = null!;
    public static bool KoyuTema { get; private set; }
    WF.NotifyIcon? _tepsi;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Ayar = Ayarlar.Yukle(); Dil.Kur(Ayar.Dil);
        if (e.Args.Length > 1 && e.Args[0] == "--yonetici") { Environment.Exit(YoneticiIsleri.Ana(e.Args)); return; }

        if (e.Args.Contains("--baslangic-ac")) { Baslangicta(true); Shutdown(); return; }
        _tek = new Mutex(true, Kimlik, out bool ilk);
        for (int i = 0; !ilk && e.Args.Contains("--yeniden") && i < 150; i++) { _tek.Dispose(); Thread.Sleep(100); _tek = new Mutex(true, Kimlik, out ilk); } // eski kopya kapanana dek bekle
        if (!ilk || e.Args.Contains("--kapat")) { if (!ilk) DigerineGonder(e.Args); Shutdown(); return; }

        DispatcherUnhandledException += (_, x) => { Gunluk("HATA " + x.Exception); x.Handled = true; Pencere?.Bildir(Dil.F("Bir şeyler ters gitti: {0}", x.Exception.Message), hata: true); };
        TaskScheduler.UnobservedTaskException += (_, x) => { Gunluk("ARKA PLAN " + x.Exception); x.SetObserved(); };

        TemaUygula();
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(TemaUygula);
        Yon = new Yonetici(Ayar);
        Yon.Gunluk += Gunluk;
        Pencere = new MainWindow();
        TepsiKur();
        Yon.IsEklendi += i => Dispatcher.BeginInvoke(() => { if (i.Durum == IsDurumu.OnayBekliyor) Balon(Dil.T("Onay bekleyen baskı"), i.Ad); });
        Yon.IsBitti += i => Dispatcher.BeginInvoke(() => { if (i.Durum == IsDurumu.Hata) Balon(Dil.T("Baskı yarıda kaldı"), i.Ad + "\n" + i.Aciklama); else if (i.Durum == IsDurumu.Bitti && i.Kaynak != "Ev" && !Pencere.IsVisible) Balon(Dil.T("Basıldı"), i.Ad); });
        Yon.Baslat();
        _ = PipeDinle();
        if (!e.Args.Contains("--tepside")) Goster();
        await Pencere.DosyaAc(e.Args.Where(a => !a.StartsWith("--")).ToArray());
    }

    // ---------- tek kopya ----------
    static void DigerineGonder(string[] a)
    {
        try
        {
            using var p = new NamedPipeClientStream(".", Kimlik, PipeDirection.Out); p.Connect(3000);
            using var y = new StreamWriter(p); if (a.Contains("--kapat")) y.WriteLine("--kapat"); foreach (var s in a.Where(s => !s.StartsWith("--"))) y.WriteLine(Path.GetFullPath(s));
        }
        catch (Exception e) when (e is IOException or TimeoutException) { }
    }

    async Task PipeDinle()
    {
        while (true)
        {
            try
            {
                using var p = new NamedPipeServerStream(Kimlik, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await p.WaitForConnectionAsync();
                using var o = new StreamReader(p); var l = (await o.ReadToEndAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (l.Contains("--kapat")) { Kapat(); return; }
                Goster(); await Pencere.DosyaAc(l);
            }
            catch (IOException) { await Task.Delay(500); }
        }
    }

    public static void Goster()
    {
        Pencere.Show();
        if (Pencere.WindowState == WindowState.Minimized) Pencere.WindowState = WindowState.Normal;
        Pencere.Activate();
    }

    // ---------- tepsi ----------
    void TepsiKur()
    {
        using var s = GetResourceStream(new Uri("Varlik/simge.ico", UriKind.Relative)).Stream;
        var m = new WF.ContextMenuStrip();
        m.Items.Add(Dil.T("Aç"), null, (_, _) => Goster());
        m.Items.Add(Dil.T("Ev / iş modunu değiştir"), null, (_, _) => Pencere.ModDegistir(Ayar.Mod == Mod.Ev ? Mod.Is : Mod.Ev));
        m.Items.Add(new WF.ToolStripSeparator());
        m.Items.Add(Dil.T("Çıkış"), null, (_, _) => Kapat());
        _tepsi = new WF.NotifyIcon { Icon = new System.Drawing.Icon(s), Text = "Mini Yazıcı", Visible = true, ContextMenuStrip = m };
        _tepsi.MouseClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) Goster(); };
        _tepsi.BalloonTipClicked += (_, _) => Goster();
    }

    public void TepsiYazisi(string s) { if (_tepsi is not null) _tepsi.Text = s.Length > 120 ? s[..120] : s; }
    public void Balon(string b, string m) { if (Ayar.Bildirimler) _tepsi?.ShowBalloonTip(4000, b, m.Length == 0 ? " " : m, WF.ToolTipIcon.None); }

    public async void Kapat()
    {
        if (_tepsi is not null) _tepsi.Visible = false;
        Ayar.Kaydet(); Pencere.GercektenKapat = true; Pencere.Close();
        await Yon.DisposeAsync(); Shutdown();
    }

    /// <summary>Programı kapatıp yeniden açar (dil değişince).</summary>
    public void YenidenBaslat() { System.Diagnostics.Process.Start(Environment.ProcessPath!, "--yeniden"); Kapat(); }

    // ---------- tema ----------
    public static void TemaUygula()
    {
        bool sistemKoyu = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        KoyuTema = Ayar.Tema == Tema.Koyu || Ayar.Tema == Tema.Sistem && sistemKoyu;
        var d = Current.Resources.MergedDictionaries;
        d[0] = new ResourceDictionary { Source = new Uri($"Tema/{(KoyuTema ? "Koyu" : "Acik")}.xaml", UriKind.Relative) };
        Pencere?.BaslikRengi();
    }

    // ---------- Windows ile başlat ----------
    const string RunYolu = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool BaslangictaMi { get { using var k = Registry.CurrentUser.OpenSubKey(RunYolu); return k?.GetValue("MiniYazici") is not null; } }
    public static void Baslangicta(bool ac)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunYolu);
        if (ac) k.SetValue("MiniYazici", $"\"{Environment.ProcessPath}\" --tepside"); else k.DeleteValue("MiniYazici", false);
    }

    static readonly Lock GunlukKilidi = new();
    public static string GunlukYolu => Path.Combine(Ayarlar.Klasor, "gunluk.txt");
    public static void Gunluk(string s)
    {
        lock (GunlukKilidi)
            try
            {
                Directory.CreateDirectory(Ayarlar.Klasor);
                if (File.Exists(GunlukYolu) && new FileInfo(GunlukYolu).Length > 2 << 20) File.Move(GunlukYolu, GunlukYolu + ".eski", true);
                File.AppendAllText(GunlukYolu, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {s}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
