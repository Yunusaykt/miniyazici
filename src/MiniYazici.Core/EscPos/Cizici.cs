using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using MiniYazici.Core.Goruntu;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace MiniYazici.Core.EscPos;

public enum KagitEni { Otomatik, Mm58, Mm80 }

/// <param name="Kesimler">Kağıt kesme komutlarının resimdeki satırı.</param>
public sealed record FisSonucu(GriResim Resim, KagitEni Kagit, IReadOnlyList<int> Kesimler, IReadOnlyList<string> Uyarilar, string Metin, bool CekmeceAcildi);

/// <summary>ESC/POS verisini gerçek bir fiş yazıcısı gibi yorumlayıp 384 nokta genişliğinde resme çevirir.</summary>
public sealed class Cizici
{
    static Cizici() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public const int CiktiEni = BaskiVerisi.En;

    public static FisSonucu Ciz(byte[] veri, KagitEni kagit = KagitEni.Otomatik, bool sigdir = false)
    {
        if (kagit == KagitEni.Otomatik)
        {
            var o = new Cizici(veri, 100_000, olc: true, sigdir: true);
            o.Calis();
            int en = o._ayracEni > 0 ? o._ayracEni : o._enUzun;
            kagit = o._enGenisResim > 400 || en > 36 * 12 ? KagitEni.Mm80 : KagitEni.Mm58;
        }
        var c = new Cizici(veri, kagit == KagitEni.Mm80 ? 576 : 384, olc: false, sigdir);
        c.Calis();
        return c.Bitir(kagit);
    }

    // ---------- durum ----------
    readonly byte[] _d;
    readonly int _w;           // sanal kağıt eni (nokta)
    readonly double _sx, _sy;  // sanal nokta -> basılan nokta
    readonly bool _olc, _sigdir, _utf8Oto;
    readonly List<(GriResim r, int y)> _parca = [];
    readonly List<(GriResim? r, double x, double en, int boy)> _satir = [];
    readonly List<int> _kesim = [];
    readonly List<string> _uyari = [];
    readonly StringBuilder _metin = new(), _satirMetni = new();
    readonly Dictionary<(string, bool, bool, int, int, int, bool), GriResim> _harfler = [];
    double _x, _y;
    int _enUzun, _enGenisResim, _ayracEni, _cekmece;

    int _hiza, _gW = 1, _gH = 1, _alti, _aralik = 30, _karBosluk, _sol, _alan;
    bool _kalin, _fontB, _ters, _basAsagi, _utf8;
    Encoding _kod = Encoding.Default;
    int[] _sekmeler = [];
    int _barH = 80, _barW = 3, _barYazi, _qrBoy = 3;
    ErrorCorrectionLevel _qrHata = ErrorCorrectionLevel.L;
    byte[] _qrVeri = [], _pdfVeri = [];
    GriResim? _grafik, _yuklu;

    Cizici(byte[] d, int w, bool olc, bool sigdir)
    {
        _d = d; _w = w; _olc = olc; _sigdir = sigdir;
        _sx = olc ? 1 : (double)CiktiEni / w;
        _sy = _sx == 1 ? 1 : 0.82; // 80 mm fiş 58 mm'ye sığarken yazı okunur kalsın diye boydan daha az küçült
        _utf8Oto = Utf8Mi(d);
        Sifirla();
    }

    void Sifirla()
    {
        _hiza = 0; _gW = _gH = 1; _alti = 0; _aralik = 30; _karBosluk = 0; _sol = 0; _alan = _w;
        _kalin = _fontB = _ters = _basAsagi = false; _kod = KodSayfasi(0); _utf8 = false; _sekmeler = [];
        _barH = 80; _barW = 3; _barYazi = 0; _qrBoy = 3; _qrHata = ErrorCorrectionLevel.L;
    }

    void Uyar(string s) { if (!_uyari.Contains(s)) _uyari.Add(s); }

    static readonly Dictionary<int, int> Sayfalar = new()
    {
        [0] = 437, [2] = 850, [3] = 860, [4] = 863, [5] = 865, [13] = 857, [14] = 737, [15] = 28597, [16] = 1252, [17] = 866, [18] = 852, [19] = 858,
        [33] = 775, [34] = 855, [36] = 862, [37] = 864, [39] = 28592, [40] = 28605, [45] = 1250, [46] = 1251, [47] = 1253, [48] = 1254, [49] = 1255, [50] = 1256, [51] = 1257, [52] = 1258
    };

