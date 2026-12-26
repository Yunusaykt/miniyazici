using System.IO;
using System.Net;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Goruntu;
using MiniYazici.Core.Ipp;
using MiniYazici.Core.Sistem;

namespace MiniYazici.Core.Yazici;

public enum IsDurumu { OnayBekliyor, Sirada, Basiliyor, Bitti, Hata, Iptal, Ekranda }

public sealed class BaskiIsi
{
    public required string Ad { get; init; }
    public required string Kaynak { get; init; } // "Ev", "İş", "Ctrl+P"
    public required BaskiVerisi Veri { get; init; }
    public int Koyuluk { get; init; } = 75;
    public int Kopya { get; init; } = 1;
    public byte[]? Ham { get; init; }
    public string Metin { get; init; } = "";
    public List<string> Uyarilar { get; init; } = [];
    public string Id { get; } = $"{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Interlocked.Increment(ref _sayac) % 1000:000}";
    public DateTime Zaman { get; } = DateTime.Now;
    public IsDurumu Durum { get; internal set; } = IsDurumu.Sirada;
    public double Ilerleme { get; internal set; }
    public string Aciklama { get; internal set; } = "";
    internal CancellationTokenSource Iptal { get; } = new();
    static int _sayac;
    public bool Suruyor => Durum is IsDurumu.OnayBekliyor or IsDurumu.Sirada or IsDurumu.Basiliyor;
}

/// <summary>Bağlantıyı ayakta tutar, işleri sırayla basar, iş modu ve Ctrl+P girişlerini yönetir.</summary>
public sealed class Yonetici : IAsyncDisposable
{
    public Ayarlar Ayar { get; }
    public Baglanti Baglanti { get; } = new();
    public AgYazicisi AgYazicisi { get; } = new();
    public IppSunucusu Ipp { get; } = new();
    readonly List<BaskiIsi> _isler = [];
    readonly SemaphoreSlim _uyan = new(0);
    readonly CancellationTokenSource _kapan = new();
    readonly SemaphoreSlim _agKilidi = new(1, 1);
    readonly VarsayilanYazici _varsayilan;
    Timer? _varsayilanBak;
    Task? _dongu;
    bool _elleKesildi;
    DateTime _sonDeneme = DateTime.MinValue, _sonDurum = DateTime.MinValue;
    int _basarisiz;
    /// <summary>Yazıcı her işten sonra kağıdı kesme ağzına kadar kendiliğinden sürer (çıktılarda 13-16 mm ölçüldü). Bunun güvenle geri alınabilecek kısmı (mm).</summary>
    const int GeriSarma = 8;
    volatile bool _pay;

    public string AgHatasi { get; private set; } = "";
    public string CtrlPHatasi { get; private set; } = "";
    public string BaglantiHatasi { get; private set; } = "";
    public bool Araniyor { get; private set; }

    /// <summary>Bağlantı, durum ya da kuyrukta değişiklik (arka plan iş parçacığından gelir).</summary>
    public event Action? Degisti;
    public event Action<BaskiIsi>? IsEklendi, IsBitti;
    public event Action<string>? Gunluk;

    public Yonetici(Ayarlar a)
    {
        Ayar = a;
        _varsayilan = new(YoneticiIsleri.YaziciAdi, VarsayilanYazici.WindowsAl, VarsayilanYazici.WindowsYap, () => DateTime.UtcNow, a.OncekiVarsayilan);
        Baglanti.Degisti += () => { if (Baglanti.Durum != BaglantiDurumu.Bagli || Baglanti.SonDurum is { Hata: not YaziciHatasi.Yok }) _pay = false; Degisti?.Invoke(); };
        Baglanti.Gunluk += s => Gunluk?.Invoke(s);
        AgYazicisi.Gunluk += s => Gunluk?.Invoke(s);
        AgYazicisi.DurumKaynagi = Ipp.DurumKaynagi = () => Baglanti.Durum == BaglantiDurumu.Bagli ? Baglanti.SonDurum : null;
        AgYazicisi.IsGeldi += i => FisGeldi(i.Veri, Dil.T("Fiş"));
        Ipp.IsGeldi += i => _ = CtrlPGeldi(i);
        Ipp.Gunluk += s => Gunluk?.Invoke(s);
    }

