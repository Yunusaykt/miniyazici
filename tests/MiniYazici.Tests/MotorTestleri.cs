using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Yazici;

public class MotorTestleri
{
    [Fact] public void DurumSorgusuPaketi() => Assert.Equal("2221A100010000" + "00FF", Convert.ToHexString(Protokol.Paket(Komut.Durum, 0)));

    [Fact] public void Crc8Bilinen() => Assert.Equal(0xF4, Protokol.Crc8("123456789"u8)); // CRC-8/SMBUS denetim değeri

    [Fact]
    public void GercekDurumYanitiCozulur()
    {
        Assert.True(Protokol.Coz(Convert.FromHexString("2221A1030A000000005316000000FF0000"), out var k, out var y));
        Assert.Equal(Komut.Durum, k);
        Assert.Equal(new YaziciDurumu(83, 22, false, YaziciHatasi.Yok, 0), Protokol.DurumCoz(y));
    }

    [Theory]
    [InlineData(1, YaziciHatasi.KagitYok)] [InlineData(9, YaziciHatasi.KagitYok)] [InlineData(4, YaziciHatasi.AsiriIsinma)] [InlineData(8, YaziciHatasi.PilZayif)] [InlineData(77, YaziciHatasi.Bilinmeyen)]
    public void HataKodlari(byte kod, YaziciHatasi h) => Assert.Equal(h, Protokol.DurumCoz([0, 0, 0, 50, 20, 0, 1, kod]).Hata);

    [Fact]
    public void TekBitPaketlemeSoldakiNoktaDusukBit()
    {
        var r = new GriResim(384, 2); r[0, 0] = 0; r[9, 1] = 0;
        var v = BaskiVerisi.Olustur(r, Kalite.Normal, Noktalama.Esik);
        Assert.Equal(96, v.Veri.Length);
        Assert.Equal(1, v.Veri[0]); Assert.Equal(2, v.Veri[48 + 1]); Assert.Equal(2, v.Veri.Count(b => b != 0));
    }

    [Fact]
    public void DortBitPaketlemeSoldakiNoktaYuksekDortluk()
    {
        var r = new GriResim(384, 1); r[0, 0] = 0; r[3, 0] = 0;
        var v = BaskiVerisi.Olustur(r, Kalite.Normal, Noktalama.Gri16);
        Assert.Equal(192, v.Veri.Length);
        Assert.Equal(0xF0, v.Veri[0]); Assert.Equal(0x0F, v.Veri[1]);
    }

    [Theory] [InlineData(Kalite.Hizli)] [InlineData(Kalite.Normal)] [InlineData(Kalite.Hd)]
    public void OnizlemeOrtalamaTonuKorur(Kalite k)
    {
        var r = new GriResim(384, 128); for (int i = 0; i < r.Px.Length; i++) r.Px[i] = (byte)(i % 384 * 255 / 383);
        var o = BaskiVerisi.Olustur(r, k).Onizleme();
        Assert.InRange(o.Px.Average(p => (double)p) - r.Px.Average(p => (double)p), -4, 4);
    }

    [Fact]
    public void SiyahBeyazYaziEsikleBozulmadanKalir()
    {
        var r = new GriResim(384, 40); for (int x = 20; x < 200; x++) for (int y = 5; y < 9; y++) r[x, y] = 0;
        foreach (var n in new[] { Noktalama.Otomatik, Noktalama.FloydSteinberg, Noktalama.Atkinson, Noktalama.Esik, Noktalama.Desen })
            Assert.Equal(r.Px, BaskiVerisi.Olustur(r, Kalite.Normal, n).Onizleme().Px);
    }