    static Encoding KodSayfasi(int n) => Encoding.GetEncoding(Sayfalar.GetValueOrDefault(n, 437));

    // ---------- ana döngü ----------
    void Calis()
    {
        int i = 0;
        while (Ayirici.Sonraki(_d, i, out var b))
        {
            i += b.Uzunluk;
            var p = _d.AsSpan(b.Bas, b.Uzunluk);
            switch (b.Grup)
            {
                case 0: i = b.Bas + Yazi(b.Bas); break;
                case 1:
                    if (b.Kod == 0x0A) SatirBas();
                    else if (b.Kod == 0x09) Sekme();
                    break;
                case 0x1B: Esc((char)b.Kod, p); break;
                case 0x1D: Gs((char)b.Kod, p); break;
                case 0x1C:
                    if (b.Kod == (byte)'p') Uyar(Dil.T("Fiş, yazıcının belleğine yüklü bir logoyu istiyor (FS p). Sanal yazıcıda bu logo yok."));
                    else if (b.Kod == (byte)'(' && p.Length >= 7 && p[2] == 'C' && p[5] == 48) _utf8 = p[6] is 2 or 50;
                    break;
            }
        }
        if (i < _d.Length) Uyar(Dil.T("Veri yarım kaldı: son komutun devamı gelmedi."));
        if (_satir.Count > 0) SatirBas();
    }

    static bool Utf8Mi(byte[] d)
    {
        int i = 0, cok = 0;
        while (Ayirici.Sonraki(d, i, out var b))
        {
            if (b.Grup == 0x1B && b.Kod == (byte)'t') return false;
            if (b.Grup == 0 && b.Kod >= 0x80)
            {
                if (Rune.DecodeFromUtf8(d.AsSpan(i), out _, out int n) != System.Buffers.OperationStatus.Done) return false;
                cok++; i += n; continue;
            }
            i += b.Uzunluk;
        }
        return cok > 0;
    }

    int Yazi(int i)
    {
        string h; int n = 1;
        if (_d[i] < 0x80) h = ((char)_d[i]).ToString();
        else if ((_utf8 || _utf8Oto) && Rune.DecodeFromUtf8(_d.AsSpan(i), out var r, out n) == System.Buffers.OperationStatus.Done) h = r.ToString();
        else { n = 1; h = _kod.GetString(_d, i, 1); }
        double en = (_fontB ? 9 : 12) * _gW + _karBosluk * _gW;
        if (!_sigdir && _x + en > _alan + 0.01 && _satir.Count > 0)
        {
            Uyar(Dil.F("{0} sütuna sığmayan satır var; gerçek yazıcıda da böyle alta kayar.", _alan / (_fontB ? 9 : 12)));
            SatirBas();
        }
        int boy = (_fontB ? 17 : 24) * _gH;
        _satir.Add((_olc ? null : Harf(h, en), _x, en, boy));
        _satirMetni.Append(h);
        _x += en;
        return n;
    }

    GriResim Harf(string h, double en)
    {
        int w = Math.Max(1, (int)Math.Round((_x + en) * _sx) - (int)Math.Round(_x * _sx)), b = Math.Max(1, (int)Math.Round((_fontB ? 17 : 24) * _gH * _sy));
        var anahtar = (h, _kalin, _fontB, w, b, _alti, _ters);
        if (_harfler.TryGetValue(anahtar, out var g)) return g;
        using var bmp = new Bitmap(w, b);
        using (var c = Graphics.FromImage(bmp))
        {
            c.Clear(Color.White);
            if (h != " ")
            {
                c.SmoothingMode = SmoothingMode.AntiAlias; c.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using var yol = new GraphicsPath();
                using var aile = new FontFamily("Consolas");
                // Consolas'ın ilerlemesi em'in 0,55'i: 12 noktalık hücre için em = 21,8
                yol.AddString(h, aile, (int)(_kalin ? FontStyle.Bold : FontStyle.Regular), 21.8f, new PointF(0, 0), StringFormat.GenericTypographic);
                using var m = new Matrix((float)((w - _karBosluk * _gW * _sx) / 12.0), 0, 0, b / 24f, 0, -0.5f * b / 24f);
                yol.Transform(m);
                using var kalem = new Pen(Color.Black, _kalin ? 0.9f : 0.55f) { LineJoin = LineJoin.Round };
                c.FillPath(Brushes.Black, yol);
                c.DrawPath(kalem, yol);
            }
            if (_alti > 0) c.FillRectangle(Brushes.Black, 0, b - _alti, w, _alti);
        }
        g = GriResim.Donustur(bmp);
        if (_ters) g = g.Ayarla(0, 0, ters: true);
        return _harfler[anahtar] = g;
    }

