using System.IO;
using System.Net;
using System.Net.Sockets;
using MiniYazici.Core.Yazici;

namespace MiniYazici.Core.EscPos;

public sealed record AgIsi(byte[] Veri, string Gonderen, DateTime Zaman);

/// <summary>Ağda IP:9100 adresinde bekleyen ESC/POS yazıcısı. Durum sorularını gerçek fiş yazıcısı gibi yanıtlar.</summary>
public sealed class AgYazicisi : IDisposable
{
    TcpListener? _dinleyici;
    CancellationTokenSource? _dur;

    public IPEndPoint? Adres { get; private set; }
    public bool Calisiyor => Adres is not null;
    public event Action<AgIsi>? IsGeldi;
    public event Action<string>? Gunluk;
    /// <summary>Kağıt bitti / hata bilgisini soran programa gerçek durumu bildirmek için.</summary>
    public Func<YaziciDurumu?>? DurumKaynagi { get; set; }
    public TimeSpan KesimSonrasiBekleme { get; set; } = TimeSpan.FromMilliseconds(700);
    public TimeSpan BostaBekleme { get; set; } = TimeSpan.FromSeconds(3);

    public void Baslat(IPAddress ip, int port)
    {
        Durdur();
        var d = new TcpListener(ip, port) { ExclusiveAddressUse = true };
        try { d.Start(16); }
        catch (SocketException e)
        {
            throw new YaziciException(e.SocketErrorCode switch
            {
                SocketError.AddressAlreadyInUse or SocketError.AccessDenied => Dil.F("{0}:{1} başka bir program tarafından kullanılıyor.", ip, port),
                SocketError.AddressNotAvailable => Dil.F("{0} adresi bu bilgisayarda tanımlı değil.", ip),
                _ => Dil.F("{0}:{1} açılamadı: {2}", ip, port, e.Message)
            });
        }
        _dinleyici = d; _dur = new();
        Adres = (IPEndPoint)d.LocalEndpoint;
        _ = Dinle(d, _dur.Token);
    }

    public void Durdur()
    {
        _dur?.Cancel(); _dinleyici?.Stop();
        _dur = null; _dinleyici = null; Adres = null;
    }

    public void Dispose() => Durdur();

    async Task Dinle(TcpListener d, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient c;
            try { c = await d.AcceptTcpClientAsync(ct); }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { return; }
            catch (SocketException) { continue; }
            _ = Isle(c, ct);
        }
    }

    async Task Isle(TcpClient c, CancellationToken ct)
    {
        using var _ = c;
        c.NoDelay = true;
        string kim = (c.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "?";
        var ak = c.GetStream();
        var veri = new List<byte>(); var tampon = new byte[64 * 1024];
        int okunan = 0; bool dolu = false, kesildi = false;

        void Gonder()
        {
            if (dolu) IsGeldi?.Invoke(new([.. veri], kim, DateTime.Now));
            veri.Clear(); okunan = 0; dolu = kesildi = false;
        }

        try
        {
            Task<int>? oku = null;
            while (true)
            {
                oku ??= ak.ReadAsync(tampon, ct).AsTask();
                if (dolu)
                {
                    // Bağlantıyı açık tutan programlarda fişin bittiğini sessizlikten anla
                    bool yarim = okunan < veri.Count;
                    var sure = yarim ? TimeSpan.FromSeconds(30) : kesildi ? KesimSonrasiBekleme : BostaBekleme;
                    if (await Task.WhenAny(oku, Task.Delay(sure, ct)) != oku) { ct.ThrowIfCancellationRequested(); Gonder(); continue; }
                }
                int n = await oku; oku = null;
                if (n == 0) break;
                veri.AddRange(tampon.AsSpan(0, n));
                if (veri.Count > 64 << 20) throw new InvalidOperationException("64 MB'tan büyük iş");
                var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(veri).ToArray();
                while (Ayirici.Sonraki(span, okunan, out var b))
                {
                    var y = Yanit(b, span);
                    if (y is not null) await ak.WriteAsync(y, ct);
                    if (b.Grup == 0 && b.Kod > 0x20 || b.Grup == 0x1D && b.Kod is (byte)'v' or (byte)'k' or (byte)'(' or (byte)'8' || b.Grup == 0x1B && b.Kod == (byte)'*') { dolu = true; kesildi = false; }
                    if (b.Grup == 0x1D && b.Kod == (byte)'V' || b.Grup == 0x1B && b.Kod is (byte)'i' or (byte)'m') kesildi = true;
                    okunan += b.Uzunluk;
                }
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e) when (e is IOException or SocketException) { Gunluk?.Invoke($"{kim}: bağlantı yarıda kesildi"); }
        catch (Exception e) { Gunluk?.Invoke($"{kim}: {e.Message}"); }
        Gonder();
    }

    /// <summary>Durum ve kimlik sorularının yanıtı; soru değilse null.</summary>
    byte[]? Yanit(Belirtec b, byte[] d)
    {
        var s = DurumKaynagi?.Invoke();
        bool kagitYok = s?.Hata == YaziciHatasi.KagitYok, hata = s is not null && s.Hata != YaziciHatasi.Yok;
        if (b.Grup == 0x10 && b.Kod == 4)
            return d[b.Bas + 2] switch
            {
                1 => [(byte)(0x12 | (hata ? 0x08 : 0))],
                2 => [(byte)(0x12 | (kagitYok ? 0x20 : hata ? 0x40 : 0))],
                3 => [(byte)(0x12 | (hata && !kagitYok ? 0x40 : 0))],
                4 => [(byte)(0x12 | (kagitYok ? 0x60 : 0))],
                _ => [0x12]
            };
        if (b.Grup != 0x1D) return null;
        byte n = b.Uzunluk > 2 ? d[b.Bas + 2] : (byte)0;
        return b.Kod switch
        {
            (byte)'r' => [(byte)(n % 48 == 1 && kagitYok ? 0x0C : 0)],
            (byte)'a' when n != 0 => [(byte)(0x10 | (hata ? 0x08 : 0)), 0, (byte)(kagitYok ? 0x0C : 0), 0],
            (byte)'I' => n switch
            {
                1 or 49 => [0x20], 2 or 50 => [0x02], 3 or 51 => [0x01],
                65 => Metin("1.0"), 66 => Metin("EPSON"), 67 => Metin("TM-T20II"), 68 => Metin("MXW01"), _ => Metin("")
            },
            _ => null
        };
        static byte[] Metin(string t) => [0x5F, .. System.Text.Encoding.ASCII.GetBytes(t), 0];
    }
}
