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
    const int W=580,H=170;
    readonly Grid panel=new(){Background=new SolidColorBrush(Color.FromRgb(9,9,11))};
    readonly Image backdrop=new();
    readonly LensLayer layer=new();
    readonly DispatcherTimer motion=new(){Interval=TimeSpan.FromMilliseconds(42)};
    readonly TextBlock title=new(){Foreground=Brushes.White,FontWeight=FontWeights.SemiBold,FontSize=18};
    readonly TextBlock artist=new(){FontSize=14,Margin=new Thickness(0,2,0,0)};
    readonly Slider progress=new(){Minimum=0,Maximum=200,Value=64,IsMoveToPointEnabled=true,
        Margin=new Thickness(32,0,32,12),VerticalAlignment=VerticalAlignment.Bottom};
    readonly Button play=Transport("Play sample","\uE768");
    readonly System.Windows.Shapes.Path rim=new(){StrokeThickness=1.6,IsHitTestVisible=false,
        Stroke=new LinearGradientBrush(Colors.White,Color.FromArgb(50,205,220,255),70)};
    readonly Border cover=new(){Width=58,Height=58,CornerRadius=new CornerRadius(13),
        Child=new TextBlock{Text="\uE8D6",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=26,Foreground=Brushes.White,
            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}};
    int blur=50,offset,track;
    string material="Solid";
    bool reduced,playing,attached;
    internal string Pattern="Spectrum";
    internal bool Failed {get;private set;}
    static Button Transport(string name,string symbol)
    {
        var b=new Button{Content=symbol,Width=34,Height=34,Padding=new Thickness(0),FontSize=18,
            Foreground=Brushes.White,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,
            FontFamily=new FontFamily("Segoe MDL2 Assets"),ToolTip=name};
        System.Windows.Automation.AutomationProperties.SetName(b,name);
        return b;
    }
    void Song(int index)
    {
        track=(index+3)%3;
        title.Text=new[]{"Afterglow","Northbound","Solstice"}[track];
        artist.Text=new[]{"Juniper Valley","Blue Orchard","Night Garden"}[track];
        Color tone=new[]{Color.FromRgb(255,162,185),Color.FromRgb(135,232,248),Color.FromRgb(222,196,255)}[track];
        artist.Foreground=new SolidColorBrush(tone);
        cover.Background=new LinearGradientBrush(tone,Color.FromRgb(87,53,140),72);
    }
    void Run()
    {
        motion.Interval=TimeSpan.FromMilliseconds(IsMouseOver&&!reduced?42:200);
        if(IsVisible && (playing || IsMouseOver&&!reduced))motion.Start();else motion.Stop();
    }
    public MaterialPreview()
    {
        var canvas=new Grid{Width=W,Height=H,Clip=new RectangleGeometry(new Rect(0,0,W,H),16,16)};
        canvas.Children.Add(backdrop);
        panel.Children.Add(layer);panel.Children.Add(rim);
        var row=new DockPanel{Margin=new Thickness(34,4,32,31),VerticalAlignment=VerticalAlignment.Center};
        row.Children.Add(cover);
        var controls=new StackPanel{Orientation=Orientation.Horizontal};
        var prev=Transport("Previous sample","\uE892");
        var next=Transport("Next sample","\uE893");
        prev.Click+=(_,_)=>{Song(track-1);progress.Value=0;};
        next.Click+=(_,_)=>{Song(track+1);progress.Value=0;};
        play.Click+=(_,_)=>{
            playing=!playing;play.Content=playing?"\uE769":"\uE768";
            System.Windows.Automation.AutomationProperties.SetName(play,playing?"Pause sample":"Play sample");Run();
        };
        controls.Children.Add(prev);controls.Children.Add(play);controls.Children.Add(next);
        DockPanel.SetDock(controls,Dock.Right);row.Children.Add(controls);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
        labels.Children.Add(title);labels.Children.Add(artist);row.Children.Add(labels);
        panel.Children.Add(row);panel.Children.Add(progress);
        System.Windows.Automation.AutomationProperties.SetName(progress,"Sample position");
        Song(0);
        canvas.Children.Add(panel);Child=canvas;
        motion.Tick+=(_,_)=>{
            if(IsMouseOver&&!reduced)Draw((offset+2)%48);
            if(playing&&!progress.IsMouseCaptureWithin)progress.Value=(progress.Value+motion.Interval.TotalSeconds)%200;
        };
        IsVisibleChanged+=(_,_)=>Run();MouseEnter+=(_,_)=>Run();MouseLeave+=(_,_)=>Run();
    }
    internal void Configure(Preferences p)
    {
        material=SystemParameters.HighContrast?"Solid":p.Material;blur=p.Blur;
        reduced=!Motion.Enabled(p);attached=p.Attached;
        int w=attached?418:386,h=126;
        panel.Width=w;panel.Height=h;
        panel.VerticalAlignment=attached?VerticalAlignment.Top:VerticalAlignment.Center;
        panel.Clip=rim.Data=Outline.Path(Outline.Build(w,h,30,attached),1);
        Run();Draw(offset);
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
            try{layer.Paint(new CroppedBitmap(frame,new Int32Rect((W-(int)panel.Width)/2,attached?0:(H-(int)panel.Height)/2,(int)panel.Width,(int)panel.Height)),panel.Width,panel.Height,31,blur,material=="Glass");}
            catch(Exception){Failed=true;layer.Clear();}
        }

    }
}
