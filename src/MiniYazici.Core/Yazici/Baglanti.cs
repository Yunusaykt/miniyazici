using System.Collections.Concurrent;
using System.Runtime.InteropServices.WindowsRuntime;
using MiniYazici.Core.Goruntu;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;

namespace MiniYazici.Core.Yazici;

public enum BaglantiDurumu { Kopuk, Araniyor, Baglaniyor, Bagli }

public sealed record BulunanYazici(ulong Adres, string Ad, int Sinyal)
{
    public string AdresMetni => AdresYaz(Adres);
    public static string AdresYaz(ulong a) => string.Join(":", Enumerable.Range(0, 6).Select(i => ((a >> (40 - i * 8)) & 255).ToString("X2")));
    public static ulong AdresOku(string s) => Convert.ToUInt64(s.Replace(":", ""), 16);
}

public sealed record YaziciBilgisi(string Ad, string Adres, string Surum, int Mtu);

/// <summary>Yazıcının tek Bluetooth bağlantısı. Aynı anda tek iş çalışır; hepsi <see cref="_sira"/> kilidinden geçer.</summary>
public sealed class Baglanti : IAsyncDisposable
{
    static readonly Guid Servis = Kisa(0xAE30), KKomut = Kisa(0xAE01), KBildirim = Kisa(0xAE02), KVeri = Kisa(0xAE03);
    static Guid Kisa(int k) => new($"0000{k:x4}-0000-1000-8000-00805f9b34fb");

    readonly SemaphoreSlim _sira = new(1, 1);
    readonly ConcurrentDictionary<Komut, TaskCompletionSource<byte[]>> _bekleyen = new();
    BluetoothLEDevice? _cihaz;
    GattSession? _oturum;
    GattDeviceService? _servis;
    GattCharacteristic? _komut, _bildirim, _veri;
    volatile bool _dur; // yazıcı "yavaşla" dedi

    public BaglantiDurumu Durum { get; private set; } = BaglantiDurumu.Kopuk;
    public YaziciBilgisi? Bilgi { get; private set; }
    public YaziciDurumu? SonDurum { get; private set; }
    public event Action? Degisti;
    public event Action<string>? Gunluk;

    void Ayarla(BaglantiDurumu d) { if (Durum == d) return; Durum = d; Degisti?.Invoke(); }

    // ---------- arama ----------
    public static async Task<bool> BluetoothAcikMi()
    {
        try
        {
            var a = await BluetoothAdapter.GetDefaultAsync();
            if (a is null) return false;
            var r = await a.GetRadioAsync();
            return r?.State == RadioState.On;
        }
        catch { return false; }
    }

    static bool Uygun(string ad) => ad.StartsWith("MXW", StringComparison.OrdinalIgnoreCase);

    /// <param name="adres">Verilirse o cihaz görülür görülmez arama biter.</param>
    public static async Task<List<BulunanYazici>> Ara(TimeSpan sure, ulong? adres = null, CancellationToken ct = default)
    {
        var bulunan = new ConcurrentDictionary<ulong, BulunanYazici>();
        var bitti = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var g = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        g.Received += (_, a) =>
        {
            var ad = a.Advertisement.LocalName;
            if (!Uygun(ad) && a.BluetoothAddress != adres) return;
            bulunan[a.BluetoothAddress] = new(a.BluetoothAddress, ad == "" ? "MXW01" : ad, a.RawSignalStrengthInDBm);
            if (a.BluetoothAddress == adres) bitti.TrySetResult();
        };
        try
        {
            g.Start();
            await Task.WhenAny(bitti.Task, Task.Delay(sure, ct));
            ct.ThrowIfCancellationRequested();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new YaziciException(Dil.T("Bluetooth araması başlatılamadı. Bluetooth açık mı?"));
        }
        finally { try { g.Stop(); } catch { } }
        return [.. bulunan.Values.OrderByDescending(b => b.Sinyal)];
    }

    // ---------- bağlanma ----------
    public async Task Baglan(ulong adres, CancellationToken ct = default)
    {
        await _sira.WaitAsync(ct);
        try
        {
            if (Durum == BaglantiDurumu.Bagli) return;
            await BaglanIc(adres, ct);
        }
        finally { _sira.Release(); }
    }

