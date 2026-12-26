using MiniYazici.Core.Sistem;

public class VarsayilanTestleri
{
    string _simdi = "Canon"; DateTime _saat = new(2026, 1, 1, 12, 0, 0);
    VarsayilanYazici Kur(string? onceki = null) => new("Mini Yazıcı", () => _simdi, a => { _simdi = a; return true; }, () => _saat, onceki);

    [Fact]
    public void IsdenSonraEskiVarsayilanGeriKonur()
    {
        var v = Kur(); v.Bak();
        _simdi = "Mini Yazıcı"; Assert.Null(v.Bak()); // Windows işi alırken değiştirdi, belge henüz gelmedi
        _saat = _saat.AddSeconds(5); v.IsGeldi();
        Assert.Equal("Canon", _simdi);
    }

    [Fact]
    public void BelgeGeldiktenSonraDegisirseDeGeriKonur()
    {
        var v = Kur(); v.Bak(); v.IsGeldi(); _saat = _saat.AddSeconds(3); _simdi = "Mini Yazıcı";
        Assert.Equal("Canon", v.Bak()); Assert.Equal("Canon", _simdi);
    }

    [Fact]
    public void KullaniciBilerekSectiyseKarisilmaz()
    {
        var v = Kur(); v.Bak(); _simdi = "Mini Yazıcı"; v.Bak();
        _saat = _saat.AddSeconds(61); v.Bak(); v.IsGeldi(); v.Bak();
        Assert.Equal("Mini Yazıcı", _simdi); Assert.Null(v.Onceki);
        _simdi = "Adobe PDF"; v.Bak(); Assert.Equal("Adobe PDF", v.Onceki);
    }

    [Fact]
    public void ProgramKapaliykenDegistiyseKayittanGeriKonur()
    {
        _simdi = "Mini Yazıcı"; var v = Kur("Canon"); v.IsGeldi(); Assert.Equal("Canon", _simdi);
    }

    [Fact]
    public void OncekiBilinmiyorsaDokunulmaz()
    {
        _simdi = "Mini Yazıcı"; var v = Kur(); v.IsGeldi(); v.Bak(); Assert.Equal("Mini Yazıcı", _simdi);
    }
}
