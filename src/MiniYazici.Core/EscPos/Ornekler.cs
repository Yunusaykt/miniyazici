using System.Text;

namespace MiniYazici.Core.EscPos;

/// <summary>ESC/POS üretici ve iş modunu denemek için örnek fişler.</summary>
public sealed class FisYazar
{
    readonly List<byte> _b = [];
    static readonly Encoding Cp857 = Kur();
    static Encoding Kur() { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(857); }
    public int Sutun { get; }

    public FisYazar(int sutun = 32) { Sutun = sutun; Ham(0x1B, (byte)'@', 0x1B, (byte)'t', 13); }

    public FisYazar Ham(params byte[] b) { _b.AddRange(b); return this; }
    public FisYazar Yaz(string s) { _b.AddRange(Cp857.GetBytes(s.Replace("₺", "TL"))); return this; }
    public FisYazar Satir(string s = "") => Yaz(s).Ham(0x0A);
    public FisYazar Hiza(int n) => Ham(0x1B, (byte)'a', (byte)n);
    public FisYazar Kalin(bool a) => Ham(0x1B, (byte)'E', (byte)(a ? 1 : 0));
    public FisYazar Boyut(int en, int boy) => Ham(0x1D, (byte)'!', (byte)(en - 1 << 4 | boy - 1));
    public FisYazar Cizgi(char c = '-') => Satir(new string(c, Sutun));
    /// <summary>Metni seçili dilde yazar (örnek fişler için).</summary>
    public FisYazar SatirT(string s) => Satir(Dil.T(s));
    public FisYazar IkiUcT(string sol, string sag) => IkiUc(Dil.T(sol), Dil.T(sag));
    public FisYazar IkiUc(string sol, string sag) => Satir(sol.Length + sag.Length + 1 > Sutun ? sol[..Math.Max(0, Sutun - sag.Length - 1)] + " " + sag : sol + new string(' ', Sutun - sol.Length - sag.Length) + sag);
    public FisYazar Bosluk(int n) => Ham(0x1B, (byte)'d', (byte)n);
    public FisYazar Kes() => Ham(0x1D, (byte)'V', 66, 0);
    public FisYazar Qr(string s, int boy = 6)
    {
        var d = Encoding.UTF8.GetBytes(s); int n = d.Length + 3;
        return Ham(0x1D, 0x28, 0x6B, 3, 0, 49, 67, (byte)boy).Ham(0x1D, 0x28, 0x6B, 3, 0, 49, 69, 49)
            .Ham([0x1D, 0x28, 0x6B, (byte)n, (byte)(n >> 8), 49, 80, 48, .. d]).Ham(0x1D, 0x28, 0x6B, 3, 0, 49, 81, 48);
    }
    public FisYazar Ean13(string s) => Ham(0x1D, (byte)'h', 60, 0x1D, (byte)'w', 3, 0x1D, (byte)'H', 2).Ham([0x1D, (byte)'k', 67, (byte)s.Length, .. Encoding.ASCII.GetBytes(s)]);
    public byte[] Bitir() => [.. _b];
}

public static class Ornekler
{
    public static readonly (string Ad, Func<byte[]> Uret)[] Hepsi =
    [
        ("Satış fişi", () => Satis(32)), ("Fatura bilgi fişi", () => Fatura(32)), ("Mutfak fişi", Mutfak),
        ("Türkçe karakter ve stil", Karakterler), ("Barkod ve QR", Kodlu), ("80 mm satış fişi", () => Satis(48))
    ];

    public static byte[] Satis(int sutun) => new FisYazar(sutun)
        .Hiza(1).Kalin(true).Boyut(2, 2).SatirT("ÖRNEK KAFE").Boyut(1, 1).Kalin(false)
        .SatirT("Çiçek Sokağı No: 12, Kadıköy").Hiza(0).Cizgi()
        .IkiUcT("Fiş no: 000123", DateTime.Now.ToString("dd.MM.yyyy")).IkiUcT("Kasiyer: Deneme", DateTime.Now.ToString("HH:mm")).Cizgi()
        .IkiUcT("2 x Çay", "50,00").IkiUcT("1 x Türk Kahvesi", "75,00").IkiUcT("1 x Fıstıklı Künefe", "180,00").Cizgi()
        .IkiUcT("Ara toplam", "277,27").IkiUcT("KDV %10", "27,73")
        .Kalin(true).Boyut(1, 2).IkiUcT("TOPLAM", "305,00 TL").Boyut(1, 1).Kalin(false).IkiUcT("Kredi kartı", "305,00").Cizgi()
        .Hiza(1).SatirT("DENEME - MALİ DEĞERİ YOKTUR").SatirT("Teşekkür ederiz").Bosluk(2).Kes().Bitir();

