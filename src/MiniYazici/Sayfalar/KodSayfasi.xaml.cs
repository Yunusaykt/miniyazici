using System.Windows;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Goruntu;
using ZXing;
using ZXing.QrCode.Internal;
namespace MiniYazici.Sayfalar;

public partial class KodSayfasi : DuzenSayfasi
{
    public KodSayfasi()
    {
        InitializeComponent(); this.Cevir();
        Tur.SelectionChanged += (_, _) => { A1.Text = A2.Text = A3.Text = ""; Alanlar(); Yenile(); };
        Tur.SelectedIndex = 0; Alanlar();
        foreach (var t in new[] { A1, A2, A3, Alt }) t.TextChanged += (_, _) => Yenile();
        Boyut.Oynadi += Yenile;
    }

    void Alanlar()
    {
        string[] e = Tur.SelectedIndex switch { 0 => [Dil.T("Bağlantı ya da metin")], 1 => [Dil.T("Ağ adı"), Dil.T("Parola (açık ağsa boş bırak)")], 2 => [Dil.T("Ad soyad"), Dil.T("Telefon"), Dil.T("E-posta")], 4 => [Dil.T("12 rakam (sonuncusu hesaplanır)")], 5 => [Dil.T("7 rakam (sonuncusu hesaplanır)")], _ => [Dil.T("Barkod içeriği")] };
        var et = new[] { E1, E2, E3 }; var al = new[] { A1, A2, A3 };
        for (int i = 0; i < 3; i++) { et[i].Text = i < e.Length ? e[i] : ""; et[i].Visibility = al[i].Visibility = i < e.Length ? Visibility.Visible : Visibility.Collapsed; System.Windows.Automation.AutomationProperties.SetName(al[i], et[i].Text); }
    }

    public override string IsAdi => Tur.SelectedIndex switch { 1 => Dil.F("Wi-Fi kartı: {0}", A1.Text), 2 => Dil.F("Kişi kartı: {0}", A1.Text), > 2 => Dil.F("Barkod {0}", A1.Text), _ => Dil.T("QR kod") };
    public override string BosYazi => Dil.T("Bilgileri yaz, kod burada belirsin.");
    public override Task<List<GriResim>> Uret()
    {
        if (string.IsNullOrWhiteSpace(A1.Text)) return Task.FromResult(new List<GriResim>());
        int en = (int)(BaskiVerisi.En * Boyut.Deger / 100); GriResim r;
        static string K(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"([\\;,:""])", @"\$1");
        if (Tur.SelectedIndex < 3)
        {
            var v = Tur.SelectedIndex switch
            {
                1 => $"WIFI:T:{(A2.Text == "" ? "nopass" : "WPA")};S:{K(A1.Text)};{(A2.Text == "" ? "" : $"P:{K(A2.Text)};")};",
                2 => $"BEGIN:VCARD\nVERSION:3.0\nN:{K(A1.Text)}\nFN:{K(A1.Text)}\n" + (A2.Text == "" ? "" : $"TEL:{A2.Text}\n") + (A3.Text == "" ? "" : $"EMAIL:{A3.Text}\n") + "END:VCARD",
                _ => A1.Text.Trim()
            };
            r = Kodlar.QrSigdir(v, en, ErrorCorrectionLevel.M);
        }
        else
        {
            var f = Tur.SelectedIndex switch { 4 => BarcodeFormat.EAN_13, 5 => BarcodeFormat.EAN_8, 6 => BarcodeFormat.CODE_39, _ => BarcodeFormat.CODE_128 };
            var s = A1.Text.Trim(); int gerek = f == BarcodeFormat.EAN_13 ? 12 : f == BarcodeFormat.EAN_8 ? 7 : 0;
            if (gerek > 0 && (!s.All(char.IsAsciiDigit) || s.Length != gerek && s.Length != gerek + 1)) throw new ArgumentException(Dil.F("{0} rakam yaz ({1} yazıldı).", gerek, s.Length));
            if (f == BarcodeFormat.CODE_39) s = s.ToUpperInvariant();
            if (gerek == 0 && s.Any(c => c > 126 || c < 32)) throw new ArgumentException(Dil.T("Bu barkod türünde Türkçe harf kullanılamaz."));
            GriResim t; try { t = Kodlar.Cubuk(f, s, 1, 1); } catch (Exception) { throw new ArgumentException(Dil.T("Bu içerik seçilen barkod türüne uygun değil. Son rakam denetim rakamı olabilir.")); }
            if (t.En > BaskiVerisi.En - 16) throw new ArgumentException(Dil.T("Barkod kağıda sığmıyor, içeriği kısalt."));
            r = Kodlar.Cubuk(f, s, Math.Max(1, en / t.En), 90);
            if (Alt.Text == "") return Task.FromResult<List<GriResim>>([Birlestir(r, s)]);
        }
        return Task.FromResult<List<GriResim>>([Alt.Text == "" ? r.Yerlestir(BaskiVerisi.En) : Birlestir(r, Alt.Text)]);
    }

    static GriResim Birlestir(GriResim r, string yazi) => GriResim.AltAlta([r.Yerlestir(BaskiVerisi.En), MetinCizici.Ciz(yazi, new(Punto: 26, Kalin: true, Hiza: 1))!], 6);
}
