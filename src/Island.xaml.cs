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
    readonly SurfaceSkin skin;
    readonly DispatcherTimer dwell=new(){Interval=TimeSpan.FromMilliseconds(180)};
    readonly DispatcherTimer grace=new(){Interval=TimeSpan.FromMilliseconds(350)};
    readonly DispatcherTimer clock=new();
    readonly DispatcherTimer topology=new(){Interval=TimeSpan.FromMilliseconds(180)};
    readonly MotionClock frames,playhead;
    readonly RectangleGeometry played=new();
    double waveWidth;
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
        frames=new(owner);playhead=new(owner);
        playhead.Tick+=(_,_)=>Advance();
        IsVisibleChanged+=(_,_)=>TrackPlayback();
        InitializeComponent();skin=app.Materials.Attach(this,Shell,Rim);frames.Tick+=RenderStep;
        dwell.Tick+=(_,_)=>{dwell.Stop(); if(IsMouseOver && app.Options.Hover) Expand(true);};
        grace.Tick+=(_,_)=>{
            if(MenuOpen || IsMouseCaptureWithin || Mouse.LeftButton==MouseButtonState.Pressed) return;
            grace.Stop();
            if(!IsMouseOver) Expand(false);
        };
        MouseEnter+=(_,_)=>{grace.Stop(); if(!expanded && app.Options.Hover) dwell.Start();};
        MouseLeave+=(_,_)=>{dwell.Stop(); if(expanded && !app.Probe) grace.Start();};
        MouseLeftButtonDown+=(_,e)=>{ if(!expanded){Expand(true);e.Handled=true;} };
        PreviewMouseWheel+=(_,e)=>{
            if(!timerPage && (expanded || Strip) && app.Sound is {Ready:true} output){
                output.Set(output.Level+Math.Sign(e.Delta)*2);e.Handled=true;
            }
        };
        MouseRightButtonUp+=(_,_)=>app.OpenSettings();
        clock.Tick+=(_,_)=>Tick();
        topology.Tick+=(_,_)=>{topology.Stop();Refresh();app.Materials.Refresh();};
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
        playhead.Stop();
        dwell.Interval=TimeSpan.FromMilliseconds(p.Dwell);
        var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==p.Monitor)??Screen.PrimaryScreen!;
        area=screen.WorkingArea;Display=screen.DeviceName;
        scale=Desktop.Scale(screen);
        Resources["Accent"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(
            SystemParameters.HighContrast?"#FFFFFF":p.Theme switch {"Iris"=>"#C0AEFF","Amber"=>"#FFC46C","Contrast"=>"#FFFFFF",_=>"#74F1C4"}));
        System.Windows.Documents.Typography.SetNumeralAlignment(ContentLayer,p.Tabular?FontNumeralAlignment.Tabular:FontNumeralAlignment.Proportional);
        Card.Width=p.Shallow?366:344;
        Card.Height=p.Shallow?152:188;
        CoverBox.Height=CoverBox.Width=p.Shallow?66:80;
        Details.Margin=new Thickness(CoverBox.Width+8,0,120,0);
        SelectPanel(timerPage);
        dwell.Stop();grace.Stop();clock.Stop();
        if(p.Hidden || app.State.Hidden){expanded=false;EndAnimation();Hide();Art.Source=MiniArt.Source=null;Tint.Background=null;SourceBadge.Text="";SourceBadge.ToolTip=null;Artist.Text=Song.Text=Caption.Text="";return;}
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
        TrackPlayback();
        if(!IsVisible)return;
        if(app.Timer.Active && !app.Slim && app.State.Feedback==null)Caption.Text=TimerText();
        TimerDigits.Text=app.State.Done?"Complete":OpenNotch.Focus.Format(app.Seconds);
        TimerLabel.Text=app.State.Done?"Dismiss":app.Timer.Until!=null?"Pause":app.Timer.Paused>0?"Resume":"Start focus";
        RailLabel.Text=timerPage?"Focus timer":app.State.Done?"Focus complete":app.Timer.Active?TimerText():"Now playing";
        if(!app.State.Seeking){
            var m=app.Song;
            Position.Maximum=Math.Max(1,m.Length);
            Position.Value=m.At(Environment.TickCount64);
            Timeline();
        }
    }
    void TrackPlayback()
    {
        if(!stopped && IsVisible && expanded && !timerPage && !app.State.Seeking && app.Song.Playing &&
            app.Song.Length>0 && Motion.Enabled(app.Options))playhead.Start();
        else playhead.Stop();
    }
    void Advance()
    {
        var song=app.Song;
        if(app.State.Seeking || !song.Playing || !Motion.Enabled(app.Options)){playhead.Stop();return;}
        double value=song.At(Environment.TickCount64);
        if(value>=song.Length)playhead.Stop();
        if(Math.Abs(Position.Value-value)<.0001)return;
        Position.Value=value;
        if(WaveLine.Data!=null)ClipWave();
    }
    void ClipWave()=>played.Rect=new Rect(0,0,(Card.Width-12)*Position.Value/Position.Maximum,24);
    bool timerPage;
    void SelectPanel(bool focus)
    {
        timerPage=focus;
        MusicPanel.Visibility=focus?Visibility.Collapsed:Visibility.Visible;
        TimerPanel.Visibility=focus?Visibility.Visible:Visibility.Collapsed;
        MusicGlyph.Foreground=focus?Brushes.LightGray:(Brush)Resources["Accent"];
        FocusGlyph.Foreground=focus?(Brush)Resources["Accent"]:Brushes.LightGray;
        UpdateTime();
    }
    void MusicPage(object s,RoutedEventArgs e)=>SelectPanel(false);
    void TimerPage(object s,RoutedEventArgs e)=>SelectPanel(true);
    void ResetFocus(object s,RoutedEventArgs e)=>app.FocusAction(app.Timer.Minutes);
    void Timeline()
    {
        var m=app.Song;
        TimeCode.Text=m.Length>0?OpenNotch.Focus.Format((int)Position.Value):"—";
        Remaining.Text=m.Length>0?"−"+OpenNotch.Focus.Format((int)Math.Max(0,m.Length-Position.Value)):"—";
        bool wave=app.Options.Wave && m.Playing && m.Length>0;
        Position.Foreground=wave?Brushes.Transparent:(Brush)Resources["Accent"];
        if(!wave || !expanded || timerPage){WaveLine.Data=null;return;}
        ClipWave();
        if(WaveLine.Data!=null && waveWidth==Card.Width)return;
        waveWidth=Card.Width;
        var path=new StreamGeometry();
        using(var c=path.Open()){
            c.BeginFigure(new Point(0,12),false,false);
            double end=Card.Width-12;
            for(double x=1;x<=end;x++)c.LineTo(new Point(x,12+3*Math.Sin(x*.42)),true,false);
        }
        path.Freeze();
        WaveLine.Clip=played;WaveLine.Data=path;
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
        MiniArt.Source=Strip && !app.Timer.Active && app.State.Feedback==null?m.Cover:null;
        var source=app.Player?.Sources.FirstOrDefault(a=>a.Id==m.Source).Name;
        SourceBadge.Text=string.IsNullOrWhiteSpace(source)?"♫":System.Globalization.StringInfo.GetNextTextElement(source);
        SourceBadge.ToolTip=source;
        if(!app.Options.Tinted || SystemParameters.HighContrast)Tint.Background=null;
        else if(Art.Source!=m.Cover || Tint.Background==null)
            Tint.Background=m.Cover==null
                ?new LinearGradientBrush(Color.FromRgb(110,74,158),Color.FromRgb(65,26,29),30)
                :new ImageBrush(m.Cover){Stretch=Stretch.UniformToFill,Viewbox=new Rect(.25,.25,.04,.04)};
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
        if(slider==Position)Timeline();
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
        target=open?(app.Options.Shallow?Frame.Low:Frame.Full):Strip?Frame.Strip:Frame.Idle;
        if(open)UpdateTime();else playhead.Stop();
        EndAnimation();
        if(immediate || frame==target || app.Options.ReduceMotion || !SystemParameters.ClientAreaAnimation)
        {frame=target;PaintFrame();return;}
        start=frame;
        double travel=Math.Clamp(Math.Abs(target.H-frame.H)/Math.Max(1,(app.Options.Shallow?Frame.Low.H:Frame.Full.H)-40),.12,1);
        duration=Motion.Duration(app.Options,(open?220:160)*Math.Sqrt(travel));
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
    void PlaceArtwork(double t)
    {
        bool travel=t>0 && t<1 && MiniArt.Source!=null && !timerPage;
        TravelArt.Visibility=travel?Visibility.Visible:Visibility.Collapsed;
        MiniArt.Opacity=Art.Opacity=travel?0:1;
        if(!travel)return;
        // Match the two image rectangles in DIP, including the six-unit badge gutter.
        double cover=CoverBox.Width;
        double size=22+(cover*84/90-22)*t;
        double left=15+((app.Options.Shallow?22:20)-15)*t;
        double top=frame.H*.5-11-(cover*.5-2)*t;
        TravelArt.Width=TravelArt.Height=size;
        TravelArt.CornerRadius=new CornerRadius(6+(cover/6-6)*t);
        TravelArt.RenderTransform=new TranslateTransform(left,top);
    }
    void PaintFrame()
    {
        var p=app.Options;
        double t=Math.Clamp((frame.H-40)/((p.Shallow?Frame.Low.H:Frame.Full.H)-40),0,1);
        double zoom=p.Scale/100d*(1+t*(p.OpenScale/100d-1));
        double radius=frame.R*p.Corners/100d;
        double width=frame.W+(p.Attached?2*Math.Min(radius*.58,frame.H*.27):0);
        zoom=Math.Min(zoom,Math.Min(area.Width/width,area.Height/frame.H)/scale);
        var b=Box.Place(area.Left,area.Top,area.Width,area.Height,scale,width*zoom,frame.H*zoom,radius*zoom,p);
        Width=b.Width/scale; Height=b.Height/scale;
        var outline=Outline.Build(b.Width,b.Height,b.Radius,p.Attached);
        skin.Radius=radius*zoom;
        Shell.Clip=Rim.Data=Outline.Path(outline,scale);
        ContentLayer.Width=frame.W;ContentLayer.Height=frame.H;
        ContentLayer.LayoutTransform=new ScaleTransform(zoom,zoom);
        PlaceArtwork(t);
        Rest.Opacity=1-Motion.Ease((t-.32)/.40);
        Rest.Visibility=t<.72?Visibility.Visible:Visibility.Collapsed;
        Card.Visibility=t>.52?Visibility.Visible:Visibility.Collapsed;
        Card.Opacity=Motion.Ease((t-.52)/.43);
        Card.IsHitTestVisible=expanded && frame.H>=Card.Height && frame.W>=Card.Width && t>.96;
        Desktop.Place(handle,b,outline);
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
        EndAnimation();playhead.Stop();clock.Stop();dwell.Stop();grace.Stop();topology.Stop();
        if(Shortcut) Desktop.UnregisterHotKey(handle,1);
    }
}
