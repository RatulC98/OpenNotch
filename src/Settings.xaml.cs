using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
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
        Themes.ItemsSource=new[]{"Mint","Iris","Amber","Contrast"};
        Activated+=(_,_)=>LoadValues();
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        app.Changed+=Sync;
        app.Pulse+=UpdateTime;
        Closed+=(_,_)=>{app.Changed-=Sync; app.Pulse-=UpdateTime; if(dragging)app.Send(Signal.SeekEnd);};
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
    void StartupClick(object s,RoutedEventArgs e)=>ReadStartup(AtLogin.IsChecked);
    void OnSystem(object sender,RoutedEventArgs e)
    {
        if(e.OriginalSource!=Tabs || Status==null || !SystemTab.IsSelected)return;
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
        Themes.SelectedItem=p.Theme;Policy.SelectedItem=p.Fullscreen;
        Range();
        Offset.Value=p.Offset; Inset.Value=p.Inset;
        Hover.IsChecked=p.Hover;Reduced.IsChecked=p.ReduceMotion;
        Sync();
        ready=true;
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
        app.Apply(new(Selected?.DeviceName??"",(int)Offset.Value,(int)Inset.Value,Hover.IsChecked==true,
            Reduced.IsChecked==true,Hidden.IsChecked==true,Themes.SelectedItem as string??"Mint",Compact.IsChecked==true,Policy.SelectedItem as string??"Hide"));
    }
    void Previous(object s,RoutedEventArgs e)=>app.Player?.Command(-1);
    void Next(object s,RoutedEventArgs e)=>app.Player?.Command(1);
    void Play(object s,RoutedEventArgs e)=>app.Player?.Command(0);
    void Reset(object s,RoutedEventArgs e){app.Apply(new());LoadValues();}
    void Done(object s,RoutedEventArgs e)=>Close();
}