    [Fact]
    public void InceCizgiKalinlasirAralikKapanmaz()
    {
        var r = new GriResim(384, 160);
        for (int y = 5; y < 25; y++) { r[20, y] = 0; r[40, y] = 0; r[43, y] = 0; r[60, y] = r[61, y] = 0; r[80, y] = r[81, y] = r[82, y] = 0; }
        for (int x = 100; x < 200; x++) r[x, 40] = 0;
        r[300, 30] = r[301, 30] = r[300, 31] = r[301, 31] = 0;      // İ noktası gibi 2x2
        for (int y = 60; y < 120; y++) r[250, y] = r[251, y] = 0;    // barkod çubuğu
        var o = BaskiVerisi.Olustur(r, Kalite.Normal, Noktalama.Esik, guclendir: true).Onizleme();
        int En(int x, int y) { int n = 0; for (int i = x - 4; i < x + 5; i++) if (o[i, y] == 0) n++; return n; }
        Assert.Equal(3, En(20, 10)); Assert.Equal((255, 255), (o[41, 10], o[42, 10])); Assert.Equal(3, En(60, 10)); Assert.Equal(3, En(81, 10));
        Assert.Equal((0, 0, 255), (o[150, 40], o[150, 41], o[150, 42])); Assert.Equal(3, En(300, 30)); Assert.Equal(0, o[300, 32]);
        Assert.Equal(2, En(250, 90));
    }

    [Fact]
    public void NoktaliResimGuclendirilmez()
    {
        var r = new GriResim(384, 64); for (int i = 0; i < r.Px.Length; i++) r.Px[i] = (byte)(i % 384 % 2 == i / 384 % 2 ? 0 : 255);
        Assert.Equal(r.Px, BaskiVerisi.Olustur(r, Kalite.Normal, Noktalama.Esik, guclendir: true).Onizleme().Px);
    }

    [Fact]
    public void HdSolukKipiKullanmazYaziyiBozmaz()
    {
        var yazi = new GriResim(384, 40); for (int x = 20; x < 200; x++) yazi[x, 8] = yazi[x, 9] = 0;
        var foto = new GriResim(384, 40); for (int i = 0; i < foto.Px.Length; i++) foto.Px[i] = (byte)(60 + i % 120);
        Assert.False(BaskiVerisi.Olustur(foto, Kalite.Hd).GriTon); Assert.Equal(yazi.Px, BaskiVerisi.Olustur(yazi, Kalite.Hd).Onizleme().Px);
    }

    [Fact]
    public void IsiGuvenliSiniriAsmaz()
    {
        Assert.InRange((int)Protokol.Isi(75, false), 100, 115); Assert.True(Protokol.Isi(75, true) > Protokol.Isi(75, false));
        for (int k = -5; k <= 120; k++) { Assert.InRange((int)Protokol.Isi(k, false), 40, 130); Assert.InRange((int)Protokol.Isi(k, true), 50, 150); }
    }

    [Fact]
    public void UzunBoslukDaralirKisaBoslukVeIcerikKalir()
    {
        var r = new GriResim(384, 200); foreach (int y in new[] { 10, 30, 150 }) r[50, y] = 0;
        var o = r.BoslukDaralt(32);
        Assert.Equal(200 - (119 - 32) - (49 - 32), o.Boy); Assert.Equal((0, 0, 0), (o[50, 10], o[50, 30], o[50, 63])); Assert.Equal(3, o.Px.Count(p => p == 0));
        var dolu = new GriResim(384, 50); Array.Fill(dolu.Px, (byte)120); Assert.Same(dolu, dolu.BoslukDaralt(32));
    }

    [Fact]
    public void DondurmeVeKirpma()
    {
        var r = new GriResim(3, 2); r[0, 0] = 0;
        Assert.Equal(0, r.Dondur(90)[1, 0]); Assert.Equal(0, r.Dondur(180)[2, 1]); Assert.Equal(0, r.Dondur(270)[0, 2]);
        Assert.Equal(r.Px, r.Dondur(90).Dondur(270).Px);
        var k = r.BeyaziKirp()!; Assert.Equal((1, 1), (k.En, k.Boy));
        Assert.Null(new GriResim(5, 5).BeyaziKirp());
    }

    [Theory] [InlineData(1000, 700)] [InlineData(100, 50)] [InlineData(1, 1)] [InlineData(383, 2)]
    public void OlceklemeDuzTonuKorur(int en, int boy)
    {
        var r = new GriResim(en, boy); Array.Fill(r.Px, (byte)100);
        var o = r.Olcekle(384, 90);
        Assert.All(o.Px, p => Assert.InRange(p, 99, 101));
    }

    [Fact] public void AdresCevrimi() => Assert.Equal("12:34:56:78:9A:BC", BulunanYazici.AdresYaz(BulunanYazici.AdresOku("12:34:56:78:9A:BC")));
}