    void Sekme()
    {
        int hucre = _fontB ? 9 : 12, sutun = (int)(_x / hucre), hedef = _sekmeler.FirstOrDefault(s => s > sutun);
        if (hedef == 0) hedef = _sekmeler.Length == 0 ? (sutun / 8 + 1) * 8 : sutun;
        _satirMetni.Append(' ', Math.Max(0, hedef - sutun));
        _x = Math.Min(hedef * hucre, _alan);
    }

    void SatirBas(int? zorunluBoy = null)
    {
        double aralik = zorunluBoy ?? _aralik;
        var metin = _satirMetni.ToString();
        if (_satir.Count > 0)
        {
            double en = _satir.Max(s => s.x + s.en);
            _enUzun = Math.Max(_enUzun, (int)en);
            var t = metin.Trim();
            if (t.Length >= 16 && t.All(c => c == t[0]) && !char.IsLetterOrDigit(t[0])) _ayracEni = Math.Max(_ayracEni, (int)en);
            int boy = _satir.Max(s => s.boy);
            if (!_olc)
            {
                int bBoy = _satir.Max(s => s.r?.Boy ?? 0), alanN = (int)Math.Round(_alan * _sx), enN = (int)Math.Ceiling(en * _sx);
                var r = new GriResim(Math.Max(1, enN), Math.Max(1, bBoy));
                foreach (var s in _satir) if (s.r is not null) r.Yapistir(s.r, (int)Math.Round(s.x * _sx), bBoy - s.r.Boy);
                if (enN > alanN)
                {
                    Uyar(Dil.F("{0} sütuna sığmayan satır daraltıldı; gerçek yazıcıda alta kayardı.", _alan / 12));
                    r = r.Olcekle(alanN, r.Boy); enN = alanN;
                }
                if (_basAsagi) r = r.Dondur(180);
                Koy(r);
            }
            aralik = Math.Max(aralik, boy);
        }
        _metin.AppendLine(metin.TrimEnd());
        _satir.Clear(); _satirMetni.Clear(); _x = 0;
        _y += aralik * _sy;
    }

    void Koy(GriResim r)
    {
        int alanN = (int)Math.Round(_alan * _sx), x = (int)Math.Round(_sol * _sx) + (_hiza == 0 ? 0 : _hiza == 1 ? (alanN - r.En) / 2 : alanN - r.En);
        var s = new GriResim(CiktiEni, r.Boy);
        s.Yapistir(r, x, 0);
        _parca.Add((s, (int)Math.Round(_y)));
    }

    /// <summary>Kendi satırını kaplayan resim (raster, QR, barkod). Boyutlar sanal noktadır.</summary>
    void ResimBas(GriResim r, string iz)
    {
        if (_satir.Count > 0) SatirBas();
        _enGenisResim = Math.Max(_enGenisResim, r.En);
        _metin.AppendLine(iz);
        if (_olc) return;
        if (r.En > _alan) { Uyar(Dil.F("Resim kağıttan geniş ({0} nokta), sığdırıldı. Gerçek yazıcı fazlasını keserdi.", r.En)); r = r.Olcekle(_alan, Math.Max(1, r.Boy * _alan / r.En)); }
        if (_sx != 1) r = r.Olcekle(Math.Max(1, (int)Math.Round(r.En * _sx)), Math.Max(1, (int)Math.Round(r.Boy * _sx)));
        Koy(r);
        _y += r.Boy;
    }

