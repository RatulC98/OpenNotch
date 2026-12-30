using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using Screen=System.Windows.Forms.Screen;

namespace OpenNotch;

internal partial class Settings : Window
{
    readonly App app;
    Screen[] screens=Screen.AllScreens;
    string? lastAccess;
    bool ready,dragging;
    int seekSource,seekGeneration;
    Media? seekPlayer;
    int[] ids=[];
    static readonly int[] lengths=[1,5,10,15,20,25,30,45,60,90,120];
    internal Settings(App owner)
    {
        app=owner;
        InitializeComponent();
        Hint.Text=app.Surface.Shortcut?"Ctrl + Alt + N  ·  Open controls     /     Esc  ·  Close":"Shortcut unavailable. Open controls from the tray.";
        Length.ItemsSource=lengths.Select(n=>$"{n} min").ToArray();
        Policy.ItemsSource=new[]{"Hide","Slim","Show"};
        SurfaceChoice.ItemsSource=new[]{"Solid","Acrylic","Glass"};
        app.Materials.Changed+=MaterialState;
        Themes.ItemsSource=new[]{"Mint","Iris","Amber","Contrast"};
        Scope.ItemsSource=new[]{"Own screen","All apps","As Windows"};
        MotionSpeed.ItemsSource=new[]{"Relaxed","Normal","Quick"};
        Pacing.ItemsSource=new[]{"Fluid","Balanced","Power saver"};
        Dwell.ItemsSource=new[]{"150 ms","180 ms"};
        Speed.ItemsSource=new[]{"Slow","Normal","Fast","Instant"};
        Edge.ItemsSource=new[]{"Bottom","Left","Right"};
        ResetPage.Visibility=Visibility.Collapsed;
        Activated+=(_,_)=>LoadValues();
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){Search.Focus();Search.SelectAll();e.Handled=true;}
            if(e.Key==Key.Escape)Close();};
        app.Changed+=Sync;
        app.Pulse+=UpdateTime;
        Closed+=(_,_)=>{app.Materials.Changed-=MaterialState;app.Changed-=Sync; app.Pulse-=UpdateTime; if(dragging)app.Send(Signal.SeekEnd);};
        LoadValues();
        if(app.SafeMode){
            Tabs.SelectedItem=SystemTab;
            Hint.Text="Recovery mode   ·   Reconnect devices to resume integrations.";
        }
    }
    async void ReadStartup(bool? enable=null)
    {
        AtLogin.IsEnabled=false;
        var state=await Login.Status(enable);
        AtLogin.IsChecked=state.On;
        StartupNote.Text=state.Hint;
        AtLogin.IsEnabled=state.Editable&&!app.Probe;
    }
    void QuitApp(object sender,RoutedEventArgs e)=>app.Shutdown();
    void StartupClick(object s,RoutedEventArgs e)=>ReadStartup(AtLogin.IsChecked);
    void OnSystem(object sender,RoutedEventArgs e)
    {
        if(e.OriginalSource!=Tabs || Status==null)return;
        ResetPage.Visibility=SystemTab.IsSelected||PlaybackTab.IsSelected||Tabs.SelectedIndex<0?Visibility.Collapsed:Visibility.Visible;
        if(Tabs.Template.FindName("PageScroll",Tabs) is ScrollViewer scroll){
            scroll.VerticalScrollBarVisibility=TaskbarTab.IsSelected?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
            scroll.ScrollToTop();
        }
        if(!SystemTab.IsSelected)return;
        ReadStartup();Status.Text=app.Health();
    }
    void UpdateStatus(object sender,RoutedEventArgs e)=>Status.Text=app.Health();
    void Retry(object sender,RoutedEventArgs e)
    {
        app.Reconnect();Status.Text=app.Health();
        Hint.Text=app.Surface.Shortcut?"Ctrl + Alt + N  ·  Open controls     /     Esc  ·  Close":"Open controls from the tray.";
    }
    void LoadValues()
    {
        ready=false;
        screens=Screen.AllScreens;
        Displays.ItemsSource=new[]{"Follow primary"}.Concat(screens.Select((s,i)=>$"{i+1}  ·  {s.Bounds.Width} × {s.Bounds.Height}"));
        var p=app.Options;
        Displays.SelectedIndex=1+Array.FindIndex(screens,s=>s.DeviceName==p.Monitor);
        SurfaceChoice.SelectedItem=p.Material;Frost.Value=p.Blur;UpdatePreview();
        Themes.SelectedItem=p.Theme;Policy.SelectedItem=p.Fullscreen;
        Range();
        Offset.Value=p.Offset; Inset.Value=p.Inset;
        Dwell.SelectedIndex=p.Dwell==150?0:1;
        MotionSpeed.SelectedItem=p.MotionSpeed;Pacing.SelectedItem=p.Pacing;Liquid.IsChecked=p.LiquidOpening;
        Hover.IsChecked=p.Hover;Reduced.IsChecked=p.ReduceMotion;
        Attached.IsChecked=p.Attached;Inset.IsEnabled=!p.Attached;
        Overall.Value=p.Scale;ExpandedSize.Value=p.OpenScale;Roundness.Value=p.Corners;
        Shallow.IsChecked=p.Shallow;Tinted.IsChecked=p.Tinted;Wave.IsChecked=p.Wave;Tabular.IsChecked=p.Tabular;
        var b=p.Bar??new BarPreview();
        ReplaceBar.IsChecked=p.ReplaceTaskbar;ReplaceBar.IsEnabled=p.BarEnabled&&!app.SafeMode;
        EnableBar.IsChecked=p.BarEnabled;EnableBar.IsEnabled=!app.SafeMode;
        Scope.SelectedItem=b.Scope;Speed.SelectedItem=b.Speed;
        HideMax.IsChecked=b.HideMax;HideFull.IsChecked=b.HideFull;
        ShowTimer.IsChecked=b.Timer;ShowBattery.IsChecked=b.Battery;
        ShowSound.IsChecked=b.Sound;ShowNetwork.IsChecked=b.Network;ShowNotices.IsChecked=b.Notices;
        Edge.SelectedItem=b.Edge;Floating.IsChecked=b.Floating;AllScreens.IsChecked=b.AllScreens;
        AutoHide.IsChecked=b.AutoHide;Minimal.IsChecked=b.Minimal;ShowMusic.IsChecked=b.Music;ShowClock.IsChecked=b.Clock;
        Thumbnails.IsChecked=b.Thumbnails;Dock.IsChecked=b.Dock;Magnify.Value=b.Magnification;
        RenderSample(b);
        Sync();
        ready=true;
    }
    void ListWindows(object sender,RoutedEventArgs e)
    {
        SourceWindow.ItemsSource=BarTasks.List();
        SourceWindow.IsDropDownOpen=true;
    }
    void SelectedSource(object sender,RoutedEventArgs e)=>MaterialState();
    void Allow(object sender,RoutedEventArgs e)
    {
        if(SourceWindow.SelectedItem is TaskEntry window)app.Materials.Select(window);
        SourceWindow.ItemsSource=null;
        MaterialState();
    }
    void AllowDesktop(object sender,RoutedEventArgs e)
    {
        app.Materials.SelectDisplay();MaterialState();
    }
    void StopCapture(object sender,RoutedEventArgs e)=>app.Materials.Stop();
    void UpdatePreview()
    {
        var p=app.Options;
        GlassOptions.Visibility=p.Material=="Glass"?Visibility.Visible:Visibility.Collapsed;
        Frost.IsEnabled=p.Material!="Solid";
        SampleMaterial.Configure(p);
        MaterialState();
    }
    void MaterialState()
    {
        ActiveMaterial.Text=app.Materials.Status+(SampleMaterial.Failed?" · Preview unavailable":"");
        DesktopGlass.IsEnabled=!app.SafeMode;
        StopGlass.IsEnabled=app.Materials.Authorized;
        AllowGlass.IsEnabled=SourceWindow.SelectedItem is TaskEntry && !app.SafeMode;
    }
    void Sync()
    {
        bool old=ready;ready=false;
        var m=app.Song;
        if(SystemTab.IsSelected && lastAccess!=app.Player?.Access){lastAccess=app.Player?.Access;Status.Text=app.Health();}
        Track.Text=m.Title+"  ·  "+m.Artist;
        bool enabled=app.Player?.Busy!=true;
        Playback.Content=m.Playing?"Pause":"Play";
        Playback.IsEnabled=enabled && m.Toggle;
        NextButton.IsEnabled=enabled && m.Next;PrevButton.IsEnabled=enabled && m.Previous;
        Seek.IsEnabled=enabled && m.Seek;
        var choices=app.Player?.Sources??[];
        if(!ids.SequenceEqual(choices.Select(t=>t.Id)) || Sources.ItemsSource==null){
            ids=choices.Select(t=>t.Id).ToArray();
            Sources.ItemsSource=new[]{"Automatic"}.Concat(choices.Select((t,i)=>$"{i+1}  ·  {t.Name}")).ToArray();
        }
        Sources.SelectedIndex=1+Array.IndexOf(ids,app.Player?.Pinned??0);
        Volume.IsEnabled=MuteButton.IsEnabled=app.Sound?.Ready==true;
        MuteButton.Content=app.Sound?.Label??"No audio";
        if(!Volume.IsMouseCaptureWithin)Volume.Value=app.Sound?.Level??0;
        Power.Text=app.Battery;
        Length.IsEnabled=!app.Timer.Active;
        Length.SelectedIndex=Array.IndexOf(lengths,app.Timer.Minutes);
        StartTimer.Content=app.State.Done?"Dismiss":app.Timer.Until!=null?"Pause":app.Timer.Paused>0?"Resume":"Start";
        UpdateTime();
        ReplaceBar.IsChecked=app.Options.ReplaceTaskbar;ReplaceBar.IsEnabled=app.Options.BarEnabled&&!app.SafeMode;
        ReplaceHint.Text=app.ReplacementError??(
            app.Options.ReplaceTaskbar && app.Options.BarEnabled?"Windows tray hidden. Press Ctrl+Alt+N or reopen OpenNotch for settings.":
            "Try replacement for 20 seconds. Right-click Start to restore the Windows tray.");
        EnableBar.IsChecked=app.Options.BarEnabled;EnableBar.IsEnabled=!app.SafeMode;
        Hidden.IsChecked=app.Options.Hidden;Compact.IsChecked=app.Options.Compact;
        OffsetLabel.Text=$"{Offset.Value:+0;-0;0} DIP";InsetLabel.Text=$"{Inset.Value:0} DIP";
        ready=old;
    }
    void UpdateTime()
    {
        bool old=ready;ready=false;
        Countdown.Text=app.State.Done?"Complete":OpenNotch.Focus.Format(app.Seconds);
        var song=app.Song;
        if(!dragging){
            Seek.Maximum=Math.Max(1,song.Length);
            Seek.Value=song.At(Environment.TickCount64);
        }
        TimeCode.Text=song.Length>0?OpenNotch.Focus.Format((int)Seek.Value)+" / "+OpenNotch.Focus.Format((int)song.Length):"—";
        ready=old;
    }
    void SelectSource(object sender,RoutedEventArgs e)
    {
        if(ready && Sources.SelectedIndex>=0)app.Player?.Pin(Sources.SelectedIndex==0?0:ids[Sources.SelectedIndex-1]);
    }
    void Duration(object sender,RoutedEventArgs e)
    {
        if(ready && Length.SelectedIndex>=0)app.FocusAction(lengths[Length.SelectedIndex]);
    }
    void ToggleTimer(object sender,RoutedEventArgs e)
    {
        if(app.State.Done)app.Send(Signal.Dismiss);else app.FocusAction();
    }
    void ResetTimer(object sender,RoutedEventArgs e)=>app.FocusAction(app.Timer.Minutes);
    void Mute(object sender,RoutedEventArgs e)=>app.Sound?.Set(null);
    void LevelChanged(object s,RoutedPropertyChangedEventArgs<double> e){if(ready)app.Sound?.Set((int)Math.Round(e.NewValue));}
    void SeekDown(object s,MouseButtonEventArgs e){dragging=true;seekSource=app.Song.Source;seekPlayer=app.Player;seekGeneration=app.Player?.Generation??0;app.Send(Signal.SeekStart);}
    void SeekLost(object s,MouseEventArgs e){if(dragging){dragging=false;app.Send(Signal.SeekEnd);}}
    void SeekUp(object s,MouseButtonEventArgs e)
    {
        if(!dragging)return;
        double v=Seek.Value;
        dragging=false;app.Send(Signal.SeekEnd);
        if(seekPlayer==app.Player && seekGeneration==app.Player?.Generation && app.Song.Source==seekSource)app.Player?.Command(0,v);
    }
    void SeekChanged(object s,RoutedPropertyChangedEventArgs<double> e)
    {
        if(ready && !dragging && Seek.IsKeyboardFocusWithin)app.Player?.Command(0,e.NewValue);
    }
    Screen? Selected=>Displays.SelectedIndex>0?screens[Displays.SelectedIndex-1]:null;
    void Range()
    {
        var screen=Selected??Screen.PrimaryScreen!;
        double max=Math.Max(0,Math.Floor(screen.WorkingArea.Width/Desktop.Scale(screen)/2-78));
        Offset.Minimum=-max;Offset.Maximum=max;
    }
    void Change(object sender,RoutedEventArgs e)
    {
        if(!ready)return;
        ready=false; Range();ready=true;
        Inset.IsEnabled=Attached.IsChecked!=true;
        app.Apply(app.Options with{
            Monitor=Selected?.DeviceName??"",Offset=(int)Offset.Value,Inset=(int)Inset.Value,Hover=Hover.IsChecked==true,
            ReduceMotion=Reduced.IsChecked==true,Hidden=Hidden.IsChecked==true,Theme=Themes.SelectedItem as string??"Mint",
            Compact=Compact.IsChecked==true,Fullscreen=Policy.SelectedItem as string??"Hide",
            Attached=Attached.IsChecked==true, Scale=(int)Overall.Value,OpenScale=(int)ExpandedSize.Value,
            Corners=(int)Roundness.Value,Shallow=Shallow.IsChecked==true,Tinted=Tinted.IsChecked==true,
            Material=SurfaceChoice.SelectedItem as string??"Solid",Blur=(int)Frost.Value,
            MotionSpeed=MotionSpeed.SelectedItem as string??"Normal",Pacing=Pacing.SelectedItem as string??"Balanced",
            Dwell=Dwell.SelectedIndex==0?150:180,LiquidOpening=Liquid.IsChecked==true,
            Wave=Wave.IsChecked==true,Tabular=Tabular.IsChecked==true
        });
        UpdatePreview();
        RenderSample(app.Options.Bar??new());
    }
    bool sampleHover;
    void RenderSample(BarPreview b)
    {
        bool motion=!app.Options.ReduceMotion && SystemParameters.ClientAreaAnimation;
        Extras.IsEnabled=!b.Minimal;
        Liquid.IsEnabled=MotionSpeed.IsEnabled=Pacing.IsEnabled=Dock.IsEnabled=motion;
        Magnify.IsEnabled=motion&&b.Dock;
        Scene.Show(b with{Dock=motion&&b.Dock},sampleHover);
    }
    void Sample(object s,RoutedEventArgs e)
    {
        sampleHover=!sampleHover;
        HoverSample.Content=sampleHover?"End hover":"Simulate hover";
        RenderSample(app.Options.Bar??new());
    }
    void PreviewMinimize(object sender,RoutedEventArgs e)
    {
        new MinimizeSample(app,this,app.Options.Bar?.Edge??"Bottom").ShowDialog();
    }
    void EnableClick(object sender,RoutedEventArgs e)
    {
        if(!ready)return;
        if(sender==ReplaceBar){
            if(ReplaceBar.IsChecked==true)app.TryReplacement(this);
            else app.RestoreTaskbar();
        }else app.Apply(app.Options with{BarEnabled=EnableBar.IsChecked==true});
    }
    void BarChange(object s,RoutedEventArgs e)
    {
        if(!ready)return;
        var b=new BarPreview(Edge.SelectedItem as string??"Bottom",Floating.IsChecked==true,AllScreens.IsChecked==true,
            AutoHide.IsChecked==true,Minimal.IsChecked==true,ShowMusic.IsChecked==true,ShowClock.IsChecked==true,
            Thumbnails.IsChecked==true,Dock.IsChecked==true,(int)Magnify.Value,
            Scope.SelectedItem as string??"Own screen",HideMax.IsChecked==true,HideFull.IsChecked==true,
            Speed.SelectedItem as string??"Normal",ShowTimer.IsChecked==true,ShowBattery.IsChecked==true,
            ShowSound.IsChecked==true,ShowNetwork.IsChecked==true,ShowNotices.IsChecked==true);
        RenderSample(b);
        app.SaveBar(b);
    }
    void Center(object s,RoutedEventArgs e)
    {
        app.Apply(app.Options with{Offset=0,Attached=true,Hidden=false});
        LoadValues();
    }
    void Filter(object sender,TextChangedEventArgs e)
    {
        if(Tabs==null)return;
        var words=Search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var pages=Tabs.Items.Cast<TabItem>().ToArray();
        foreach(var page in pages){
            string keywords=$"{page.Header} {page.Tag}";
            page.Visibility=words.All(w=>keywords.Contains(w,StringComparison.OrdinalIgnoreCase))?Visibility.Visible:Visibility.Collapsed;
        }
        if(Tabs.SelectedItem is not TabItem selected || selected.Visibility!=Visibility.Visible)
            Tabs.SelectedItem=pages.FirstOrDefault(t=>t.Visibility==Visibility.Visible);
        Hint.Text=Tabs.SelectedIndex<0?"No matching pages. Clear the search to show all settings.":
            words.Length>0?"Matching settings pages":"Ctrl + F  ·  Search settings     /     Esc  ·  Close";
    }
    void Previous(object s,RoutedEventArgs e)=>app.Player?.Command(-1);
    void Next(object s,RoutedEventArgs e)=>app.Player?.Command(1);
    void Play(object s,RoutedEventArgs e)=>app.Player?.Command(0);
    void Reset(object s,RoutedEventArgs e)
    {
        var p=app.Options;
        if(TaskbarTab.IsSelected)app.Apply(p with{Bar=new(),LiquidOpening=true,ReplaceTaskbar=false});
        else if(AccessibilityTab.IsSelected)app.Apply(p with{ReduceMotion=false,Tabular=true,MotionSpeed="Normal",Pacing="Balanced"});
        else if(IslandTab.IsSelected)app.Apply(p with{Monitor="",Offset=0,Inset=8,Hover=true,Dwell=180,Compact=false,Fullscreen="Hide",Hidden=false,Attached=false});
        else if(AppearanceTab.IsSelected)app.Apply(p with{Theme="Mint",Material="Solid",Blur=50,Scale=100,OpenScale=100,Corners=100,Shallow=false,Tinted=false,Wave=false});
        LoadValues();
    }
    void Done(object s,RoutedEventArgs e)=>Close();
}