    async Task BaglanIc(ulong adres, CancellationToken ct)
    {
        Birak();
        Ayarla(BaglantiDurumu.Baglaniyor);
        try
        {
            _cihaz = await BluetoothLEDevice.FromBluetoothAddressAsync(adres).AsTask(ct)
                     ?? throw new YaziciException(Dil.T("Yazıcı bulunamadı. Açık mı?"));
            _oturum = await GattSession.FromDeviceIdAsync(_cihaz.BluetoothDeviceId).AsTask(ct);
            _oturum.MaintainConnection = true;
            var s = await _cihaz.GetGattServicesForUuidAsync(Servis, BluetoothCacheMode.Uncached).AsTask(ct);
            if (s.Status != GattCommunicationStatus.Success || s.Services.Count == 0)
                throw new YaziciException(Dil.T("Yazıcıya bağlanılamadı. Açık mı, telefona ya da başka bir programa bağlı mı?"));
            _servis = s.Services[0];
            var k = await _servis.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(ct);
            if (k.Status != GattCommunicationStatus.Success)
                throw new YaziciException(Dil.T("Yazıcı başka bir program tarafından kullanılıyor."));
            GattCharacteristic Bul(Guid g) => k.Characteristics.FirstOrDefault(c => c.Uuid == g) ?? throw new YaziciException(Dil.T("Bu yazıcı modeli desteklenmiyor."));
            _komut = Bul(KKomut); _bildirim = Bul(KBildirim); _veri = Bul(KVeri);
            _bildirim.ValueChanged += Geldi;
            var n = await _bildirim.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify).AsTask(ct);
            if (n != GattCommunicationStatus.Success) throw new YaziciException(Dil.T("Yazıcı yanıt kanalını açmadı. Kapatıp açmayı deneyin."));
            _cihaz.ConnectionStatusChanged += BaglantiDegisti;

            SonDurum = Protokol.DurumCoz(await Sor(Komut.Durum, 5, ct));
            string surum = "";
            try { surum = new string([.. (await Sor(Komut.Surum, 3, ct)).TakeWhile(b => b is >= 0x20 and < 0x7F).Select(b => (char)b)]); }
            catch (YaziciException) { /* sürüm bilgisi şart değil */ }
            Bilgi = new(string.IsNullOrEmpty(_cihaz.Name) ? "MXW01" : _cihaz.Name, BulunanYazici.AdresYaz(adres), surum, _oturum.MaxPduSize);
            Ayarla(BaglantiDurumu.Bagli);
        }
        catch
        {
            Birak();
            Ayarla(BaglantiDurumu.Kopuk);
            throw;
        }
    }

    void BaglantiDegisti(BluetoothLEDevice d, object _)
    {
        if (d.ConnectionStatus != BluetoothConnectionStatus.Disconnected || !ReferenceEquals(d, _cihaz)) return;
        foreach (var b in _bekleyen) b.Value.TrySetException(new YaziciException(Dil.T("Yazıcı bağlantısı koptu.")));
        Ayarla(BaglantiDurumu.Kopuk);
    }

    void Birak()
    {
        if (_bildirim is not null) _bildirim.ValueChanged -= Geldi;
        if (_cihaz is not null) _cihaz.ConnectionStatusChanged -= BaglantiDegisti;
        _komut = _bildirim = _veri = null;
        try { _servis?.Dispose(); } catch { }
        try { _oturum?.Dispose(); } catch { }
        try { _cihaz?.Dispose(); } catch { }
        _servis = null; _oturum = null; _cihaz = null; _dur = false;
    }

    public async Task Kes()
    {
        await _sira.WaitAsync();
        try { Birak(); Ayarla(BaglantiDurumu.Kopuk); }
        finally { _sira.Release(); }
    }

    public async ValueTask DisposeAsync() { await Kes(); }

    // ---------- komutlar ----------
    void Geldi(GattCharacteristic _, GattValueChangedEventArgs e)
    {
        var ham = e.CharacteristicValue.ToArray();
        if (!Protokol.Coz(ham, out var k, out var y)) { Gunluk?.Invoke("Tanınmayan yanıt: " + Convert.ToHexString(ham)); return; }
        if (k == Komut.Akis) { _dur = y.Length > 0 && y[0] != 0; Gunluk?.Invoke("Akış denetimi: " + Convert.ToHexString(y)); return; }
        if (_bekleyen.TryRemove(k, out var t)) t.TrySetResult(y);
        else if (k == Komut.Durum && y.Length >= 7) { SonDurum = Protokol.DurumCoz(y); Degisti?.Invoke(); } // baskı sırasında kendiliğinden gelir
        else Gunluk?.Invoke($"Kendiliğinden gelen yanıt {(byte)k:X2}: {Convert.ToHexString(y)}");
    }

    async Task Yaz(GattCharacteristic? k, byte[] d, CancellationToken ct)
    {
        if (k is null) throw new YaziciException(Dil.T("Yazıcı bağlı değil."));
        GattCommunicationStatus s;
        try { s = await k.WriteValueAsync(d.AsBuffer(), GattWriteOption.WriteWithoutResponse).AsTask(ct); }
        catch (Exception e) when (e is not OperationCanceledException) { throw new YaziciException(Dil.T("Yazıcı bağlantısı koptu.")); }
        if (s != GattCommunicationStatus.Success) throw new YaziciException(Dil.T("Yazıcı bağlantısı koptu."));
    }

    Task<byte[]> Bekle(Komut k, double sn, CancellationToken ct)
    {
        var t = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _bekleyen[k] = t;
        return Ic();
        async Task<byte[]> Ic()
        {
            try { return await t.Task.WaitAsync(TimeSpan.FromSeconds(sn), ct); }
            catch (TimeoutException) { throw new YaziciException(Dil.T("Yazıcı yanıt vermedi.")); }
            finally { _bekleyen.TryRemove(new KeyValuePair<Komut, TaskCompletionSource<byte[]>>(k, t)); }
        }
    }

    async Task<byte[]> Sor(Komut k, double sn, CancellationToken ct, params byte[] yuk)
    {
        var b = Bekle(k, sn, ct);
        try { await Yaz(_komut, Protokol.Paket(k, yuk.Length == 0 ? [0] : yuk), ct); }
        catch { _bekleyen.TryRemove(k, out var t); t?.TrySetCanceled(); try { await b; } catch { } throw; }
        return await b;
    }

    public async Task<YaziciDurumu> DurumOku(CancellationToken ct = default)
    {
        await _sira.WaitAsync(ct);
        try { return await DurumIc(ct); }
        finally { _sira.Release(); }
    }

    async Task<YaziciDurumu> DurumIc(CancellationToken ct)
    {
        var d = Protokol.DurumCoz(await Sor(Komut.Durum, 5, ct));
        if (d != SonDurum) { SonDurum = d; Degisti?.Invoke(); }
        return d;
    }

    /// <summary>
    /// Kağıdı ileri (artı) ya da geri (eksi) sürer. A3/A4'ün birimi milimetredir, nokta satırı değil:
    /// 80 gönderildiğinde kağıt yaklaşık 77 mm geri gitti (27.12.2026, çıktı üzerinde üç yerden ölçüldü).
    /// </summary>
    public async Task KagitSur(int mm, CancellationToken ct = default)
    {
        await _sira.WaitAsync(ct);
        try
        {
            int n = Math.Min(Math.Abs(mm), 100);
            await Sor(mm >= 0 ? Komut.KagitIleri : Komut.KagitGeri, 6 + n / 5.0, ct, (byte)n, 0);
            await Task.Delay(200 + n * 30, ct); // onay hareket bitmeden geliyor
        }
        finally { _sira.Release(); }
    }

    /// <param name="koyuluk">0..100</param>
    public async Task Bas(BaskiVerisi v, int koyuluk, IProgress<double>? ilerleme = null, CancellationToken ct = default)
    {
        bool basladi = false;
        await _sira.WaitAsync(ct);
        try
        {
            var d = await DurumIc(ct);
            if (d.Hata != YaziciHatasi.Yok) throw new YaziciException(d.HataMetni);
            int satir = Math.Max(v.Boy, BaskiVerisi.EnAzSatir), sb = v.SatirBayt;
            var veri = v.Veri;
            if (satir != v.Boy) Array.Resize(ref veri, satir * sb);
            await Yaz(_komut, Protokol.Paket(Komut.Koyuluk, Protokol.Isi(koyuluk, v.GriTon)), ct);
            await Task.Delay(60, ct);
            // Kağıt sürme ya da önceki iş sürerken yazıcı yeni baskıyı reddeder; hareket bitene kadar kısa aralıklarla yeniden sor
            for (int deneme = 0; ; deneme++)
            {
                var kabul = Bekle(Komut.Bas, 6, ct);
                await Yaz(_komut, Protokol.BasPaketi(satir, v.GriTon), ct);
                var y = await kabul;
                if (y.Length == 0 || y[0] == 0) { if (deneme > 0) Gunluk?.Invoke($"Baskı {deneme + 1}. denemede kabul edildi"); break; }
                if (deneme == 12) throw new YaziciException(Dil.T("Yazıcı baskıyı kabul etmedi. Kapatıp açmayı deneyin."));
                await Task.Delay(300, ct);
            }

            basladi = true;
            var bitti = Bekle(Komut.BaskiBitti, 45 + satir / (v.GriTon ? 8.0 : 20.0), ct);
            try
            {
                int parca = Math.Max(1, Math.Min(480, (_oturum?.MaxPduSize ?? 64) - 3) / sb) * sb;
                if (parca + 3 > (_oturum?.MaxPduSize ?? 512)) parca = 20; // çok küçük MTU
                for (int i = 0; i < veri.Length; i += parca)
                {
                    ct.ThrowIfCancellationRequested();
                    for (int b = 0; _dur && b < 250; b++) await Task.Delay(20, ct);
                    int n = Math.Min(parca, veri.Length - i);
                    await Yaz(_veri, veri.AsSpan(i, n).ToArray(), ct);
                    await Task.Delay(v.GriTon ? 12 : 25, ct);
                    ilerleme?.Report((double)(i + n) / veri.Length * 0.9);
                }
                await Yaz(_komut, Protokol.Paket(Komut.VeriBitti, 0), ct);
                await bitti;
                ilerleme?.Report(1);
            }
            catch
            {
                _bekleyen.TryRemove(Komut.BaskiBitti, out var t); t?.TrySetCanceled();
                try { await bitti; } catch { }
                try { await Yaz(_komut, Protokol.Paket(Komut.Iptal, 0), CancellationToken.None); } catch { }
                throw;
            }
            try { await DurumIc(ct); } catch (YaziciException) { }
        }
        catch (YaziciException e) { e.BaskiBasladi = basladi; throw; }
        finally { _sira.Release(); }
    }
}