    public IReadOnlyList<BaskiIsi> Isler { get { lock (_isler) return [.. _isler]; } }

    public void Baslat()
    {
        // Program yeniden kurulduysa ya da ayarlar sıfırlandıysa daha önce kurulmuş sanal adresi benimse
        if (Ayar.SanalIp == "" && YoneticiIsleri.KuruluIp is { Length: > 0 } ip) { Ayar.SanalIp = ip; Ayar.Kaydet(); }
        _dongu = Task.Run(Dongu);
        _varsayilanBak = new(_ => VarsayilaniKoru(), null, 0, 3000);
        System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += (_, _) => _ = AgiUygula();
        _ = AgiUygula();
        CtrlPUygula();
    }

    // ---------- girişler ----------
    /// <summary>İş modunun dinleyeceği adres; sanal IP kurulmadıysa null.</summary>
    public IPAddress? HedefIp() => Ayar.IpTuru switch
    {
        IpTuru.YalnizBuBilgisayar => IPAddress.Loopback,
        IpTuru.Bilgisayar => Ag.Birincil(Ayar.SanalIp)?.Ip,
        _ => Ag.BuBilgisayarda(Ayar.SanalIp) ? IPAddress.Parse(Ayar.SanalIp) : null
    };

    public async Task AgiUygula()
    {
        await _agKilidi.WaitAsync();
        try
        {
            var ip = Ayar.Mod == Mod.Is ? HedefIp() : null;
            var istenen = ip is null ? null : new IPEndPoint(ip, Ayar.IsPortu);
            if (istenen is not null && istenen.Equals(AgYazicisi.Adres)) return;
            AgYazicisi.Durdur(); AgHatasi = "";
            if (Ayar.Mod == Mod.Is)
            {
                if (istenen is null) AgHatasi = Ayar.IpTuru == IpTuru.Sanal ? (Ayar.SanalIp == "" ? Dil.T("Sanal IP henüz kurulmadı.") : Dil.F("Sanal IP {0} şu an etkin değil (ağ değişmiş olabilir).", Ayar.SanalIp)) : Dil.T("Ağ bağlantısı yok.");
                else try { AgYazicisi.Baslat(istenen.Address, istenen.Port); } catch (YaziciException e) { AgHatasi = e.Message; }
            }
        }
        finally { _agKilidi.Release(); Degisti?.Invoke(); }
    }

    public void VarsayilaniKoru(bool isGeldi = false)
    {
        if (!Ayar.VarsayilaniKoru) return;
        try
        {
            if ((isGeldi ? _varsayilan.IsGeldi() : _varsayilan.Bak()) is { } eski) Gunluk?.Invoke("Varsayılan yazıcı geri kondu: " + eski);
            if ((_varsayilan.Onceki ?? "") != Ayar.OncekiVarsayilan) { Ayar.OncekiVarsayilan = _varsayilan.Onceki ?? ""; Ayar.Kaydet(); }
        }
        catch (Exception e) { Gunluk?.Invoke("Varsayılan yazıcı denetlenemedi: " + e.Message); }
    }

    public void CtrlPUygula()
    {
        CtrlPHatasi = "";
        if (!Ayar.CtrlP) Ipp.Dispose();
        else try { Ipp.Baslat(); } catch (YaziciException e) { CtrlPHatasi = e.Message; }
        Degisti?.Invoke();
    }

