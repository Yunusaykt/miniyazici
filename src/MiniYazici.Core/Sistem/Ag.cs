using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace MiniYazici.Core.Sistem;

public sealed record AgBilgisi(int ArayuzNo, string Ad, IPAddress Ip, IPAddress Maske);

public static class Ag
{
    /// <summary>İnternete çıkan (ağ geçidi olan) bağdaştırıcı; sanal VPN'ler atlanır.</summary>
    public static AgBilgisi? Birincil(string? haricIp = null)
    {
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet)
                     .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet))
        {
            var p = n.GetIPProperties();
            if (!p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
            var a = p.UnicastAddresses.Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork && u.Address.ToString() != haricIp && !u.Address.ToString().StartsWith("169.254."))
                .OrderByDescending(u => u.PrefixOrigin == PrefixOrigin.Dhcp).FirstOrDefault();
            if (a is not null) return new(p.GetIPv4Properties().Index, n.Name, a.Address, a.IPv4Mask);
        }
        return null;
    }

    public static bool BuBilgisayarda(string ip) => IPAddress.TryParse(ip, out var a) && NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up).Any(n => n.GetIPProperties().UnicastAddresses.Any(u => u.Address.Equals(a)));

    public static bool AyniAgda(IPAddress a, AgBilgisi b)
    {
        byte[] x = a.GetAddressBytes(), y = b.Ip.GetAddressBytes(), m = b.Maske.GetAddressBytes();
        return x.Length == 4 && Enumerable.Range(0, 4).All(i => (x[i] & m[i]) == (y[i] & m[i]));
    }

    [DllImport("iphlpapi.dll")] static extern int SendARP(uint hedef, uint kaynak, byte[] mac, ref int boy);

    /// <summary>Adresi ağda kullanan var mı? Ping'i kapalı cihazları da yakalar (ARP).</summary>
    public static Task<bool> Kullanimda(IPAddress ip) => Task.Run(() =>
    {
        var mac = new byte[6]; int n = 6;
        return SendARP(BitConverter.ToUInt32(ip.GetAddressBytes()), 0, mac, ref n) == 0 && n > 0;
    });

    /// <summary>Ağın sonlarından boş bir adres önerir (.240, .241 ...).</summary>
    public static async Task<IPAddress?> BosAdresBul(AgBilgisi b)
    {
        uint ip = Sayi(b.Ip), m = Sayi(b.Maske), ag = ip & m, son = ag | ~m;
        uint bas = son - ag >= 255 ? ag + 240 : son - 15 > ag ? son - 15 : ag + 1;
        var adaylar = Enumerable.Range(0, 12).Select(i => bas + (uint)i).Where(a => a > ag && a < son && a != ip).Select(Adres).ToList();
        var dolu = await Task.WhenAll(adaylar.Select(Kullanimda));
        return adaylar.Where((_, i) => !dolu[i]).FirstOrDefault();
    }

    static uint Sayi(IPAddress a) { var b = a.GetAddressBytes(); return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]); }
    static IPAddress Adres(uint n) => new([(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n]);
}
