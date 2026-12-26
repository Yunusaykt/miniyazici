using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace MiniYazici.Core.Ipp;

public sealed class IppOzellik(string ad, byte tur)
{
    public string Ad => ad;
    public byte Tur => tur;
    public List<byte[]> Degerler { get; } = [];
    public string Metin => Degerler.Count == 0 ? "" : Encoding.UTF8.GetString(Degerler[0]);
    public int Sayi => Degerler.Count == 0 || Degerler[0].Length != 4 ? 0 : BinaryPrimitives.ReadInt32BigEndian(Degerler[0]);
}

public sealed class IppIstek
{
    public byte Buyuk, Kucuk; public ushort Islem; public int No;
    public List<(byte Grup, IppOzellik O)> Ozellikler { get; } = [];
    public byte[] Belge = [];
    public IppOzellik? Bul(string ad) => Ozellikler.FirstOrDefault(o => o.O.Ad == ad).O;

    public static IppIstek Oku(byte[] d)
    {
        if (d.Length < 9) throw new InvalidDataException("IPP isteği eksik.");
        var r = new IppIstek { Buyuk = d[0], Kucuk = d[1], Islem = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(2)), No = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(4)) };
        int i = 8, derinlik = 0; byte grup = 0; IppOzellik? son = null;
        while (true)
        {
            byte t = d[i++];
            if (t == 0x03) break;
            if (t < 0x10) { grup = t; son = null; continue; }
            int n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); var ad = Encoding.UTF8.GetString(d, i + 2, n); i += 2 + n;
            int v = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i)); var deger = d.AsSpan(i + 2, v).ToArray(); i += 2 + v;
            if (t == 0x37) { derinlik--; continue; }
            if (derinlik == 0)
            {
                if (n > 0) { son = new(ad, t); r.Ozellikler.Add((grup, son)); }
                son?.Degerler.Add(deger);
            }
            if (t == 0x34) derinlik++;
        }
        r.Belge = d[i..];
        return r;
    }
}

public sealed class IppYazar
{
    readonly MemoryStream _s = new();

    public IppYazar(byte buyuk, byte kucuk, ushort durum, int no)
    {
        _s.WriteByte(buyuk); _s.WriteByte(kucuk); K(durum); Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(b, no); _s.Write(b);
        Grup(1).Ekle(0x47, "attributes-charset", "utf-8").Ekle(0x48, "attributes-natural-language", "tr");
    }

    void K(int n) { _s.WriteByte((byte)(n >> 8)); _s.WriteByte((byte)n); }
    public IppYazar Grup(byte t) { _s.WriteByte(t); return this; }

    public IppYazar Ham(byte tur, string ad, params byte[][] degerler)
    {
        for (int i = 0; i < degerler.Length; i++)
        {
            var a = i == 0 ? Encoding.UTF8.GetBytes(ad) : [];
            _s.WriteByte(tur); K(a.Length); _s.Write(a); K(degerler[i].Length); _s.Write(degerler[i]);
        }
        return this;
    }

    public static byte[] B(int n) { var b = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(b, n); return b; }
    public IppYazar Ekle(byte tur, string ad, params string[] d) => Ham(tur, ad, [.. d.Select(Encoding.UTF8.GetBytes)]);
    public IppYazar Anahtar(string ad, params string[] d) => Ekle(0x44, ad, d);
    public IppYazar Sayi(string ad, params int[] d) => Ham(0x21, ad, [.. d.Select(B)]);
    public IppYazar Sira(string ad, params int[] d) => Ham(0x23, ad, [.. d.Select(B)]);
    public IppYazar Mantik(string ad, bool d) => Ham(0x22, ad, [(byte)(d ? 1 : 0)]);
    public IppYazar Aralik(string ad, int a, int b) => Ham(0x33, ad, [.. B(a), .. B(b)]);
    public IppYazar Cozunurluk(string ad, int dpi) => Ham(0x32, ad, [.. B(dpi), .. B(dpi), 3]);
    public IppYazar Zaman(string ad, DateTime t)
    {
        var u = t.ToUniversalTime();
        return Ham(0x31, ad, [(byte)(u.Year >> 8), (byte)u.Year, (byte)u.Month, (byte)u.Day, (byte)u.Hour, (byte)u.Minute, (byte)u.Second, 0, (byte)'+', 0, 0]);
    }

    /// <summary>Koleksiyonlar: her biri üyelerini <see cref="Uye"/> ile yazar.</summary>
    public IppYazar Koleksiyon(string ad, params Action<IppYazar>[] d)
    {
        for (int i = 0; i < d.Length; i++) { Ham(0x34, i == 0 ? ad : "", [[]]); if (i > 0) { } d[i](this); Ham(0x37, "", [[]]); }
        return this;
    }
    public IppYazar Uye(string ad, byte tur, params byte[][] d) { Ham(0x4A, "", Encoding.UTF8.GetBytes(ad)); foreach (var v in d) Ham(tur, "", v); return this; }
    public IppYazar UyeKol(string ad, Action<IppYazar> d) { Ham(0x4A, "", Encoding.UTF8.GetBytes(ad)); Ham(0x34, "", [[]]); d(this); return Ham(0x37, "", [[]]); }

    public byte[] Bitir() { _s.WriteByte(3); return _s.ToArray(); }
}