    /// <summary>Gelen ESC/POS verisini çizip ayara göre basar, onaya bırakır ya da yalnızca gösterir.</summary>
    public BaskiIsi FisGeldi(byte[] veri, string ad)
    {
        FisSonucu s;
        try { s = Cizici.Ciz(veri, Ayar.KagitEni, Ayar.SatirSigdir); }
        catch (Exception e) { Gunluk?.Invoke("Fiş çözülemedi: " + e); s = new(new GriResim(384, 1), KagitEni.Mm58, [], [Dil.F("Fiş çözülemedi: {0}", e.Message)], "", false); }
        var uy = s.Uyarilar.ToList();
        if (s.CekmeceAcildi) uy.Add(Dil.T("Para çekmecesi açma komutu geldi (bu yazıcıda çekmece çıkışı yok)."));
        var ilk = s.Metin.Split('\n').Select(m => m.Trim()).FirstOrDefault(m => m.Length > 1 && m.Any(char.IsLetter) && !m.StartsWith('[') && !m.StartsWith('✂'));
        var i = new BaskiIsi
        {
            Ad = ilk is null ? ad : $"{ad}: {(ilk.Length > 40 ? ilk[..40] + "…" : ilk)}", Kaynak = "İş", Ham = veri, Metin = s.Metin, Uyarilar = uy, Koyuluk = Ayar.FisKoyulugu,
            Veri = BaskiVerisi.Olustur(FisHazirla(s), Kalite.Normal, Noktalama.Esik, 160, guclendir: Ayar.InceGuclendir)
        };
        Ekle(i, Ayar.IsDavranisi switch { IsDavranisi.OnceSor => IsDurumu.OnayBekliyor, IsDavranisi.YalnizEkran => IsDurumu.Ekranda, _ => IsDurumu.Sirada });
        return i;
    }

    /// <summary>Fazla boşluğu atar, birden çok fiş varsa aralarına kesim çizgisi koyar.</summary>
    GriResim FisHazirla(FisSonucu s)
    {
        var p = new List<GriResim>(); int bas = 0;
        foreach (var k in s.Kesimler.Append(s.Resim.Boy))
        {
            if (k - bas > 4 && s.Resim.Kirp(0, bas, 384, k - bas).BeyaziKirp(yanlar: false) is { } f)
            {
                if (p.Count > 0)
                {
                    int o = Ayar.KagitTasarrufu ? 12 : 24; var c = new GriResim(384, 2 * o + 1);
                    if (Ayar.KesimCizgisi) for (int x = 0; x < 384; x++) if (x / 8 % 2 == 0) c[x, o] = c[x, o + 1] = 0;
                    p.Add(c);
                }
                p.Add(f);
            }
            bas = k;
        }
        return p.Count == 0 ? new GriResim(384, 1) : Boslukla(GriResim.AltAlta(p));
    }

    /// <summary>Baskıya son hali: kağıt tasarrufu açıksa baştaki, sondaki ve aradaki uzun boşlukları atar, sona istenen payı ekler.</summary>
    public GriResim Boslukla(GriResim r)
    {
        if (Ayar.KagitTasarrufu) r = (r.BeyaziKirp(yanlar: false) ?? r).BoslukDaralt((int)(4 * BaskiVerisi.NoktaMm));
        int b = (int)(Ayar.SonBosluk * BaskiVerisi.NoktaMm);
        if (b <= 0) return r;
        var y = new GriResim(r.En, r.Boy + b); Buffer.BlockCopy(r.Px, 0, y.Px, 0, r.Px.Length);
        return y;
    }

    async Task CtrlPGeldi(CtrlPIsi c)
    {
        VarsayilaniKoru(isGeldi: true);
        try
        {
            List<GriResim> sayfalar = [];
            if (c.Tur == "image/pwg-raster") sayfalar.AddRange(PwgRaster.Oku(c.Belge));
            else
            {
                using var b = await BelgeOkuyucu.Ac(c.Belge);
                var hepsi = Enumerable.Range(0, Math.Min(60, b.SayfaSayisi)).ToList();
                for (int i = 0; i < b.SayfaSayisi; i++) if (await b.Sayfa(i, birlikte: hepsi) is { } s) sayfalar.Add(s);
            }
            if (sayfalar.Count == 0) { Gunluk?.Invoke("Ctrl+P: belge boş, basılmadı"); return; }
            var r = Boslukla(GriResim.AltAlta(sayfalar, 16));
            Ekle(new BaskiIsi { Ad = c.Ad, Kaynak = "Ctrl+P", Kopya = c.Kopya, Koyuluk = Ayar.Koyuluk, Veri = BaskiVerisi.Olustur(r, Ayar.Kalite, r.FotografGibi() ? Noktalama.FloydSteinberg : Noktalama.Esik, 165, guclendir: Ayar.InceGuclendir) },
                Ayar.CtrlPOnceSor ? IsDurumu.OnayBekliyor : IsDurumu.Sirada);
        }
        catch (Exception e) { Gunluk?.Invoke("Ctrl+P işi basılamadı: " + e.Message); }
    }

