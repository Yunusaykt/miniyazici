using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using MiniYazici.Core.Ipp;
using MiniYazici.Core.Yazici;

namespace MiniYazici.Core.Sistem;

/// <summary>
/// Yönetici izni isteyen işler. Program kendini "--yonetici ..." ile bir kez yükseltilmiş çalıştırır, işi yapar ve kapanır.
/// Eklenen her şey ProgramData'daki kayda yazılır; kaldırma yalnızca bizim eklediklerimizi siler.
/// </summary>
public static class YoneticiIsleri
{
    public const string YaziciAdi = "Mini Yazıcı";
    const string KuralAdi = "Mini Yazıcı (ağdan fiş)";
    sealed class Kayit { public string Ip { get; set; } = ""; public int Arayuz { get; set; } public bool BirlikteAcildi { get; set; } }
    static string KayitYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MiniYazici", "sistem.json");

    /// <summary>Yükseltilmiş kopyayı başlatır. Kullanıcı izin penceresini reddederse anlaşılır hata verir.</summary>
    public static async Task Calistir(params string[] isler)
    {
        var sonuc = Path.Combine(Path.GetTempPath(), $"miniyazici_{Guid.NewGuid():N}.txt");
        var b = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var a in new[] { "--yonetici", sonuc }.Concat(isler)) b.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(b)!;
            await p.WaitForExitAsync();
            if (p.ExitCode != 0) throw new YaziciException(File.Exists(sonuc) ? File.ReadAllText(sonuc).Trim() : Dil.T("Yönetici işlemi tamamlanamadı."));
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { throw new YaziciException(Dil.T("Yönetici izni verilmedi, bir şey değiştirilmedi.")); }
        finally { try { File.Delete(sonuc); } catch { } }
    }

    /// <summary>Yükseltilmiş kopyada çalışır. args: --yonetici sonucDosyasi is [parametre] [is ...]</summary>
    public static int Ana(string[] args)
    {
        var hatalar = new StringBuilder();
        for (int i = 2; i < args.Length; i++)
            try
            {
                switch (args[i])
                {
                    case "ip-ekle": IpEkle(args[++i]); break;
                    case "ip-kaldir": IpKaldir(); break;
                    case "yazici-ekle": YaziciEkle(); break;
                    case "yazici-kaldir": YaziciKaldir(); break;
                    case "duvar-ac": { var ip = IPAddress.Parse(args[++i]); int port = int.Parse(args[++i]); DuvarKapat(); Komut("netsh", "advfirewall", "firewall", "add", "rule", $"name={KuralAdi}", "dir=in", "action=allow", "protocol=TCP", $"localport={port}", $"localip={ip}", "remoteip=localsubnet", "profile=any"); break; }
                    case "duvar-kapat": DuvarKapat(); break;
                    case "hepsini-kaldir": foreach (var f in new Action[] { YaziciKaldir, IpKaldir, DuvarKapat }) try { f(); } catch (Exception e) { hatalar.AppendLine(e.Message); } break;
                    default: throw new YaziciException(Dil.F("Bilinmeyen işlem: {0}", args[i]));
                }
            }
            catch (Exception e) { hatalar.AppendLine(e.Message); }
        if (hatalar.Length == 0) return 0;
        try { File.WriteAllText(args[1], hatalar.ToString()); } catch (IOException) { }
        return 1;
    }

    static void IpEkle(string metin)
    {
        var ip = IPAddress.Parse(metin);
        if (Ag.BuBilgisayarda(ip.ToString()) && Oku().Ip == ip.ToString()) return;
        IpKaldir();
        var ag = Ag.Birincil() ?? throw new YaziciException(Dil.T("Ağ bağlantısı yok. Wi-Fi ya da kabloyla ağa bağlanın."));
        if (!Ag.AyniAgda(ip, ag)) throw new YaziciException(Dil.F("{0} bu ağa uymuyor (bilgisayarın adresi {1}).", ip, ag.Ip));
        if (Ag.Kullanimda(ip).Result) throw new YaziciException(Dil.F("{0} ağda başka bir cihaz tarafından kullanılıyor.", ip));
        // Bağdaştırıcı adresini modemden (DHCP) almaya devam eder, yanına sabit bir adres eklenir
        Komut("netsh", "interface", "ipv4", "set", "interface", $"interface={ag.ArayuzNo}", "dhcpstaticipcoexistence=enabled");
        Yaz(new() { Ip = ip.ToString(), Arayuz = ag.ArayuzNo, BirlikteAcildi = true });
        Komut("netsh", "interface", "ipv4", "add", "address", $"name={ag.ArayuzNo}", $"address={ip}", $"mask={ag.Maske}", "skipassource=true");
        for (int i = 0; i < 40 && !Ag.BuBilgisayarda(ip.ToString()); i++) Thread.Sleep(250);
        if (!Ag.BuBilgisayarda(ip.ToString())) throw new YaziciException(Dil.T("Windows sanal adresi etkinleştirmedi."));
    }

    static void IpKaldir()
    {
        var k = Oku();
        if (k.Ip == "") return;
        if (Ag.BuBilgisayarda(k.Ip)) Komut("netsh", "interface", "ipv4", "delete", "address", $"name={k.Arayuz}", $"address={k.Ip}");
        if (k.BirlikteAcildi) try { Komut("netsh", "interface", "ipv4", "set", "interface", $"interface={k.Arayuz}", "dhcpstaticipcoexistence=disabled"); } catch (YaziciException) { }
        Yaz(new());
    }

    static void DuvarKapat() { try { Komut("netsh", "advfirewall", "firewall", "delete", "rule", $"name={KuralAdi}"); } catch (YaziciException) { /* kural yoktu */ } }

    static void YaziciEkle()
    {
        // Sürücü yazıcının özelliklerini sorar; asıl program açık değilse sunucuyu burada geçici olarak aç
        using var s = new IppSunucusu();
        try { s.Baslat(); } catch (YaziciException) { /* program zaten çalışıyor */ }
        var eski = VarsayilanYazici.WindowsAl();
        PowerShell($"if (-not (Get-Printer -Name '{YaziciAdi}' -ErrorAction SilentlyContinue)) {{ Add-Printer -Name '{YaziciAdi}' -IppURL '{IppSunucusu.Url}' -ErrorAction Stop }}");
        // Windows yeni eklenen yazıcıyı biraz gecikmeyle varsayılan yapabiliyor; kullanıcınınkini geri koy
        if (eski is null || eski == YaziciAdi) return;
        for (int i = 0; i < 16; i++) { if (VarsayilanYazici.WindowsAl() == YaziciAdi) { VarsayilanYazici.WindowsYap(eski); break; } Thread.Sleep(250); }
    }

    static void YaziciKaldir() => PowerShell($"Get-Printer -Name '{YaziciAdi}' -ErrorAction SilentlyContinue | Remove-Printer -ErrorAction Stop");

    static void PowerShell(string k) => Komut(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand",
        Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; try { " + k + " } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }")));

    static void Komut(string prog, params string[] a)
    {
        if (!Path.IsPathRooted(prog)) prog = Path.Combine(Environment.SystemDirectory, prog + ".exe");
        var b = new ProcessStartInfo(prog) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var x in a) b.ArgumentList.Add(x);
        using var p = Process.Start(b)!;
        var h = p.StandardError.ReadToEndAsync(); var c = p.StandardOutput.ReadToEnd();
        if (!p.WaitForExit(60_000)) { p.Kill(); throw new YaziciException(Dil.T("İşlem zaman aşımına uğradı.")); }
        if (p.ExitCode != 0) throw new YaziciException((h.Result + " " + c).Trim() is { Length: > 0 } m ? m : Dil.F("{0} hata verdi ({1}).", Path.GetFileName(prog), p.ExitCode));
    }

    /// <summary>Daha önce bu programla kurulmuş sanal adres; yoksa boş.</summary>
    public static string KuruluIp => Oku().Ip;

    static Kayit Oku() { try { return JsonSerializer.Deserialize<Kayit>(File.ReadAllText(KayitYolu)) ?? new(); } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); } }
    static void Yaz(Kayit k) { Directory.CreateDirectory(Path.GetDirectoryName(KayitYolu)!); File.WriteAllText(KayitYolu, JsonSerializer.Serialize(k)); }

    public static bool YaziciKuruluMu() => System.Drawing.Printing.PrinterSettings.InstalledPrinters.Cast<string>().Contains(YaziciAdi);
}
