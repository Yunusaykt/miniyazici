using System.IO;
using System.Text.Json;
using MiniYazici.Core.Goruntu;

namespace MiniYazici.Core.Sistem;

public sealed record GecmisKaydi(string Id, string Ad, string Kaynak, DateTime Zaman, bool GriTon, int Koyuluk, string Sonuc, string Metin, List<string> Uyarilar)
{
    public string Resim => Path.Combine(Gecmis.Klasor, Id + ".png");
    public string HamVeri => Path.Combine(Gecmis.Klasor, Id + ".bin");
}

/// <summary>Basılan işlerin resmi ve bilgisi; yeniden basmak için saklanır.</summary>
public static class Gecmis
{
    public static string Klasor => Path.Combine(Ayarlar.Klasor, "gecmis");

    public static void Ekle(GecmisKaydi k, BaskiVerisi v, byte[]? ham, int sinir)
    {
        try
        {
            Directory.CreateDirectory(Klasor);
            v.Onizleme().PngKaydet(k.Resim);
            if (ham is not null) File.WriteAllBytes(k.HamVeri, ham);
            File.WriteAllText(Path.Combine(Klasor, k.Id + ".json"), JsonSerializer.Serialize(k));
            foreach (var f in Directory.GetFiles(Klasor, "*.json").OrderDescending().Skip(sinir)) Sil(Path.GetFileNameWithoutExtension(f));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static List<GecmisKaydi> Oku()
    {
        var l = new List<GecmisKaydi>();
        if (!Directory.Exists(Klasor)) return l;
        foreach (var f in Directory.GetFiles(Klasor, "*.json").OrderDescending())
            try { if (JsonSerializer.Deserialize<GecmisKaydi>(File.ReadAllText(f)) is { } k && File.Exists(k.Resim)) l.Add(k); }
            catch (Exception e) when (e is IOException or JsonException) { }
        return l;
    }

    public static void Sil(string id)
    {
        foreach (var u in new[] { ".json", ".png", ".bin" }) try { File.Delete(Path.Combine(Klasor, id + u)); } catch (IOException) { }
    }

    public static BaskiVerisi VeriYap(GecmisKaydi k) => BaskiVerisi.Olustur(GriResim.Yukle(k.Resim), Kalite.Normal, k.GriTon ? Noktalama.Gri16 : Noktalama.Esik);
}
