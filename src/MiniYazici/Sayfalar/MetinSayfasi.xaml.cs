using System.Windows.Controls;
using System.Windows.Media;
using MiniYazici.Core.Goruntu;
namespace MiniYazici.Sayfalar;

public partial class MetinSayfasi : DuzenSayfasi
{
    static readonly (string Ad, Func<string> Metin)[] Sablonlar =
    [
        ("Hazır şablon seç", () => ""),
        ("Yapılacaklar", () => Dil.F("# Yapılacaklar\n{0:d MMMM dddd}\n---\n[ ] \n[ ] \n[ ] \n[ ] \n[ ] ", DateTime.Now)),
        ("Alışveriş listesi", () => Dil.T("# Alışveriş\n---\n[ ] Süt\n[ ] Ekmek\n[ ] Yumurta\n[ ] Meyve\n[ ] ")),
        ("Haftalık plan", () => Dil.T("# Bu hafta") + "\n" + string.Join("\n", new[] { "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar" }.Select(g => $"---\n{Dil.T(g)}\n "))),
        ("Kargo etiketi", () => Dil.T("GÖNDEREN\nAd Soyad\nTelefon\n---\n# ALICI\n# Ad Soyad\nMahalle, sokak, no\nİlçe / İl\nTelefon")),
        ("Not", () => Dil.F("# Not\n{0:d MMMM yyyy HH:mm}\n---\n", DateTime.Now)),
        ("İlaç takibi", () => Dil.T("# İlaç takibi\n---\n[ ] Sabah\n[ ] Öğle\n[ ] Akşam\n[ ] Gece"))
    ];

    public MetinSayfasi()
    {
        InitializeComponent(); this.Cevir();
        foreach (var s in Sablonlar) Sablon.Items.Add(Dil.T(s.Ad));
        Sablon.SelectedIndex = 0;
        Sablon.SelectionChanged += (_, _) => { if (Sablon.SelectedIndex > 0) { Yazi.Text = Sablonlar[Sablon.SelectedIndex].Metin(); Sablon.SelectedIndex = 0; Yazi.Focus(); Yazi.CaretIndex = Yazi.Text.Length; } };
        var kurulu = Fonts.SystemFontFamilies.Select(f => f.Source).ToHashSet();
        foreach (var f in new[] { "Segoe UI", "Arial", "Calibri", "Verdana", "Georgia", "Times New Roman", "Consolas", "Courier New", "Comic Sans MS", "Segoe Print", "Segoe Script", "Ink Free", "Impact", "Bahnschrift" }.Where(kurulu.Contains))
            Tip.Items.Add(new ComboBoxItem { Content = f, FontFamily = new FontFamily(f) });
        Tip.SelectedIndex = 0; Hiza.Secili = 0;
        Yazi.TextChanged += (_, _) => Yenile(); Tip.SelectionChanged += (_, _) => Yenile(); Punto.Oynadi += Yenile; Aralik.Oynadi += Yenile; Hiza.Secildi += _ => Yenile();
        void Anahtar(object g, System.Windows.RoutedEventArgs e) { Punto.IsEnabled = Aralik.IsEnabled = Hiza.IsEnabled = Afis.IsChecked != true; Yenile(); }
        foreach (var c in new[] { Kalin, Italik, Afis }) { c.Checked += Anahtar; c.Unchecked += Anahtar; }
    }

    public void MetinAc(string s) => Yazi.Text = s.Length > 20000 ? s[..20000] : s;
    public override string IsAdi { get { var s = Yazi.Text.Split('\n').Select(x => x.Trim('#', ' ', '\r', '-', '[', ']')).FirstOrDefault(x => x.Length > 0) ?? Dil.T("Metin"); return s.Length > 40 ? s[..40] + "…" : s; } }
    public override string BosYazi => Dil.T("Soldaki kutuya yazmaya başla ya da hazır bir şablon seç.");
    public override Task<List<GriResim>> Uret()
    {
        var r = MetinCizici.Ciz(Yazi.Text, new((string)((ComboBoxItem)Tip.SelectedItem).Content, Punto.Deger, Kalin.IsChecked == true, Italik.IsChecked == true, Hiza.Secili, Aralik.Deger / 100, Afis.IsChecked == true));
        return Task.FromResult<List<GriResim>>(r is null ? [] : [r]);
    }
}