    // ---------- ESC ----------
    void Esc(char k, ReadOnlySpan<byte> p)
    {
        int n = p.Length > 2 ? p[2] : 0, nn = p.Length > 3 ? p[2] | p[3] << 8 : n;
        switch (k)
        {
            case '@': if (_satir.Count > 0) SatirBas(); Sifirla(); break;
            case '!': _fontB = (n & 1) != 0; _kalin = (n & 8) != 0; _gH = (n & 16) != 0 ? 2 : 1; _gW = (n & 32) != 0 ? 2 : 1; _alti = (n & 128) != 0 ? 1 : 0; break;
            case 'E' or 'G': _kalin = (n & 1) != 0; break;
            case '-': _alti = n % 48 is 1 or 2 ? n % 48 : 0; break;
            case 'M': _fontB = n % 48 == 1; break;
            case 'a': _hiza = Math.Min(n % 48, 2); break;
            case 't': if (!Sayfalar.ContainsKey(n)) Uyar(Dil.F("Kod sayfası {0} desteklenmiyor, harfler yanlış çıkabilir.", n)); _kod = KodSayfasi(n); break;
            case ' ': _karBosluk = n; break;
            case '2': _aralik = 30; break;
            case '3': _aralik = n; break;
            case '{': _basAsagi = (n & 1) != 0; break;
            case 'd': if (_satir.Count > 0) SatirBas(); for (int i = 0; i < n; i++) SatirBas(); break;
            case 'J': if (_satir.Count > 0) SatirBas(n); else _y += n * _sy; break;
            case '$': _x = Math.Min(nn, _alan); break;
            case '\\': _x = Math.Clamp(_x + (short)nn, 0, _alan); break;
            case 'D': _sekmeler = p.Length > 3 ? [.. p[2..^1].ToArray().Select(b => (int)b)] : []; break;
            case '*': SutunResmi(p); break;
            case 'i' or 'm': Kes(); break;
            case 'p': _cekmece++; break;
            case 'L': Uyar(Dil.T("Sayfa modu (ESC L) normal modda yorumlandı; yerleşim farklı olabilir.")); break;
            case 'V': if (n % 48 != 0) Uyar(Dil.T("90° döndürülmüş yazı düz basıldı.")); break;
        }
    }

    void SutunResmi(ReadOnlySpan<byte> p)
    {
        int m = p[2], n = p[3] | p[4] << 8, bs = m >= 32 ? 3 : 1, kx = m is 0 or 32 ? 2 : 1, ky = bs == 1 ? 3 : 1;
        if (n == 0) return;
        double en = n * kx;
        _enGenisResim = Math.Max(_enGenisResim, (int)(_x + en));
        GriResim? r = null;
        if (!_olc)
        {
            r = new GriResim(n * kx, bs * 8 * ky);
            for (int s = 0; s < n; s++)
                for (int y = 0; y < bs * 8; y++)
                    if ((p[5 + s * bs + (y >> 3)] & 0x80 >> (y & 7)) != 0)
                        for (int a = 0; a < kx; a++) for (int c = 0; c < ky; c++) r[s * kx + a, y * ky + c] = 0;
            if (_sx != 1) r = r.Olcekle(Math.Max(1, (int)Math.Round(r.En * _sx)), Math.Max(1, (int)Math.Round(r.Boy * _sy)));
        }
        _satir.Add((r, _x, en, bs * 8 * ky));
        _x += en;
    }

    void Kes()
    {
        if (_satir.Count > 0) SatirBas();
        _kesim.Add((int)Math.Round(_y));
        _metin.AppendLine("✂ - - - - - - - - - - - - - - -");
    }

    // ---------- GS ----------
    void Gs(char k, ReadOnlySpan<byte> p)
    {
        int n = p.Length > 2 ? p[2] : 0, nn = p.Length > 3 ? p[2] | p[3] << 8 : n;
        switch (k)
        {
            case '!': _gW = (n >> 4 & 7) + 1; _gH = (n & 7) + 1; break;
            case 'B': _ters = (n & 1) != 0; break;
            case 'L': _sol = Math.Min(nn, _w - 24); _alan = Math.Min(_alan, _w - _sol); break;
            case 'W': _alan = Math.Clamp(nn, 24, _w - _sol); if (_olc) _enUzun = Math.Max(_enUzun, Math.Min(nn, 576)); break;
            case 'V':
                if (_satir.Count > 0) SatirBas();
                if (n is >= 65 and <= 104 && p.Length > 3) _y += p[3] * _sy;
                Kes(); break;
            case 'v':
                ResimBas(Raster(p[8..], p[4] | p[5] << 8, p[6] | p[7] << 8, (p[3] & 1) != 0 ? 2 : 1, (p[3] & 2) != 0 ? 2 : 1), "[resim]"); break;
            case 'h': _barH = Math.Max(1, n); break;
            case 'w': _barW = Math.Clamp(n, 1, 6); break;
            case 'H': _barYazi = n % 48; break;
            case 'k': Barkod(p); break;
            case '(':
                if (p[2] == 'k') IkiBoyutlu(p[5..]);
                else if (p[2] == 'L') Grafik(p[5..]);
                break;
            case '8': Grafik(p[7..]); break;
            case '*': _yuklu = SutunDuzeni(p[4..], p[2] * 8, p[3] * 8); break;
            case '/': if (_yuklu is not null) ResimBas(Buyut(_yuklu, (n & 1) != 0 ? 2 : 1, (n & 2) != 0 ? 2 : 1), "[resim]"); break;
        }
    }