    // ---------- kuyruk ----------
    public void Ekle(BaskiIsi i, IsDurumu d = IsDurumu.Sirada)
    {
        i.Durum = d;
        lock (_isler) { _isler.Insert(0, i); if (_isler.Count > 60) _isler.RemoveAll(x => !x.Suruyor && _isler.IndexOf(x) >= 60); }
        if (d == IsDurumu.Ekranda) { i.Aciklama = "Yalnızca ekranda"; Kaydet(i); }
        IsEklendi?.Invoke(i); Degisti?.Invoke();
        if (d == IsDurumu.Sirada) { _elleKesildi = false; _uyan.Release(); }
    }

    public void Onayla(BaskiIsi i) { if (i.Durum is IsDurumu.OnayBekliyor or IsDurumu.Hata or IsDurumu.Ekranda) { i.Durum = IsDurumu.Sirada; i.Aciklama = ""; Degisti?.Invoke(); _uyan.Release(); } }

    public void IptalEt(BaskiIsi i)
    {
        if (!i.Suruyor) return;
        i.Iptal.Cancel();
        if (i.Durum != IsDurumu.Basiliyor) { i.Durum = IsDurumu.Iptal; i.Aciklama = "İptal edildi"; Degisti?.Invoke(); }
    }

    /// <summary>Elle kağıt sürme; geri alındıysa kesme payı artık kullanılmış sayılır.</summary>
    public Task KagitSur(int mm) { if (mm < 0) _pay = false; return Baglanti.KagitSur(mm); }

    void Kaydet(BaskiIsi i) => Gecmis.Ekle(new(i.Id, i.Ad, i.Kaynak, i.Zaman, i.Veri.GriTon, i.Koyuluk, i.Aciklama, i.Metin, i.Uyarilar), i.Veri, i.Ham, Ayar.GecmisSiniri);

    // ---------- bağlantı ----------
    public async Task Baglan(ulong? adres = null)
    {
        _elleKesildi = false;
        if (adres is { } a && BulunanYazici.AdresYaz(a) != Ayar.YaziciAdresi) { await Baglanti.Kes(); Ayar.YaziciAdresi = BulunanYazici.AdresYaz(a); Ayar.Kaydet(); }
        await BaglanDene(CancellationToken.None);
    }

    public async Task Kes() { _elleKesildi = true; await Baglanti.Kes(); }

    readonly SemaphoreSlim _baglanKilidi = new(1, 1);
    async Task BaglanDene(CancellationToken ct)
    {
        await _baglanKilidi.WaitAsync(ct);
        try
        {
            if (Baglanti.Durum == BaglantiDurumu.Bagli) return;
            _sonDeneme = DateTime.Now; Araniyor = true; Degisti?.Invoke();
            ulong? hedef = Ayar.YaziciAdresi == "" ? null : BulunanYazici.AdresOku(Ayar.YaziciAdresi);
            if (!await Baglanti.BluetoothAcikMi()) throw new YaziciException(Dil.T("Bluetooth kapalı. Windows ayarlarından açın."));
            var l = await Baglanti.Ara(TimeSpan.FromSeconds(hedef is null ? 5 : 8), hedef, ct);
            if (l.Count == 0 || hedef is not null && l.All(x => x.Adres != hedef)) throw new YaziciException(Dil.T("Yazıcı bulunamadı. Açık mı, telefona bağlı mı?"));
            var y = hedef is null ? l[0] : l.First(x => x.Adres == hedef);
            await Baglanti.Baglan(y.Adres, ct);
            if (hedef is null) { Ayar.YaziciAdresi = y.AdresMetni; Ayar.Kaydet(); }
            BaglantiHatasi = ""; _basarisiz = 0; _sonDurum = DateTime.Now;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            BaglantiHatasi = e is YaziciException ? e.Message : Dil.T("Bağlantı kurulamadı."); _basarisiz++;
            Gunluk?.Invoke("Bağlantı: " + e.Message);
            throw e as YaziciException ?? new YaziciException(BaglantiHatasi);
        }
        finally { Araniyor = false; _baglanKilidi.Release(); Degisti?.Invoke(); }
    }

