using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Yazici;

namespace MiniYazici;

/// <summary>Sol tarafta düzenleme alanı olan sayfaların ortak tabanı. Önizleme ve baskı <see cref="BaskiEkrani"/>'nda.</summary>
public abstract class DuzenSayfasi : UserControl
{
    public event Action? Degisti;
    protected void Yenile() { if (IsInitialized) Degisti?.Invoke(); }
    public abstract string IsAdi { get; }
    /// <summary>Basılacak parçalar (çoğu sayfada tek). Boş liste: henüz basılacak bir şey yok.</summary>
    public abstract Task<List<GriResim>> Uret();
    /// <summary>Boşken önizleme yerinde görünen yönlendirme.</summary>
    public abstract string BosYazi { get; }
    public virtual int Esik => 150;
    public virtual void Gosterildi() { }
}

public static class Yardim
{
    /// <summary>XAML'deki Türkçe yazıları seçili dile çevirir. InitializeComponent'ten hemen sonra çağrılır.</summary>
    public static void Cevir(this FrameworkElement kok)
    {
        if (!Dil.Ceviri) return;
        void Gez(object o)
        {
            if (o is not FrameworkElement f) return;
            if (f.ToolTip is string i) f.ToolTip = Dil.T(i);
            if (System.Windows.Automation.AutomationProperties.GetName(f) is { Length: > 0 } a) System.Windows.Automation.AutomationProperties.SetName(f, Dil.T(a));
            switch (f)
            {
                case Ayarli y: y.Ad = Dil.T(y.Ad); return;
                case Bolmeli b: b.Secenekler = string.Join("|", b.Secenekler.Split('|').Select(Dil.T)); return;
                case TextBlock t: if (t.Text.Length > 0) t.Text = Dil.T(t.Text); return;
                case HeaderedContentControl { Header: string h } e: e.Header = Dil.T(h); break;
                case ContentControl { Content: string s } c: c.Content = Dil.T(s); return;
            }
            foreach (var c in LogicalTreeHelper.GetChildren(f).Cast<object>().ToList()) Gez(c);
        }
        Gez(kok);
    }

    /// <summary>Yüzde yazımı dile göre değişir: %79 ya da 79%.</summary>
    public static string Yuzde(double d) => Dil.F("%{0:0}", d);

    public static TextBlock Simge(string kod, double boy = 16) => new() { Text = kod, FontFamily = (FontFamily)Application.Current.Resources["Ikon"], FontSize = boy, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Düğmeye simge ve yazı koyar; ekran okuyucu için adını da verir.</summary>
    public static void SimgeVer(this Button b, string kod, string yazi) { b.Content = SimgeYazi(kod, yazi); System.Windows.Automation.AutomationProperties.SetName(b, yazi); }

    public static object SimgeYazi(string kod, string yazi)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        var s = Simge(kod, 15); s.Margin = new(0, 0, 8, 0); p.Children.Add(s);
        p.Children.Add(new TextBlock { Text = yazi, VerticalAlignment = VerticalAlignment.Center });
        return p;
    }

    public static string DurumYazisi(this BaskiIsi i) => i.Durum switch
    {
        IsDurumu.OnayBekliyor => Dil.T("Onay bekliyor"), IsDurumu.Sirada => i.Aciklama == "" ? Dil.T("Sırada") : i.Aciklama, IsDurumu.Basiliyor => Dil.F("Basılıyor %{0:0} {1}", i.Ilerleme * 100, i.Aciklama).Trim(), _ => Dil.T(i.Aciklama)
    };

    /// <summary>Hata verebilecek düğme işini çalıştırır, hatayı kullanıcıya gösterir.</summary>
    public static async void Dene(this FrameworkElement d, Func<Task> f)
    {
        d.IsEnabled = false;
        try { await f(); }
        catch (OperationCanceledException) { }
        catch (Exception e) { App.Gunluk("Hata: " + e); App.Pencere.Bildir(e is YaziciException ? e.Message : Dil.F("İşlem yapılamadı: {0}", e.Message), hata: true); }
        finally { d.IsEnabled = true; }
    }

