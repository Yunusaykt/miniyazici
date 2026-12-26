using System.Net;
using System.Net.Sockets;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Yazici;
using ZXing;
using ZXing.Common;
using MiniYazici.Core.Goruntu;

public class EscPosTestleri
{
    static byte[] Dosya(string parca) => File.ReadAllBytes(Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "ornekler"), $"{parca}.bin").Single());

    static string? KodOku(GriResim r)
    {
        // Okuyucuya kenar boşluğu ver
        var g = new GriResim(r.En + 60, r.Boy + 60); g.Yapistir(r, 30, 30);
        var o = new MultiFormatReader(); 
        return o.decode(new BinaryBitmap(new GlobalHistogramBinarizer(new RGBLuminanceSource(g.Px, g.En, g.Boy, RGBLuminanceSource.BitmapFormat.Gray8))),
            new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true })?.Text;
    }

    [Fact]
    public void YaziliSatisFisiOkunur()
    {
        var s = Cizici.Ciz(Dosya("satis_fisi"));
        Assert.Contains("SATIŞ FİŞİ #13", s.Metin); Assert.Contains("Bilgi fişidir; mali değeri", s.Metin);
        Assert.Equal(KagitEni.Mm58, s.Kagit); Assert.Equal(384, s.Resim.En); Assert.Single(s.Kesimler);
    }

    [Theory] [InlineData("mutfak_resimli")] [InlineData("adisyon_resimli")]
    public void ResimliFisAynenCikar(string ad)
    {
        var d = Dosya(ad); var s = Cizici.Ciz(d);
        Assert.Equal(KagitEni.Mm58, s.Kagit); Assert.Empty(s.Uyarilar);
        // İlk raster bloğunun siyah noktaları resimde birebir bulunmalı
        int i = d.AsSpan().IndexOf(new byte[] { 0x1D, 0x76, 0x30 }), xb = d[i + 4] | d[i + 5] << 8, h = d[i + 6] | d[i + 7] << 8;
        Assert.Equal(48, xb);
        for (int y = 0; y < h; y++) for (int x = 0; x < 384; x++)
            if ((d[i + 8 + y * 48 + x / 8] >> 7 - x % 8 & 1) != 0) Assert.Equal(0, s.Resim[x, y]);
    }

    [Fact]
    public void ResimVerisindekiKomutBenzeriBaytlarYanitlanmaz()
    {
        byte[] d = [0x1D, 0x76, 0x30, 0, 3, 0, 1, 0, 0x10, 0x04, 0x01, 0x0A];
        Assert.True(Ayirici.Sonraki(d, 0, out var b)); Assert.Equal(11, b.Uzunluk);
        Assert.False(Ayirici.Sonraki(d.AsSpan(0, 10), 0, out _));
    }

    [Fact]
    public void AyiriciRastgeleVerideTakilmaz()
    {
        var r = new Random(7);
        for (int t = 0; t < 3000; t++)
        {
            var d = new byte[r.Next(1, 400)]; r.NextBytes(d);
            for (int k = 0; k < d.Length; k += 5) d[k] = (byte)(r.Next(4) switch { 0 => 0x1B, 1 => 0x1D, 2 => 0x1C, _ => 0x10 });
            int i = 0; while (Ayirici.Sonraki(d, i, out var b)) { Assert.True(b.Uzunluk > 0); i += b.Uzunluk; }
        }
    }

    [Fact]
    public void CiziciBozukVeridePatlamaz()
    {
        var r = new Random(11); var iyi = Ornekler.Hepsi.Select(o => o.Uret()).ToArray();
        for (int t = 0; t < 150; t++)
        {
            var d = (byte[])iyi[t % iyi.Length].Clone();
            for (int k = 0; k < 12; k++) d[r.Next(d.Length)] = (byte)r.Next(256);
            Assert.Equal(384, Cizici.Ciz(d).Resim.En);
        }
    }

    [Fact]
    public void Kagit80Algilanir()
    {
        Assert.Equal(KagitEni.Mm80, Cizici.Ciz(Ornekler.Satis(48)).Kagit);
        Assert.Equal(KagitEni.Mm58, Cizici.Ciz(Ornekler.Satis(32)).Kagit);
        var s = Cizici.Ciz(Ornekler.Satis(48)); Assert.DoesNotContain(s.Uyarilar, u => u.Contains("sığmayan"));
    }

    [Fact]
    public void UzunSatirAltaKayarYaDaSigdirilir()
    {
        var d = new FisYazar().Satir(new string('A', 33)).Bitir();
        var kay = Cizici.Ciz(d, KagitEni.Mm58); var sig = Cizici.Ciz(d, KagitEni.Mm58, sigdir: true);
        Assert.Equal(2, kay.Metin.Split('\n').Length); Assert.Single(sig.Metin.Split('\n'));
        Assert.NotEmpty(kay.Uyarilar); Assert.NotEmpty(sig.Uyarilar);
    }

    [Fact] public void Utf8YaziTanınır() => Assert.Contains("₺ şğİ", Cizici.Ciz([0x1B, 0x40, .. System.Text.Encoding.UTF8.GetBytes("10 ₺ şğİ\n")]).Metin);

    [Fact] public void KarekodOkunabilir() => Assert.Equal("https://example.com/ş", KodOku(Cizici.Ciz(new FisYazar().Hiza(1).Qr("https://example.com/ş").Bitir()).Resim));

    [Fact] public void Karekod80mmdeDeOkunur() => Assert.Equal("ABC-123", KodOku(Cizici.Ciz(new FisYazar(48).Hiza(1).Qr("ABC-123", 8).Bitir(), KagitEni.Mm80).Resim));

    [Theory] [InlineData(3)] [InlineData(4)] [InlineData(6)]
    public void KodlarGuclendirmedenSonraDaOkunur(int modul)
    {
        static GriResim G(GriResim r) => BaskiVerisi.Olustur(r, Kalite.Normal, Noktalama.Esik, 160, guclendir: true).Onizleme();
        Assert.Equal("https://example.com/fis/13?x=ABCDEF", KodOku(G(Cizici.Ciz(new FisYazar().Hiza(1).Qr("https://example.com/fis/13?x=ABCDEF", modul).Bitir()).Resim)));
        Assert.StartsWith("869000000001", KodOku(G(Cizici.Ciz(new FisYazar().Hiza(1).Ean13("869000000001").Bitir()).Resim)));
    }

    [Fact] public void Ean13Okunabilir() => Assert.StartsWith("869000000001", KodOku(Cizici.Ciz(new FisYazar().Hiza(1).Ean13("869000000001").Bitir()).Resim));

    static async Task<(AgYazicisi y, List<AgIsi> isler, TcpClient c)> Kur(YaziciDurumu? d = null)
    {
        var y = new AgYazicisi { DurumKaynagi = () => d, KesimSonrasiBekleme = TimeSpan.FromMilliseconds(150), BostaBekleme = TimeSpan.FromMilliseconds(400) };
        var isler = new List<AgIsi>(); y.IsGeldi += i => { lock (isler) isler.Add(i); };
        y.Baslat(IPAddress.Loopback, 0);
        var c = new TcpClient(); await c.ConnectAsync(y.Adres!);
        return (y, isler, c);
    }

    static async Task Bekle(Func<bool> k) { for (int i = 0; i < 200 && !k(); i++) await Task.Delay(20); Assert.True(k()); }

    [Fact]
    public async Task ParcaParcaGelenIsTekParcaTeslimEdilir()
    {
        var (y, isler, c) = await Kur(); using var _ = y; var d = Dosya("adisyon_resimli");
        for (int i = 0; i < d.Length; i += 997) { await c.GetStream().WriteAsync(d.AsMemory(i, Math.Min(997, d.Length - i))); if (i % 5 == 0) await Task.Delay(2); }
        c.Close(); await Bekle(() => isler.Count == 1);
        Assert.Equal(d, isler[0].Veri);
    }

    [Fact]
    public async Task AcikBaglantidaIkiFisAyrilir()
    {
        var (y, isler, c) = await Kur(); using var _ = y; using var __ = c;
        await c.GetStream().WriteAsync(Ornekler.Mutfak()); await Bekle(() => isler.Count == 1);
        await c.GetStream().WriteAsync(Ornekler.Satis(32)); await Bekle(() => isler.Count == 2);
        Assert.Equal(Ornekler.Mutfak().Length, isler[0].Veri.Length);
    }

    [Theory] [InlineData(false, 0x12)] [InlineData(true, 0x72)]
    public async Task KagitDurumuYanitlanir(bool kagitYok, byte beklenen)
    {
        var (y, isler, c) = await Kur(new(80, 20, false, kagitYok ? YaziciHatasi.KagitYok : YaziciHatasi.Yok, 0)); using var _ = y; using var __ = c;
        await c.GetStream().WriteAsync(new byte[] { 0x10, 4, 4 });
        var b = new byte[8]; int n = await c.GetStream().ReadAsync(b).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal((1, beklenen), (n, b[0])); Assert.Empty(isler);
    }

    [Fact]
    public async Task YalnizDurumSorusuIsOlusturmaz()
    {
        var (y, isler, c) = await Kur(); using var _ = y;
        await c.GetStream().WriteAsync(new byte[] { 0x1B, 0x40, 0x10, 4, 1, 0x1D, (byte)'r', 1 }); c.Close();
        await Task.Delay(600); Assert.Empty(isler);
    }

    [Fact]
    public void DoluPortAnlasilirHataVerir()
    {
        using var a = new AgYazicisi(); using var b = new AgYazicisi(); a.Baslat(IPAddress.Loopback, 0);
        Assert.Contains("başka bir program", Assert.Throws<YaziciException>(() => b.Baslat(IPAddress.Loopback, a.Adres!.Port)).Message);
    }
}