    public static byte[] Fatura(int sutun) => new FisYazar(sutun)
        .Hiza(1).Kalin(true).Boyut(1, 2).SatirT("FATURA BİLGİ FİŞİ").Boyut(1, 1).Kalin(false).SatirT("DENEME - MALİ DEĞERİ YOKTUR").Hiza(0).Cizgi('=')
        .Kalin(true).SatirT("Satıcı").Kalin(false).SatirT("Örnek Ticaret Ltd. Şti.").SatirT("VKN: 0000000000")
        .Kalin(true).SatirT("Alıcı").Kalin(false).SatirT("Ayşe Yılmaz").SatirT("TCKN: 00000000000").Cizgi()
        .IkiUcT("Fatura no", "DNM2026000000001").IkiUcT("Tarih", DateTime.Now.ToString("dd.MM.yyyy HH:mm")).Cizgi()
        .SatirT("Termal kağıt 57x30").IkiUcT("  10 ad x 12,50", "125,00").SatirT("USB-C şarj kablosu").IkiUcT("  1 ad x 149,90", "149,90").Cizgi()
        .IkiUcT("Matrah", "229,08").IkiUcT("KDV %20", "45,82").Kalin(true).IkiUcT("ÖDENECEK", "274,90 TL").Kalin(false).Cizgi()
        .Hiza(1).Qr("https://example.com/fatura/DNM2026000000001", 5).Bosluk(2).Kes().Bitir();

    public static byte[] Mutfak() => new FisYazar()
        .Hiza(1).Ham(0x1D, (byte)'B', 1).Boyut(2, 2).SatirT(" MUTFAK ").Ham(0x1D, (byte)'B', 0).Boyut(2, 2).Kalin(true).SatirT("MASA 5").Kalin(false).Boyut(1, 1)
        .Satir(DateTime.Now.ToString("HH:mm") + Dil.T("  Garson: Deneme")).Hiza(0).Cizgi()
        .Boyut(1, 2).Kalin(true).SatirT("2 x Mercimek Çorbası").Boyut(1, 1).Kalin(false).SatirT("   » az tuzlu, acısız")
        .Boyut(1, 2).Kalin(true).SatirT("1 x Izgara Köfte").Boyut(1, 1).Kalin(false).SatirT("   » iyi pişmiş").Cizgi().Bosluk(2).Kes().Bitir();

    public static byte[] Karakterler() => new FisYazar()
        .SatirT("ç ğ ı i ö ş ü").SatirT("Ç Ğ I İ Ö Ş Ü").Satir("0123456789 .,:;!?%&/()=+-*").Cizgi()
        .Kalin(true).SatirT("Kalın yazı").Kalin(false).Ham(0x1B, (byte)'-', 1).SatirT("Altı çizili").Ham(0x1B, (byte)'-', 0)
        .Ham(0x1D, (byte)'B', 1).SatirT("Ters renk").Ham(0x1D, (byte)'B', 0).Ham(0x1B, (byte)'M', 1).SatirT("Küçük yazı tipi (Font B), 42 sütun").Ham(0x1B, (byte)'M', 0)
        .Boyut(2, 1).SatirT("Çift en").Boyut(1, 2).SatirT("Çift boy").Boyut(2, 2).SatirT("İki kat").Boyut(1, 1)
        .Hiza(0).SatirT("sol").Hiza(1).SatirT("orta").Hiza(2).SatirT("sağ").Hiza(0).Satir("12345678901234567890123456789012").Bosluk(1).Kes().Bitir();

    public static byte[] Kodlu() => new FisYazar()
        .Hiza(1).Satir("EAN-13").Ean13("869000000001").Satir().SatirT("QR kod").Qr("Mini Yazıcı deneme QR", 7).Bosluk(2).Kes().Bitir();
}
