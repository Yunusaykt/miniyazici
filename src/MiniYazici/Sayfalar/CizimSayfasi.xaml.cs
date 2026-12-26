using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MiniYazici.Core.Goruntu;
namespace MiniYazici.Sayfalar;

public partial class CizimSayfasi : DuzenSayfasi
{
    public CizimSayfasi()
    {
        InitializeComponent(); this.Cevir(); Arac.Secili = 0; Kalem();
        Tuval.DefaultDrawingAttributes.FitToCurve = true;
        Tuval.Strokes.StrokesChanged += (_, _) => Yenile();
        Arac.Secildi += i => Tuval.EditingMode = i == 1 ? InkCanvasEditingMode.EraseByStroke : InkCanvasEditingMode.Ink;
        Kalinlik.Oynadi += Kalem; Uzunluk.Oynadi += () => { Tuval.Height = Uzunluk.Deger * BaskiVerisi.NoktaMm; Yenile(); };
        Geri.Click += (_, _) => { if (Tuval.Strokes.Count > 0) Tuval.Strokes.RemoveAt(Tuval.Strokes.Count - 1); }; Temizle.Click += (_, _) => Tuval.Strokes.Clear();
    }
    void Kalem() { var a = Tuval.DefaultDrawingAttributes; a.Width = a.Height = Kalinlik.Deger; a.Color = Colors.Black; }
    public override string IsAdi => Dil.T("Çizim");
    public override string BosYazi => Dil.T("Soldaki beyaz alana çizmeye başla.");
    public override Task<List<GriResim>> Uret()
    {
        if (Tuval.Strokes.Count == 0) return Task.FromResult(new List<GriResim>());
        int h = (int)Tuval.Height; var v = new DrawingVisual();
        using (var c = v.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, BaskiVerisi.En, h)); Tuval.Strokes.Draw(c); }
        var r = new RenderTargetBitmap(BaskiVerisi.En, h, 96, 96, PixelFormats.Pbgra32); r.Render(v);
        return Task.FromResult<List<GriResim>>([GriResim.Donustur(r)]);
    }
}