    static GriResim Raster(ReadOnlySpan<byte> v, int bayt, int boy, int kx, int ky)
    {
        if (bayt == 0 || boy == 0) return new GriResim(1, 1);
        var r = new GriResim(bayt * 8, boy);
        for (int y = 0; y < boy; y++)
            for (int x = 0; x < bayt * 8; x++)
                if ((v[y * bayt + (x >> 3)] & 0x80 >> (x & 7)) != 0) r.Px[y * r.En + x] = 0;
        return Buyut(r, kx, ky);
    }

    static GriResim SutunDuzeni(ReadOnlySpan<byte> v, int en, int boy)
    {
        var r = new GriResim(Math.Max(1, en), Math.Max(1, boy));
        for (int x = 0; x < en; x++)
            for (int y = 0; y < boy; y++)
                if ((v[x * boy / 8 + (y >> 3)] & 0x80 >> (y & 7)) != 0) r[x, y] = 0;
        return r;
    }

    static GriResim Buyut(GriResim r, int kx, int ky)
    {
        if (kx == 1 && ky == 1) return r;
        var b = new GriResim(r.En * kx, r.Boy * ky);
        for (int y = 0; y < b.Boy; y++) for (int x = 0; x < b.En; x++) b[x, y] = r[x / kx, y / ky];
        return b;
    }

    void Grafik(ReadOnlySpan<byte> v)
    {
        if (v.Length < 2) return;
        if (v[1] is 2 or 50) { if (_grafik is not null) ResimBas(_grafik, "[resim]"); _grafik = null; return; }
        if (v[1] == 112 && v.Length > 10)
        {
            int en = v[6] | v[7] << 8, boy = v[8] | v[9] << 8, bayt = (en + 7) / 8;
            if (v.Length - 10 >= bayt * boy) _grafik = Raster(v[10..], bayt, boy, Math.Max(1, (int)v[3]), Math.Max(1, (int)v[4]));
        }
        else if (v[1] is 69 or 85) Uyar(Dil.T("Fiş, yazıcının belleğine yüklü bir logoyu istiyor. Sanal yazıcıda bu logo yok."));
    }

    void IkiBoyutlu(ReadOnlySpan<byte> v)
    {
        if (v.Length < 2) return;
        int cn = v[0], fn = v[1], n = v.Length > 2 ? v[2] : 0;
        if (cn == 49)
            switch (fn)
            {
                case 67: _qrBoy = Math.Clamp(n, 1, 16); break;
                case 69: _qrHata = n switch { 49 => ErrorCorrectionLevel.M, 50 => ErrorCorrectionLevel.Q, 51 => ErrorCorrectionLevel.H, _ => ErrorCorrectionLevel.L }; break;
                case 80: _qrVeri = v[3..].ToArray(); break;
                case 81 when _qrVeri.Length > 0:
                    var metin = Utf8Coz(_qrVeri);
                    var r = Kodlar.Qr(metin, _qrBoy, _qrHata, 0);
                    ResimBas(r, $"[QR: {metin}]");
                    break;
            }
        else if (cn == 48)
        {
            if (fn == 80) _pdfVeri = v[3..].ToArray();
            else if (fn == 81 && _pdfVeri.Length > 0) ResimBas(Kodlar.Cubuk(BarcodeFormat.PDF_417, Utf8Coz(_pdfVeri), 2, 0), "[PDF417]");
        }
        else if (fn == 81) Uyar(Dil.T("Desteklenmeyen bir 2B kod türü atlandı."));
    }

    static string Utf8Coz(byte[] v)
    {
        try { return new UTF8Encoding(false, true).GetString(v); } catch (ArgumentException) { return Encoding.Latin1.GetString(v); }
    }

