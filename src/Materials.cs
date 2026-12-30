using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Graphics.Capture;
using Screen=System.Windows.Forms.Screen;

namespace OpenNotch;

internal static class Acrylic
{
    [StructLayout(LayoutKind.Sequential)]
    struct Policy {internal int State,Flags;internal uint Color;internal int Animation;}
    [StructLayout(LayoutKind.Sequential)]
    struct Data {internal int Attribute;internal nint Value;internal nuint Size;}
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(nint hwnd,ref Data data);
    [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(nint hwnd,int attr,out Desktop.Rect rect,int size);
    internal static bool Set(nint hwnd,bool enable,int blur)
    {
        // The OS controls its blur kernel. Vary frost density independently of the accent.
        var policy=new Policy{State=enable?4:0,Color=enable?((uint)(65+blur)<<24)|0x00251A12u:0};
        var data=new Data{Attribute=19,Size=(nuint)Marshal.SizeOf<Policy>()};
        data.Value=Marshal.AllocHGlobal((int)data.Size);
        try{
            Marshal.StructureToPtr(policy,data.Value,false);
            return SetWindowCompositionAttribute(hwnd,ref data);
        }catch(EntryPointNotFoundException){return false;}
        finally{Marshal.FreeHGlobal(data.Value);}
    }
}

internal sealed class LensLayer:Grid
{
    readonly Image scene=new(){Stretch=Stretch.Fill};
    readonly BlurEffect blur=new(){RenderingBias=RenderingBias.Performance,KernelType=KernelType.Gaussian};
    LensEffect? lens;
    internal LensLayer()
    {
        IsHitTestVisible=false;
        ClipToBounds=true;
        scene.Effect=blur;
        Children.Add(scene);
    }
    internal void Paint(ImageSource pixels,double width,double height,double radius,int amount,bool glass)
    {
        lens??=new LensEffect();
        lens.Configure(width,height,Math.Max(5,Math.Min(radius,Math.Min(width,height)/2)),amount,glass);
        blur.Radius=glass?amount*amount*.0011:amount*.14;
        Effect=lens;
        scene.Source=pixels;
        Visibility=Visibility.Visible;
    }
    internal void Clear()
    {
        scene.Source=null;
        Effect=lens=null;
        Visibility=Visibility.Collapsed;
    }
}

internal sealed class SurfaceSkin
{
    readonly Window host;
    readonly Grid root;
    readonly Brush solid;
    readonly System.Windows.Shapes.Path? rim;
    readonly Brush? originalRim;
    readonly LensLayer layer=new(){Visibility=Visibility.Collapsed};
    readonly Brush frost=new LinearGradientBrush(Color.FromArgb(77,23,27,36),Color.FromArgb(129,7,9,14),72);
    readonly Brush highlight=new LinearGradientBrush(new GradientStopCollection{
        new(Color.FromArgb(187,255,255,255),0),new(Color.FromArgb(43,216,229,255),.38),
        new(Color.FromArgb(38,227,238,255),.7),new(Color.FromArgb(150,245,248,255),1)},54);
    int accent=-1;
    bool applied;
    internal string Active {get;private set;}="Solid";
    internal double Radius=22;
    internal nint Handle=>new WindowInteropHelper(host).Handle;
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint hwnd,uint affinity);
    bool excluded;
    internal bool Exclude(bool value)
    {
        if(value==excluded)return true;
        if(Handle==0){excluded=false;return !value;}
        if(!SetWindowDisplayAffinity(Handle,value?0x11u:0u))return false;
        excluded=value;return true;
    }
    internal bool Visible=>host.IsVisible && Handle!=0;
    WriteableBitmap? buffer;
    (Int32Rect Crop,double Radius,int Blur) last;
    internal SurfaceSkin(Window window,Grid grid,System.Windows.Shapes.Path? edge)
    {
        host=window;root=grid;solid=root.Background;rim=edge;originalRim=edge?.Stroke;
        grid.Children.Insert(0,layer);
    }
    internal void Fallback(bool acrylic,int amount)
    {
        if(Active=="Glass"){buffer=null;layer.Clear();}
        int request=acrylic?amount:-1;
        if(accent!=request){
            if(Handle!=0 && (acrylic||applied))
                applied=Acrylic.Set(Handle,acrylic,amount)&&acrylic;
            accent=request;
        }
        Active=applied?"Acrylic":"Solid";
        root.Background=applied?frost:solid;
        if(rim!=null)rim.Stroke=applied?highlight:originalRim;
    }
    internal bool Region(Desktop.Rect source,out Int32Rect crop)
    {
        crop=default;
        if(!Visible||!Desktop.GetWindowRect(Handle,out var r))return false;
        if(r.L<source.L || r.T<source.T || r.R>source.R || r.B>source.B)return false;
        int w=r.R-r.L,h=r.B-r.T;
        if(w<=0||h<=0||(long)w*h>1200000)return false;
        crop=new(r.L-source.L,r.T-source.T,w,h);
        return true;
    }
    internal void Draw(WindowFrames frames,Direct3D11CaptureFrame frame,Int32Rect crop,int amount,bool fresh)
    {
        if(!fresh && Active=="Glass" && last==(crop,Radius,amount))return;
        if(applied)Fallback(false,amount);
        buffer=frames.Crop(frame,crop,buffer);
        last=(crop,Radius,amount);
        Active="Glass";
        var dpi=VisualTreeHelper.GetDpi(root);
        layer.Paint(buffer,crop.Width/dpi.DpiScaleX,crop.Height/dpi.DpiScaleY,Radius,amount,true);
        if(rim!=null)rim.Stroke=highlight;
    }
}

