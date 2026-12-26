using System.Buffers.Binary;
using System.IO;
using MiniYazici.Core.Goruntu;

namespace MiniYazici.Core.Ipp;

/// <summary>PWG Raster ("RaS2") çözücü: Windows PDF yerine hazır resim gönderirse kullanılır.</summary>
public static class PwgRaster
{
    public static List<GriResim> Oku(byte[] d)
    {
        var l = new List<GriResim>(); int i = 4;
        if (!d.AsSpan().StartsWith("RaS2"u8)) throw new InvalidDataException("PWG raster değil.");
        while (i + 1796 <= d.Length)
        {
            int S(int o) => BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(i + o));
            int dpi = S(276), en = S(372), boy = S(376), bit = S(388), adim = S(392);
            i += 1796;
            if (en is < 1 or > 20000 || boy is < 1 or > 100000 || bit is not (1 or 8 or 24) || adim < en * bit / 8) throw new InvalidDataException("Desteklenmeyen raster.");
            int bp = Math.Max(1, bit / 8);
            var r = new GriResim(en, boy); var satir = new byte[adim];
            for (int y = 0; y < boy;)
            {
                int tekrar = d[i++] + 1, x = 0;
                while (x < adim)
                {
                    int n = (sbyte)d[i++];
                    if (n >= 0) { for (int k = 0; k <= n && x < adim; k++) for (int b = 0; b < bp && x < adim; b++) satir[x++] = d[i + b]; i += bp; }
                    else if (n == -128) while (x < adim) satir[x++] = bit == 1 ? (byte)0 : (byte)255;
                    else { int m = (1 - n) * bp; for (int k = 0; k < m && x < adim; k++) satir[x++] = d[i + k]; i += m; }
                }
                for (; tekrar > 0 && y < boy; tekrar--, y++)
                    for (int k = 0; k < en; k++)
                        r[k, y] = bit switch { 1 => (satir[k >> 3] >> 7 - (k & 7) & 1) != 0 ? (byte)0 : (byte)255, 8 => satir[k], _ => (byte)((satir[k * 3] * 77 + satir[k * 3 + 1] * 150 + satir[k * 3 + 2] * 29) >> 8) };
            }
            int tam = (int)Math.Round((double)en * 203 / Math.Max(1, dpi));
            if (tam is > 440 and < 490) { r = r.Olcekle(tam, Math.Max(1, boy * tam / en)); r = r.Kirp((tam - 384) / 2, 0, 384, r.Boy); if (r.BeyaziKirp(yanlar: false) is { } a) l.Add(a); }
            else if (r.BeyaziKirp() is { } k) l.Add(k.Yerlestir(384));
        }
        return l;
    }
}
