using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OpenNotch;

// All pixels here are synthetic. This preview never interacts with the capture session.
public sealed class MaterialPreview:Viewbox
{
    const int W=480,H=128,X=85,Y=22;
    readonly Grid panel=new(){Width=W-X*2,Height=H-Y*2,Background=new SolidColorBrush(Color.FromRgb(13,16,21))};
    readonly Image backdrop=new();
    readonly LensLayer layer=new();
    readonly DispatcherTimer motion=new(){Interval=TimeSpan.FromMilliseconds(66)};
    readonly TextBlock subject=new(){Foreground=Brushes.White,FontWeight=FontWeights.SemiBold,FontSize=24,
        VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    string material="Solid";
    int blur=50,offset;
    bool reduced;
    internal string Pattern="Spectrum";
    internal bool Failed {get;private set;}
    public MaterialPreview()
    {
        var canvas=new Grid{Width=W,Height=H,Clip=new RectangleGeometry(new Rect(0,0,W,H),15,15)};
        canvas.Children.Add(backdrop);
        panel.Clip=new RectangleGeometry(new Rect(0,0,panel.Width,panel.Height),31,31);
        panel.Children.Add(layer);
        panel.Children.Add(new Border{CornerRadius=new CornerRadius(31),BorderThickness=new Thickness(1.3),
            BorderBrush=new LinearGradientBrush(Colors.White,Color.FromArgb(45,205,220,255),70)});
        panel.Children.Add(subject);
        canvas.Children.Add(panel);
        Child=canvas;
        motion.Tick+=(_,_)=>Draw((offset+3)%48);
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)motion.Stop();};
        MouseEnter+=(_,_)=>{if(!reduced)motion.Start();};
        MouseLeave+=(_,_)=>motion.Stop();
    }
    internal void Configure(Preferences p)
    {
        material=SystemParameters.HighContrast?"Solid":p.Material;blur=p.Blur;
        reduced=p.ReduceMotion || !SystemParameters.ClientAreaAnimation;
        if(reduced)motion.Stop();
        Draw(offset);
    }
    internal void Draw(int phase)
    {
        offset=phase;
        var visual=new DrawingVisual();
        using(var c=visual.RenderOpen()){
            var area=new Rect(0,0,W,H);
            if(Pattern=="Spectrum"){
                var colors=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.32)};
                colors.GradientStops.Add(new(Color.FromRgb(17,72,137),0));
                colors.GradientStops.Add(new(Color.FromRgb(50,216,199),.23));
                colors.GradientStops.Add(new(Color.FromRgb(95,66,204),.46));
                colors.GradientStops.Add(new(Color.FromRgb(245,108,155),.77));
                colors.GradientStops.Add(new(Color.FromRgb(252,196,118),1));
                c.DrawRectangle(colors,null,area);
                var pen=new Pen(new SolidColorBrush(Color.FromArgb(158,254,245,228)),7);
                for(int x=-144+phase;x<W;x+=48)c.DrawLine(pen,new(x,0),new(x+82,H));
            }else{
                c.DrawRectangle(Pattern=="Dark"?Brushes.Black:Brushes.White,null,area);
                if(Pattern=="Checker")
                    for(int y=0;y<H;y+=24)for(int x=-48+phase+(y/24%2)*24;x<W;x+=48)
                        c.DrawRectangle(Brushes.Black,null,new Rect(x,y,24,24));
            }
        }
        var frame=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        frame.Render(visual);frame.Freeze();backdrop.Source=frame;
        Failed=false;
        if(material=="Solid")layer.Clear();
        else{
            try{layer.Paint(new CroppedBitmap(frame,new Int32Rect(X,Y,W-X*2,H-Y*2)),panel.Width,panel.Height,31,blur,material=="Glass");}
            catch(Exception){Failed=true;layer.Clear();}
        }
        subject.Text=Failed?"Solid":material=="Glass"?"Liquid Glass":material;
    }
}