internal sealed class Materials
{
    [StructLayout(LayoutKind.Sequential)]
    struct PowerState
    {
        internal byte AC,Battery,Percentage,Saver;
        internal int Remaining,Full;
    }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerState power);
    readonly List<SurfaceSkin> skins=[];
    readonly DispatcherTimer clock=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
    readonly App app;
    WindowFrames? frames;
    Direct3D11CaptureFrame? latest;
    TaskEntry? selected;
    string reason="";
    bool suspended;
    long started;
    int previousWidth,previousHeight;
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(System.Drawing.Point point,int flags);
    nint monitor;
    string? displayName;
    Desktop.Rect displayRect;
    internal bool Authorized=>selected!=null || monitor!=0;
    internal void SelectDisplay()
    {
        Stop();
        if(app.Options.Material!="Glass" || !OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))return;
        var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==app.Surface.Display)??Screen.PrimaryScreen!;
        var b=screen.Bounds;
        displayRect=new(){L=b.Left,T=b.Top,R=b.Right,B=b.Bottom};
        displayName=screen.DeviceName;
        monitor=MonitorFromPoint(b.Location,0);
        if(monitor==0){Stop("Display unavailable");return;}
        reason="";Refresh();
    }
    internal bool Streaming=>frames!=null;
    internal event Action? Changed;
    internal string Status {get;private set;}="Solid";
    internal static int Tier=>RenderCapability.Tier>>16;
    internal static string Restriction(bool contrast,bool remote,bool saver,bool software,bool transparency)
        =>contrast?"High contrast":remote?"Remote session":saver?"Power saver":software?"Software rendering":
            !transparency?"Windows transparency disabled":"";
    internal Materials(App owner)
    {
        app=owner;clock.Tick+=(_,_)=>Frame();
    }
    internal SurfaceSkin Attach(Window window,Grid panel,System.Windows.Shapes.Path? rim=null)
    {
        var skin=new SurfaceSkin(window,panel,rim);
        skins.Add(skin);
        window.IsVisibleChanged+=(_,_)=>Refresh();
        window.Closed+=(_,_)=>{skins.Remove(skin);Refresh();};
        return skin;
    }
    internal void Select(TaskEntry source)
    {
        Stop();
        if(app.Options.Material!="Glass" || !BarTasks.Alive(source) || source.Pid==Environment.ProcessId)return;
        selected=source;reason="";Refresh();
    }
    internal void Stop(string message="")
    {
        monitor=0;displayName=null;selected=null;reason=message;
        ReleaseFrames();
        Refresh();
    }
    internal void Suspend(bool value)
    {
        suspended=value;
        if(value)Stop();else Refresh();
    }
    void ReleaseFrames()
    {
        clock.Stop();
        foreach(var skin in skins)skin.Exclude(false);
        latest?.Dispose();latest=null;
        frames?.Dispose();frames=null;
    }
    static bool Transparency()
    {
        try{return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "EnableTransparency",1) is not 0;}catch{return false;}
    }
    internal void Refresh()
    {
        var p=app.Options;
        if(p.Material!="Glass"){monitor=0;selected=null;reason="";}
        bool solid=p.Material=="Solid" || suspended;
        string restriction=solid?"":Restriction(SystemParameters.HighContrast,SystemParameters.IsRemoteSession,
            GetSystemPowerStatus(out var power) && power.Saver==1,
            app.State.Software||app.SafeMode||Tier==0,Transparency());
        if(restriction.Length!=0)solid=true;
        if(selected!=null && !BarTasks.Alive(selected)){selected=null;reason="Source closed";}
        bool eligible=!solid && Authorized && skins.Any(s=>s.Visible);
        if(!eligible){
            ReleaseFrames();
            if(solid && Authorized){monitor=0;selected=null;reason="Choose a source again";}
        }
        foreach(var skin in skins)
            if(!eligible || !skin.Visible || skin.Active!="Glass")skin.Fallback(!solid&&skin.Visible,p.Blur);
        if(eligible){
            if(monitor!=0 && skins.Any(s=>s.Visible && !s.Exclude(true))){
                Stop("Cannot exclude the overlay from capture");return;
            }
            if(!clock.IsEnabled)clock.Start();
            Frame();
        }else Report(restriction.Length>0?restriction:reason);
    }
    void Report(string detail)
    {
        var active=skins.Where(s=>s.Visible).Select(s=>s.Active).Distinct().ToArray();
        string name=active.Length==0?"Hidden":string.Join(" + ",active);
        if(detail.Length==0 && app.Options.Material=="Glass" && !Authorized)detail="Allow desktop or window sampling for live refraction";
        if(detail.Length==0 && app.Options.Material=="Acrylic" && name=="Solid")detail="Native backdrop unavailable";
        string text=$"Requested {app.Options.Material}  ·  Active {name}  ·  WPF tier {Tier}"+
            (detail.Length>0?"\n"+detail:"");
        if(text==Status)return;
        Status=text;Changed?.Invoke();
    }

    void Frame()
    {
        try{
            if(frames?.Closed==true){Stop("Source closed");return;}
            bool desktop=monitor!=0;
            nint source=monitor;
            Desktop.Rect rect=displayRect;
            if(desktop){
                var s=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==displayName);
                if(s==null || app.Surface.Display!=displayName || MonitorFromPoint(s.Bounds.Location,0)!=monitor ||
                    s.Bounds!=System.Drawing.Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B)){
                    Stop("Display changed · allow the new display to resume");return;
                }
            }else{
                if(selected is not {} src || !BarTasks.Alive(src)){Stop("Source closed");return;}
                source=src.Handle;
                if(Desktop.GetForegroundWindow()!=source){Pause("Activate the chosen window to resume");return;}
                if(Acrylic.DwmGetWindowAttribute(source,9,out rect,16)!=0 ||
                    !skins.Any(s=>s.Region(rect,out _))){
                    Pause("Move the chosen window behind the island or bar");return;
                }
            }
            int w=rect.R-rect.L,h=rect.B-rect.T;
            if(frames!=null && (w!=previousWidth||h!=previousHeight)){
                Pause("Resizing source");return;
            }
            if(frames==null){
                if(!GraphicsCaptureSession.IsSupported()){Stop("Window capture unavailable");return;}
                clock.Interval=TimeSpan.FromMilliseconds(desktop && !app.Options.ReduceMotion && app.Options.Pacing!="Power saver"?24:50);
                previousWidth=w;previousHeight=h;
                frames=new WindowFrames(source,desktop);started=Environment.TickCount64;
            }
            foreach(var skin in skins)
                if(skin.Active=="Glass" && !skin.Region(rect,out _))skin.Fallback(skin.Visible,app.Options.Blur);
            // Keep one pool frame while visible so a moving surface can recrop a static source.
            var frame=frames.Next();
            if(frame!=null){latest?.Dispose();latest=frame;}
            if(latest==null){
                if(Environment.TickCount64-started>3000)Stop("No frames received");
                return;
            }
            if(!desktop && Desktop.GetForegroundWindow()!=source)return;
            foreach(var skin in skins){
                if(skin.Region(rect,out var crop))skin.Draw(frames,latest,crop,app.Options.Blur,frame!=null);
                else skin.Fallback(skin.Visible,app.Options.Blur);
            }
            Report(desktop?"Live desktop · Stop in Appearance or the tray":"Live window · Stop in Appearance or from the tray");
        }catch(Exception){Stop("Capture unavailable · choose a source to retry");}
    }
    void Pause(string detail)
    {
        clock.Interval=TimeSpan.FromMilliseconds(210);
        if(frames!=null){
            latest?.Dispose();latest=null;
            frames.Dispose();frames=null;
            foreach(var s in skins)s.Fallback(s.Visible,app.Options.Blur);
        }
        Report(detail);
    }
}
