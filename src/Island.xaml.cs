using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

namespace OpenNotch;

internal partial class Island : Window
{
    readonly App app;
    readonly DispatcherTimer dwell=new(){Interval=TimeSpan.FromMilliseconds(180)};
    readonly DispatcherTimer grace=new(){Interval=TimeSpan.FromMilliseconds(350)};
    readonly DispatcherTimer clock=new();
    readonly DispatcherTimer topology=new(){Interval=TimeSpan.FromMilliseconds(180)};
    readonly DispatcherTimer frames=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
    readonly Stopwatch animation=new();
    Frame frame=Frame.Idle, start, target;
    int duration;
    bool expanded, stopped;
    nint handle;
    double scale;
    System.Drawing.Rectangle area;
    internal string Display="";
    bool syncing;
    int seekingId,seekGeneration;
    Media? seekPlayer;
    bool Strip=>!app.Slim && (app.Options.Compact || app.Song.Playing || app.State.Feedback!=null || app.Timer.Active);
    internal bool MenuOpen, Shortcut;
    internal nint Handle=>handle;
    internal bool Expanded=>expanded;
    internal bool Animating=>animation.IsRunning;

    internal Island(App owner)
    {
        app=owner;
        InitializeComponent();frames.Tick+=RenderStep;
        dwell.Tick+=(_,_)=>{dwell.Stop(); if(IsMouseOver && app.Options.Hover) Expand(true);};
        grace.Tick+=(_,_)=>{
            if(MenuOpen || IsMouseCaptureWithin || Mouse.LeftButton==MouseButtonState.Pressed) return;
            grace.Stop();
            if(!IsMouseOver) Expand(false);
        };
        MouseEnter+=(_,_)=>{grace.Stop(); if(!expanded && app.Options.Hover) dwell.Start();};
        MouseLeave+=(_,_)=>{dwell.Stop(); if(expanded && !app.Probe) grace.Start();};
        MouseLeftButtonDown+=(_,e)=>{ if(!expanded){Expand(true);e.Handled=true;} };
        MouseRightButtonUp+=(_,_)=>app.OpenSettings();
        clock.Tick+=(_,_)=>Tick();
        topology.Tick+=(_,_)=>{topology.Stop();Refresh();};
        app.Changed+=UpdateCard;
        app.Pulse+=UpdateTime;
    }
    internal void Start()
    {
        handle=new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(handle)!.AddHook(Proc);
        Desktop.SetWindowLongW(handle,-20, Desktop.GetWindowLongW(handle,-20)|0x08000080);
        Shortcut=!app.Probe && Desktop.RegisterHotKey(handle,1,0x4003,0x4E);
        Refresh();
    }
    nint Proc(nint h,int msg,nint w,nint l,ref bool handled)
    {
        switch(msg)
        {
            case 0x21: handled=true;return 3; // MA_NOACTIVATE
            case 0x312 when w==1 && Shortcut: handled=true; Dispatcher.InvokeAsync(app.OpenSettings); break;
            case 0x7E: case 0x1A: case 0x2E0: case 0x218:
                if(!stopped){topology.Stop();topology.Start();} break;
        }
        return 0;
    }
    internal void Refresh()
    {
        if(stopped)return;
        var p=app.Options;
        var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==p.Monitor)??Screen.PrimaryScreen!;
        area=screen.WorkingArea;Display=screen.DeviceName;
        scale=Desktop.Scale(screen);
        Resources["Accent"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(
            SystemParameters.HighContrast?"#FFFFFF":p.Theme switch {"Iris"=>"#C0AEFF","Amber"=>"#FFC46C","Contrast"=>"#FFFFFF",_=>"#74F1C4"}));
        dwell.Stop();grace.Stop();clock.Stop();
        if(p.Hidden || app.State.Hidden){expanded=false;EndAnimation();Hide();Art.Source=null;Artist.Text=Song.Text=Caption.Text="";return;}
        if(app.Slim)expanded=false;
        Tick(); UpdateCard();
        if(!IsVisible){frame=Strip?Frame.Strip:Frame.Idle;PaintFrame();Show();UpdateTime();}
        if(!app.Probe)Topmost=true;
        Expand(expanded,true);
        if(expanded && !IsMouseOver && !app.Probe) grace.Start();
    }
    void Tick()
    {
        var now=DateTime.Now;
        var m=app.Song;
        Caption.Text=app.Slim?now.ToString("HH:mm"):app.State.Feedback??
            (app.Timer.Active?TimerText():Strip?(m.Playing?"▶  ":"Ⅱ  ")+m.Title:now.ToString("HH:mm"));
        clock.Stop();
        clock.Interval=TimeSpan.FromSeconds(60-now.Second);
        if(!app.Options.Hidden && !app.State.Hidden && !Strip)clock.Start();
    }
    string TimerText()=>(app.Timer.Paused>0?"Paused  ":"Focus  ")+OpenNotch.Focus.Format(app.Seconds);
    void UpdateTime()
    {
        if(!IsVisible)return;
        if(app.Timer.Active && !app.Slim && app.State.Feedback==null)Caption.Text=TimerText();
        TimerLabel.Text=app.State.Done?"✓  Done   ·   Dismiss":app.State.Flash?.Text??
            (app.Timer.Active?(app.Timer.Paused>0?"▶  ":"Ⅱ  ")+TimerText():$"◷  Focus   ·   {app.Timer.Minutes} min");
        if(!app.State.Seeking){
            var m=app.Song;
            Position.Maximum=Math.Max(1,m.Length);
            Position.Value=m.At(Environment.TickCount64);
            TimeCode.Text=m.Length>0?OpenNotch.Focus.Format((int)Position.Value):"—";
        }
    }
    static readonly Geometry PlayingShape=Shape("M0 0 H5 V18 H0Z M10 0 H15 V18 H10Z");
    static readonly Geometry PausedShape=Shape("M2 0 L17 9 2 18Z");
    static Geometry Shape(string path){var shape=Geometry.Parse(path);shape.Freeze();return shape;}
    void UpdateCard()
    {
        if(stopped||app.State.Hidden||app.Options.Hidden)return;
        Tick();
        var m=app.Song;
        Song.Text=m.Title;Artist.Text=m.Artist;
        Art.Source=m.Cover;Fallback.Visibility=m.Cover==null?Visibility.Visible:Visibility.Hidden;
        PlaySymbol.Data=m.Playing?PlayingShape:PausedShape;
        AutomationProperties.SetName(PlayButton,m.Playing?"Pause":"Play");
        bool free=app.Player?.Busy!=true;
        PlayButton.IsEnabled=free && m.Toggle;
        PrevButton.IsEnabled=free && m.Previous; NextButton.IsEnabled=free && m.Next;
        Position.IsEnabled=free && m.Seek;
        syncing=true;
        Volume.IsEnabled=MuteButton.IsEnabled=app.Sound?.Ready==true;
        if(!Volume.IsMouseCaptureWithin)Volume.Value=app.Sound?.Level??0;
        MuteIcon.Text=app.Sound?.Muted==true?"\uE74F":"\uE767";
        syncing=false;
        UpdateTime();
        if(IsVisible && !expanded && target!=(Strip?Frame.Strip:Frame.Idle))Expand(false);
    }
    void TimerClick(object s,RoutedEventArgs e)
    {
        if(app.State.Done || app.State.Flash!=null)app.Send(Signal.Dismiss);
        else app.FocusAction();
    }
    void BeginSeek(object s,MouseButtonEventArgs e)
    {
        seekingId=app.Song.Source;seekPlayer=app.Player;seekGeneration=seekPlayer?.Generation??0;
        app.Send(Signal.SeekStart);
        Position.CaptureMouse();SetFromPointer(Position,e);e.Handled=true;
    }
    void SetFromPointer(System.Windows.Controls.Slider slider,MouseEventArgs e)
    {
        var x=(e.GetPosition(slider).X-6)/Math.Max(1,slider.ActualWidth-12);
        slider.Value=slider.Maximum*Math.Clamp(x,0,1);
        if(slider==Position)TimeCode.Text=OpenNotch.Focus.Format((int)slider.Value);
    }
    void VolumeDown(object s,MouseButtonEventArgs e)
    {
        Volume.CaptureMouse();SetFromPointer(Volume,e);e.Handled=true;
    }
    void VolumeUp(object s,MouseButtonEventArgs e)
    {
        if(Volume.IsMouseCaptured){SetFromPointer(Volume,e);Volume.ReleaseMouseCapture();e.Handled=true;}
    }
    void Scrub(object s,MouseEventArgs e)
    {
        if(s is System.Windows.Controls.Slider slider && slider.IsMouseCaptured && e.LeftButton==MouseButtonState.Pressed)
            SetFromPointer(slider,e);
    }
    void LoseSeek(object s,MouseEventArgs e)
    {
        if(app.State.Seeking)app.Send(Signal.SeekEnd);
    }
    void EndSeek(object s,MouseButtonEventArgs e)
    {
        if(!app.State.Seeking)return;
        SetFromPointer(Position,e);
        double pos=Position.Value;
        e.Handled=true;
        Position.ReleaseMouseCapture();
        app.Send(Signal.SeekEnd);
        if(seekPlayer==app.Player && seekGeneration==app.Player?.Generation && seekingId==app.Song.Source)app.Player?.Command(0,pos);
    }
    void Mute(object s,RoutedEventArgs e)=>app.Sound?.Set(null);
    void AdjustVolume(object s,RoutedPropertyChangedEventArgs<double> e)
    {
        if(!syncing && IsLoaded)app.Sound?.Set((int)Math.Round(e.NewValue));
    }
    internal void Expand(bool open,bool immediate=false)
    {
        dwell.Stop();
        if(open && (app.Slim || app.State.Hidden))return;
        expanded=open;
        target=open?Frame.Full:Strip?Frame.Strip:Frame.Idle;
        EndAnimation();
        if(immediate || frame==target || app.Options.ReduceMotion || !SystemParameters.ClientAreaAnimation)
        {frame=target;PaintFrame();return;}
        start=frame;duration=open?220:160;
        animation.Restart();
        frames.Start();
    }
    void RenderStep(object? sender,EventArgs e)
    {
        double fraction=animation.Elapsed.TotalMilliseconds/duration;
        frame=fraction>=1?target:start.Toward(target,fraction);
        if(fraction>=1)EndAnimation();
        PaintFrame();
    }
    void EndAnimation(){animation.Reset();frames.Stop();}
    void PaintFrame()
    {
        var b=Box.Place(area.Left,area.Top,area.Width,area.Height,scale,frame.W,frame.H,frame.R,app.Options);
        Width=b.Width/scale; Height=b.Height/scale;
        Shell.CornerRadius=new CornerRadius(frame.R);
        double t=Math.Clamp((frame.H-40)/180,0,1);
        Rest.Opacity=Math.Clamp(1-t*3,0,1);
        Rest.Visibility=t<.34?Visibility.Visible:Visibility.Collapsed;
        Card.Visibility=t>.32?Visibility.Visible:Visibility.Collapsed;
        Card.Opacity=Math.Clamp((t-.32)/.68,0,1);
        Card.IsHitTestVisible=t>.95;
        Desktop.Place(handle,b);
    }
    void Play(object s,RoutedEventArgs e)=>app.Player?.Command(0);
    void Previous(object s,RoutedEventArgs e)=>app.Player?.Command(-1);
    void Next(object s,RoutedEventArgs e)=>app.Player?.Command(1);
    void Configure(object s,RoutedEventArgs e)=>app.OpenSettings();
    void Dismiss(object s,RoutedEventArgs e)=>Expand(false);
    internal void Stop()
    {
        stopped=true;
        app.Changed-=UpdateCard;app.Pulse-=UpdateTime;
        EndAnimation();clock.Stop();dwell.Stop();grace.Stop();topology.Stop();
        if(Shortcut) Desktop.UnregisterHotKey(handle,1);
    }
}
