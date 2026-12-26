using System.Runtime.InteropServices;
using System.Text;

namespace MiniYazici.Core.Sistem;

/// <summary>
/// Windows, "varsayılan yazıcımı Windows yönetsin" açıkken son kullanılan yazıcıyı varsayılan yapar. Mini yazıcıya bir kez Ctrl+P yapmak
/// bu yüzden Word'ün sonraki çıktılarını da ona yönlendirir. Bu sınıf iş geldiğinde önceki varsayılanı geri koyar;
/// kullanıcı mini yazıcıyı iş göndermeden, kendi eliyle varsayılan yaptıysa karışmaz.
/// </summary>
public sealed class VarsayilanYazici(string bizim, Func<string?> al, Func<string, bool> yap, Func<DateTime> saat, string? onceki = null)
{
    static readonly TimeSpan Pencere = TimeSpan.FromSeconds(60);
    readonly Lock _kilit = new();
    DateTime? _bizeDondu;
    DateTime _isGeldi = DateTime.MinValue;

    /// <summary>Geri konacak yazıcı; bizimki bilerek seçildiyse null.</summary>
    public string? Onceki { get; private set; } = string.IsNullOrEmpty(onceki) || onceki == bizim ? null : onceki;

    /// <summary>Mini yazıcıya iş geldi ya da yazıcı Windows'a yeni eklendi: varsayılan şimdi değişirse bunu kullanıcı istememiştir.</summary>
    public string? IsGeldi() { lock (_kilit) _isGeldi = saat(); return Bak(); }

    /// <summary>Birkaç saniyede bir çağrılır. Varsayılan geri konduysa adını döndürür.</summary>
    public string? Bak()
    {
        lock (_kilit)
        {
            if (al() is not { Length: > 0 } simdi) return null;
            if (simdi != bizim) { Onceki = simdi; _bizeDondu = null; return null; }
            if (Onceki is not { } eski) return null;
            _bizeDondu ??= saat();
            if (_isGeldi >= _bizeDondu - Pencere) { _bizeDondu = null; if (yap(eski)) return eski; Onceki = null; return null; }
            if (saat() - _bizeDondu > Pencere) { Onceki = null; _bizeDondu = null; }
            return null;
        }
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDefaultPrinterW(StringBuilder? ad, ref int boy);
    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetDefaultPrinterW(string ad);

    public static string? WindowsAl() { int n = 512; var s = new StringBuilder(n); return GetDefaultPrinterW(s, ref n) ? s.ToString() : null; }
    public static bool WindowsYap(string ad) => SetDefaultPrinterW(ad);
}