    public static string ZamanYaz(DateTime t) => t.Date == DateTime.Today ? Dil.T("Bugün") + " " + t.ToString("HH:mm") : t.Date == DateTime.Today.AddDays(-1) ? Dil.T("Dün") + " " + t.ToString("HH:mm") : t.ToString("d MMM HH:mm");
}

/// <summary>Bölmeli seçim çubuğu: etiketlerden biri seçilir.</summary>
public sealed class Bolmeli : Border
{
    readonly System.Windows.Controls.Primitives.UniformGrid _g = new() { Rows = 1 };
    static int _no;
    readonly string _grup = "g" + ++_no;
    public event Action<int>? Secildi;
    bool _sessiz;

    public Bolmeli() { Child = _g; SetResourceReference(StyleProperty, "BolmeKabi"); }

    public string Secenekler
    {
        get => string.Join("|", _g.Children.Cast<RadioButton>().Select(r => r.Content));
        set
        {
            _g.Children.Clear();
            foreach (var s in value.Split('|'))
            {
                var r = new RadioButton { Content = s, GroupName = _grup }; r.SetResourceReference(StyleProperty, "Bolme");
                int i = _g.Children.Count; r.Checked += (_, _) => { if (!_sessiz) Secildi?.Invoke(i); };
                _g.Children.Add(r);
            }
        }
    }

    public int Secili
    {
        get => _g.Children.Cast<RadioButton>().ToList().FindIndex(r => r.IsChecked == true);
        set { _sessiz = true; if (value >= 0 && value < _g.Children.Count) ((RadioButton)_g.Children[value]).IsChecked = true; _sessiz = false; }
    }

    public void IpucuVer(params string[] s) { for (int i = 0; i < s.Length && i < _g.Children.Count; i++) ((RadioButton)_g.Children[i]).ToolTip = s[i]; }
}

/// <summary>Başlık + değer + kaydırıcı.</summary>
public sealed class Ayarli : StackPanel
{
    readonly TextBlock _ad = new() { FontSize = 12.5, FontWeight = FontWeights.SemiBold }, _deger = new() { FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Right };
    readonly Slider _s = new();
    public event Action? Oynadi;

    public Ayarli()
    {
        Margin = new(0, 10, 0, 0);
        var g = new Grid(); g.Children.Add(_ad); g.Children.Add(_deger); Children.Add(g); Children.Add(_s);
        _deger.SetResourceReference(TextBlock.ForegroundProperty, "Soluk");
        _s.ValueChanged += (_, _) => { Yaz(); Oynadi?.Invoke(); };
        _s.MouseDoubleClick += (_, _) => Deger = Varsayilan;
        System.Windows.Automation.AutomationProperties.SetLabeledBy(_s, _ad);
    }
    void Yaz() => _deger.Text = Birim == "%" ? Yardim.Yuzde(_s.Value) : (_s.Value > 0 && Arti ? "+" : "") + _s.Value.ToString("0") + Birim;
    public string Ad { get => _ad.Text; set => _ad.Text = value; }
    public string Birim { get; set { field = value; Yaz(); } } = "";
    public bool Arti { get; set; }
    public double EnAz { get => _s.Minimum; set => _s.Minimum = value; }
    public double EnCok { get => _s.Maximum; set => _s.Maximum = value; }
    public double Adim { get => _s.TickFrequency; set { _s.TickFrequency = value; _s.SmallChange = value; _s.LargeChange = value * 5; } }
    public double Varsayilan { get; set { field = value; Deger = value; } }
    public double Deger { get => _s.Value; set { _s.Value = value; Yaz(); } }
}

/// <summary>Kağıt şeridi görünümü: 48 mm baskı alanı, iki yanda 5 mm boşluk.</summary>
public sealed class Kagit : Border
{
    readonly Image _i = new() { Stretch = Stretch.Uniform };
    public Kagit()
    {
        Background = Brushes.White; VerticalAlignment = VerticalAlignment.Top; HorizontalAlignment = HorizontalAlignment.Center; SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(_i, BitmapScalingMode.HighQuality);
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.16, Color = Color.FromRgb(20, 60, 50) };
        Child = _i; Olcek = 0.8;
    }
    public double Olcek { get; set { field = value; _i.Width = 384 * value; Padding = new(40 * value, 14, 40 * value, 14); } }
    public ImageSource? Kaynak { get => _i.Source; set => _i.Source = value; }
}
