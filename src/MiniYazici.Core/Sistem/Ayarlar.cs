using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiniYazici.Core.EscPos;
using MiniYazici.Core.Goruntu;

namespace MiniYazici.Core.Sistem;

public enum Mod { Ev, Is }
public enum IpTuru { Sanal, Bilgisayar, YalnizBuBilgisayar }
/// <summary>İş modunda gelen fişe ne yapılacağı.</summary>
public enum IsDavranisi { HemenBas, OnceSor, YalnizEkran }
public enum Tema { Sistem, Acik, Koyu }

public sealed class Ayarlar
{
    public Mod Mod { get; set; } = Mod.Ev;
    public DilSecimi Dil { get; set; }
    public string YaziciAdresi { get; set; } = "";
    public bool OtomatikBaglan { get; set; } = true;
    public Kalite Kalite { get; set; } = Kalite.Normal;
    public int Koyuluk { get; set; } = 75;
    public int FisKoyulugu { get; set; } = 85;
    /// <summary>Baskı sonrası bırakılan ek boşluk (mm). Yazıcı zaten her işten sonra kesme payı kadar (yaklaşık 16 mm) kendisi sürüyor.</summary>
    public int SonBosluk { get; set; }
    /// <summary>Uzun boşlukları daralt, sonraki baskıdan önce kesme payının bir kısmını geri sar.</summary>
    public bool KagitTasarrufu { get; set; } = true;
    public IpTuru IpTuru { get; set; } = IpTuru.Sanal;
    public string SanalIp { get; set; } = "";
    public int IsPortu { get; set; } = 9100;
    public IsDavranisi IsDavranisi { get; set; } = IsDavranisi.HemenBas;
    public KagitEni KagitEni { get; set; } = KagitEni.Otomatik;
    public bool SatirSigdir { get; set; }
    public bool KesimCizgisi { get; set; } = true;
    /// <summary>Tek nokta kalınlığındaki harf çizgilerini iki noktaya çıkar; termal başta tek nokta silik çıkıyor.</summary>
    public bool InceGuclendir { get; set; } = true;
    public bool DuvarAcik { get; set; }
    public bool CtrlP { get; set; } = true;
    public bool CtrlPOnceSor { get; set; }
    /// <summary>Ctrl+P sonrası Windows'un varsayılan yazıcısını eski haline getir.</summary>
    public bool VarsayilaniKoru { get; set; } = true;
    public string OncekiVarsayilan { get; set; } = "";
    public Tema Tema { get; set; } = Tema.Acik;
    public bool TepsiyeKucult { get; set; } = true;
    public bool Bildirimler { get; set; } = true;
    public int GecmisSiniri { get; set; } = 100;

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    /// <summary>Ayar ve geçmiş klasörü. MINIYAZICI_KLASOR ortam değişkeniyle başka yere alınabilir (deneme için).</summary>
    public static string Klasor { get; set; } = Environment.GetEnvironmentVariable("MINIYAZICI_KLASOR") is { Length: > 0 } k ? k : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiniYazici");
    static string Dosya => Path.Combine(Klasor, "ayarlar.json");

    public static Ayarlar Yukle()
    {
        try { return JsonSerializer.Deserialize<Ayarlar>(File.ReadAllText(Dosya), Json) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    readonly Lock _kilit = new();
    public void Kaydet()
    {
        lock (_kilit)
        {
            try
            {
                Directory.CreateDirectory(Klasor);
                File.WriteAllText(Dosya + ".yeni", JsonSerializer.Serialize(this, Json));
                File.Move(Dosya + ".yeni", Dosya, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