    async Task Dongu()
    {
        var ct = _kapan.Token;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _uyan.WaitAsync(TimeSpan.FromSeconds(1), ct);
                BaskiIsi? i; lock (_isler) i = _isler.LastOrDefault(x => x.Durum == IsDurumu.Sirada);
                if (i is not null) { await IsiBas(i, ct); continue; }
                if (Baglanti.Durum == BaglantiDurumu.Bagli)
                {
                    var ara = Baglanti.SonDurum?.Hata == YaziciHatasi.Yok ? 20 : 3;
                    if ((DateTime.Now - _sonDurum).TotalSeconds >= ara) { _sonDurum = DateTime.Now; try { await Baglanti.DurumOku(ct); } catch (YaziciException) { await Baglanti.Kes(); } }
                }
                else if (Ayar.OtomatikBaglan && !_elleKesildi && (DateTime.Now - _sonDeneme).TotalSeconds > Math.Min(60, 5 + _basarisiz * 5))
                    try { await BaglanDene(ct); } catch (YaziciException) { }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception e) { Gunluk?.Invoke("Beklenmeyen hata: " + e); }
        }
    }

    async Task IsiBas(BaskiIsi i, CancellationToken kapan)
    {
        using var b = CancellationTokenSource.CreateLinkedTokenSource(kapan, i.Iptal.Token);
        var ct = b.Token; int basilan = 0;
        try
        {
            while (basilan < i.Kopya)
            {
                try
                {
                    if (Baglanti.Durum != BaglantiDurumu.Bagli) { i.Aciklama = Dil.T("Yazıcı bekleniyor…"); Degisti?.Invoke(); await BaglanDene(ct); }
                    i.Durum = IsDurumu.Basiliyor; i.Aciklama = i.Kopya > 1 ? Dil.F("{0}/{1}. kopya", basilan + 1, i.Kopya) : ""; Degisti?.Invoke();
                    int s = basilan;
                    if (_pay && Ayar.KagitTasarrufu)
                    {
                        _pay = false; // aynı pay iki kez geri alınmaz: kağıt baştan çıkabilir
                        try { await Baglanti.KagitSur(-GeriSarma, ct); } catch (YaziciException e) { Gunluk?.Invoke("Boşluk geri sarılamadı: " + e.Message); }
                    }
                    _pay = false;
                    await Baglanti.Bas(i.Veri, i.Koyuluk, new Dogrudan(p => { i.Ilerleme = (s + p) / i.Kopya; Degisti?.Invoke(); }), ct);
                    basilan++; _pay = true;
                }
                catch (YaziciException e) when (!e.BaskiBasladi)
                {
                    // Kağıda bir şey çıkmadı: sorun giderilince kendiliğinden devam et
                    i.Durum = IsDurumu.Sirada; i.Aciklama = e.Message; Degisti?.Invoke();
                    await Task.Delay(TimeSpan.FromSeconds(4), ct);
                    if (Baglanti.Durum == BaglantiDurumu.Bagli) try { await Baglanti.DurumOku(ct); } catch (YaziciException) { await Baglanti.Kes(); }
                }
            }
            i.Durum = IsDurumu.Bitti; i.Ilerleme = 1; i.Aciklama = "Basıldı";
        }
        catch (OperationCanceledException) { i.Durum = IsDurumu.Iptal; i.Aciklama = "İptal edildi"; }
        catch (YaziciException e) { i.Durum = IsDurumu.Hata; i.Aciklama = Dil.F("Yarıda kaldı: {0}", e.Message); }
        _sonDurum = DateTime.Now;
        Kaydet(i); IsBitti?.Invoke(i); Degisti?.Invoke();
    }

    sealed class Dogrudan(Action<double> a) : IProgress<double> { public void Report(double v) => a(v); }

    public async ValueTask DisposeAsync()
    {
        _kapan.Cancel(); _varsayilanBak?.Dispose(); AgYazicisi.Dispose(); Ipp.Dispose();
        if (_dongu is not null) try { await _dongu.WaitAsync(TimeSpan.FromSeconds(3)); } catch { }
        await Baglanti.DisposeAsync();
    }
}
