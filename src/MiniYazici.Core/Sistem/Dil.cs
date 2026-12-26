using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace MiniYazici.Core.Sistem;

public enum DilSecimi { Otomatik, Turkce, Ingilizce }

/// <summary>
/// Arayüz dili. Kaynak metinler Türkçedir ve anahtar olarak kullanılır; çeviriler Diller\*.json dosyalarındadır.
/// Karşılığı olmayan metin Türkçe kalır. Yeni çevrilecek metin eklendiğinde DilTestleri eksik anahtarı bildirir.
/// </summary>
public static class Dil
{
    static Dictionary<string, string>? _s;
    /// <summary>Türkçe dışında bir dil seçili mi?</summary>
    public static bool Ceviri => _s is not null;

    /// <summary>Kurulum sihirbazında seçilen dil: "tr" ya da "en".</summary>
    static string? Kurulumdaki { get { try { return Registry.GetValue(@"HKEY_LOCAL_MACHINE\Software\MiniYazici", "Dil", null) as string; } catch (Exception e) when (e is IOException or System.Security.SecurityException) { return null; } } }

    public static void Kur(DilSecimi d)
    {
        bool tr = d == DilSecimi.Turkce || d == DilSecimi.Otomatik && (Kurulumdaki ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "tr";
        _s = tr ? null : Sozluk("en");
        var k = CultureInfo.GetCultureInfo(tr ? "tr-TR" : "en-US");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = k;
    }

    public static Dictionary<string, string> Sozluk(string dil)
    {
        using var a = typeof(Dil).Assembly.GetManifestResourceStream($"Diller.{dil}.json") ?? throw new FileNotFoundException(dil);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(a)!;
    }

    /// <summary>Metnin seçili dildeki karşılığı.</summary>
    public static string T(string tr) => _s is not null && _s.TryGetValue(tr, out var c) ? c : tr;
    /// <summary>Kalıbı çevirip değerleri yerine koyar: F("{0} sayfa", 3).</summary>
    public static string F(string kalip, params object?[] d) => string.Format(CultureInfo.CurrentCulture, T(kalip), d);
}