    void Barkod(ReadOnlySpan<byte> p)
    {
        int m = p[2];
        var v = Encoding.Latin1.GetString(m >= 65 ? p[4..] : p[3..^1]);
        BarcodeFormat? f = (m >= 65 ? m - 65 : m) switch
        {
            0 => BarcodeFormat.UPC_A, 1 => BarcodeFormat.UPC_E, 2 => BarcodeFormat.EAN_13, 3 => BarcodeFormat.EAN_8, 4 => BarcodeFormat.CODE_39,
            5 => BarcodeFormat.ITF, 6 => BarcodeFormat.CODABAR, 7 => BarcodeFormat.CODE_93, 8 or 9 => BarcodeFormat.CODE_128, _ => null
        };
        if (f == BarcodeFormat.CODE_128)
        {
            v = v.Replace("{A", "").Replace("{B", "").Replace("{{", "{");
            if (v.Contains("{C")) // C kümesi: her bayt iki rakam
                v = string.Concat(v.Split("{C").Select((s, i) => i == 0 ? s : string.Concat(s.Select(c => c < 100 ? ((int)c).ToString("00") : ""))));
        }
        try
        {
            if (f is null) throw new ArgumentException();
            var r = Kodlar.Cubuk(f.Value, v, _barW, _barH);
            while (r.En > _alan && _barW > 1 && !_olc) r = Kodlar.Cubuk(f.Value, v, --_barW, _barH);
            void Etiket() { foreach (var h in v) { double en = 12; _satir.Add((_olc ? null : Harf(h.ToString(), en), _x, en, 24)); _satirMetni.Append(h); _x += en; } SatirBas(); }
            if (_satir.Count > 0) SatirBas();
            if (_barYazi is 1 or 3) Etiket();
            ResimBas(r, "[barkod]");
            if (_barYazi is 2 or 3) Etiket();
        }
        catch (Exception e) when (e is ArgumentException or System.FormatException or WriterException) { Uyar(Dil.F("Barkod çizilemedi: \"{0}\" bu türe uygun değil.", v)); }
    }

    // ---------- sonuç ----------
    FisSonucu Bitir(KagitEni kagit)
    {
        int boy = Math.Max(1, (int)Math.Ceiling(Math.Max(_y, _parca.Count == 0 ? 0 : _parca.Max(p => p.y + p.r.Boy))));
        var r = new GriResim(CiktiEni, boy);
        foreach (var (g, y) in _parca) r.Yapistir(g, 0, y);
        return new(r, kagit, _kesim, _uyari, _metin.ToString().TrimEnd(), _cekmece > 0);
    }
}

/// <summary>QR ve çubuk kod üretimi (uygulamanın QR sayfası da bunu kullanır).</summary>
public static class Kodlar
{
    public static GriResim Qr(string metin, int modul, ErrorCorrectionLevel hata, int kenar = 2)
    {
        var m = new QRCodeWriter().encode(metin, BarcodeFormat.QR_CODE, 0, 0, new Dictionary<EncodeHintType, object>
        {
            [EncodeHintType.ERROR_CORRECTION] = hata, [EncodeHintType.MARGIN] = kenar, [EncodeHintType.CHARACTER_SET] = "UTF-8"
        });
        return Ciz(m, modul, modul);
    }

    /// <summary>Kağıda sığan en büyük QR.</summary>
    public static GriResim QrSigdir(string metin, int enFazla, ErrorCorrectionLevel hata)
    {
        var t = Qr(metin, 1, hata);
        if (t.En > enFazla) throw new ArgumentException(Dil.T("Metin bu boyuttaki QR koda sığmıyor."));
        return Qr(metin, Math.Max(1, enFazla / t.En), hata);
    }

    public static GriResim Cubuk(BarcodeFormat f, string metin, int modul, int boy)
    {
        var m = new MultiFormatWriter().encode(metin, f, 1, 1, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0 });
        return f == BarcodeFormat.PDF_417 ? Ciz(m, modul, modul) : Ciz(m, modul, boy, tekSatir: true);
    }

    static GriResim Ciz(BitMatrix m, int kx, int ky, bool tekSatir = false)
    {
        int h = tekSatir ? 1 : m.Height;
        var r = new GriResim(m.Width * kx, h * ky);
        for (int y = 0; y < r.Boy; y++) for (int x = 0; x < r.En; x++) if (m[x / kx, y / ky]) r[x, y] = 0;
        return r;
    }
}
