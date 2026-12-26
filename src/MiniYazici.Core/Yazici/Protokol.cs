using System.IO;

namespace MiniYazici.Core.Yazici;

public enum Komut : byte
{
    Durum = 0xA1, Koyuluk = 0xA2, KagitIleri = 0xA3, KagitGeri = 0xA4, Bas = 0xA9, BaskiBitti = 0xAA,
    Pil = 0xAB, Iptal = 0xAC, VeriBitti = 0xAD, Akis = 0xAE, Tip = 0xB0, Surum = 0xB1
}

public enum YaziciHatasi { Yok, KagitYok, AsiriIsinma, PilZayif, Bilinmeyen }

public sealed record YaziciDurumu(int Pil, int Sicaklik, bool Basiyor, YaziciHatasi Hata, int HataKodu)
{
    public string HataMetni => Hata switch
    {
        YaziciHatasi.Yok => "",
        YaziciHatasi.KagitYok => Dil.T("Kağıt yok ya da kapak açık"),
        YaziciHatasi.AsiriIsinma => Dil.T("Yazıcı ısındı, soğumasını bekleyin"),
        YaziciHatasi.PilZayif => Dil.T("Pil çok zayıf, şarja takın"),
        _ => Dil.F("Yazıcı hatası (kod {0})", HataKodu)
    };
}

/// <summary>MXW01 paketleri: 22 21 | komut | 00 | uzunluk (LE) | yük | CRC8(yük) | FF</summary>
public static class Protokol
{
    public static byte Crc8(ReadOnlySpan<byte> d)
    {
        byte c = 0;
        foreach (var b in d)
        {
            c ^= b;
            for (int i = 0; i < 8; i++) c = (byte)((c & 0x80) != 0 ? c << 1 ^ 7 : c << 1);
        }
        return c;
    }

    /// <summary>
    /// Yüzde koyuluğu başın ısı değerine çevirir (A2). Bu yazıcıda 93 fabrika ayarı, 100-150 koyu, 150 üstü kağıda zarar verebilir.
    /// 16 tonlu baskıda nokta başına ısı daha az olduğundan aynı koyuluk için değer yükseltilir (kağıttaki denemeye göre).
    /// </summary>
    public static byte Isi(int yuzde, bool griTon)
    {
        double i = 40 + 0.9 * Math.Clamp(yuzde, 0, 100);
        return (byte)Math.Min(150, Math.Round(griTon ? i * 1.3 : i));
    }

    public static byte[] Paket(Komut k, params byte[] yuk) =>
        [0x22, 0x21, (byte)k, 0, (byte)yuk.Length, (byte)(yuk.Length >> 8), .. yuk, Crc8(yuk), 0xFF];

    public static bool Coz(ReadOnlySpan<byte> d, out Komut k, out byte[] yuk)
    {
        k = 0; yuk = [];
        if (d.Length < 6 || d[0] != 0x22 || d[1] != 0x21) return false;
        k = (Komut)d[2];
        yuk = d.Slice(6, Math.Min(d[4] | d[5] << 8, d.Length - 6)).ToArray();
        return true;
    }

    public static YaziciDurumu DurumCoz(byte[] y)
    {
        if (y.Length < 7) throw new InvalidDataException(Dil.T("Yazıcıdan eksik durum bilgisi geldi."));
        int kod = y[6] == 0 ? 0 : y.Length > 7 ? y[7] : 255;
        var h = y[6] == 0 ? YaziciHatasi.Yok : kod switch
        {
            1 or 9 => YaziciHatasi.KagitYok, 4 => YaziciHatasi.AsiriIsinma, 8 => YaziciHatasi.PilZayif, _ => YaziciHatasi.Bilinmeyen
        };
        return new(Math.Min((int)y[3], 100), y[4], y[0] == 1, h, kod);
    }

    public static byte[] BasPaketi(int satir, bool gri) => Paket(Komut.Bas, (byte)satir, (byte)(satir >> 8), 0x30, (byte)(gri ? 2 : 0));
}

public class YaziciException(string mesaj) : Exception(mesaj)
{
    /// <summary>Hata çıktığında kağıda bir şey basılmış olabilir; iş kendiliğinden tekrarlanmamalı.</summary>
    public bool BaskiBasladi { get; set; }
}
