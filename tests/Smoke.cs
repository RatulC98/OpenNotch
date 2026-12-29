using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

namespace OpenNotch;

internal static class Smoke
{
    public static void Background()
    {
        var app=new Application();
        var bg=new Window{Title="OpenNotch test surface",WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,Background=Brushes.SlateGray,
            Width=510,Height=280,Topmost=true,ShowActivated=false,ShowInTaskbar=false};
        var wa=SystemParameters.WorkArea;
        bg.Left=wa.Left+(wa.Width-bg.Width)/2;bg.Top=wa.Top+90;
        var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(22)};
        timeout.Tick+=(_,_)=>app.Shutdown();
        timeout.Start();
        app.Run(bg);
    }
    static void Assert(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        File.AppendAllText("checks.txt","PASS  "+label+Environment.NewLine);
    }
    static void Capture(Window w,string name)
    {
        w.UpdateLayout();
        var image=new RenderTargetBitmap((int)Math.Round(w.ActualWidth),(int)Math.Round(w.ActualHeight),96,96,PixelFormats.Pbgra32);
        image.Render(w);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Create(name+".png");
        encoder.Save(output);
    }
    static void Audit(Window view,string title)
    {
        var elements=new System.Collections.Generic.List<FrameworkElement>();
        void Walk(DependencyObject parent){
            foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()){
                if(child is FrameworkElement item && item.IsVisible &&
                   item is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Slider or
                   System.Windows.Controls.ComboBox or System.Windows.Controls.TabItem)
                    elements.Add(item);
                Walk(child);
            }
        }
        Walk(view);
        Assert(elements.Count>0,title+" exposes interactive controls");
        foreach(var item in elements){
            var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(item);
            if(string.IsNullOrWhiteSpace(peer?.GetName()))throw new Exception("Missing UI Automation name: "+title+" "+item.Name);
            if(view is Settings && item.IsEnabled && !item.Focusable)throw new Exception("Not focusable: "+item.Name);
        }
        Assert(true,title+" names and keyboard path audited ("+elements.Count+" controls)");
    }
    static void Replay()
    {
        Assert(!Recovery.Begin(),"Clean launch has no interrupted startup");
        Assert(Recovery.Begin(),"Simulated interrupted startup triggers recovery");
        Recovery.Ready();
        Assert(!File.Exists(Path.Combine(Store.Root,"startup.pending")),"Successful startup clears recovery state");
        var old=new Preferences(Offset:-137,Theme:"Iris");
        old.Save();new Preferences(Offset:300).Save();
        var preferences=Path.Combine(Store.Root,"preferences.json");
        File.WriteAllText(preferences,"{incomplete");
        Assert(Preferences.Load(new())==old && Store.Recovered,"Invalid primary restores last valid preferences");
        File.WriteAllText(preferences,new string('x',65537));
        File.WriteAllText(preferences+".bak","null");
        Assert(Preferences.Load(new())==new Preferences(),"Oversized and invalid settings use safe defaults");
        File.WriteAllText(preferences,"{\"Offset\":41,\"Compact\":true,\"Theme\":\"Iris\"}");
        var upgraded=Preferences.Load(new());
        Assert(upgraded.Offset==41 && upgraded.Compact && upgraded.Theme=="Iris" && upgraded.Fullscreen=="Hide","Legacy preferences upgrade");
        Assert(!Directory.EnumerateFiles(Store.Root,"*.tmp").Any(),"No temporary preferences left after save");
        File.WriteAllText(preferences,"""{"Schema":2,"Offset":-71,"Inset":16,"Monitor":"DISPLAY2","Hover":false,"ReduceMotion":true,"Theme":"Amber","Fullscreen":"Slim","Compact":true}""");
        var migrated=Preferences.Load(new());
        Assert(migrated==new Preferences("DISPLAY2",-71,16,false,true,false,"Amber",true,"Slim",3),"0.4 fixture retains placement, hover, motion and accent");
        var revised=migrated with{Bar=new BarPreview("Right",Dock:true),Attached=true,Wave=true,Scale=125};
        revised.Save();
        Assert(Preferences.Load(new())==revised,"Phase 5 preferences round-trip");
        foreach(double factor in new[]{1d,1.5d}){
            var bounds=Box.Place(0,0,1920,1080,factor,440,174,25,revised);
            var path=Outline.Path(Outline.Build(bounds.Width,bounds.Height,bounds.Radius,true),factor);
            Assert(bounds.Y==0 && !path.FillContains(new Point(3,14)) && path.FillContains(new Point(220,3)),
                $"Attachment and shoulder cutout at {factor:P0}");
        }
        var date=DateTimeOffset.UnixEpoch;
        var focus=new Focus(1).Toggle(date);
        Assert(focus.Left(date.AddSeconds(20))==40,"Deterministic countdown");
        var paused=focus.Toggle(date.AddSeconds(20));
        Assert(paused.Left(date.AddHours(1))==40 && paused.Toggle(date).Left(date.AddSeconds(41))==0,"Pause, resume and missed deadline");
        var display=new System.Drawing.Rectangle(-1920,0,1920,1080);
        Assert(App.Covers(display,-1920,0,0,1080) && !App.Covers(display,0,0,1920,1080) &&
            !App.Covers(display,-1920,0,0,1040),"Negative origin fullscreen excludes other displays and work area");
        var stored=System.Text.Json.JsonSerializer.Deserialize<Focus>(System.Text.Json.JsonSerializer.Serialize(focus));
        Assert(stored?.Left(date.AddHours(4))==0,"Restored timer recognizes a missed deadline");
        var state=new Activity();
        for(int i=0;i<10;i++)state=state.Reduce(Signal.Volume,i*50,i.ToString());
        Assert(state.Reduce(Signal.Pulse,1649).Feedback=="9" && state.Reduce(Signal.Pulse,1650).Feedback==null,"Ten volume events coalesce with exact expiry");
        var power=state.Reduce(Signal.Power,700,"Battery").Reduce(Signal.Volume,800,"Volume");
        Assert(power.Feedback=="Battery","Power takes priority over volume");
        var hold=new Activity().Reduce(Signal.SeekStart,0).Reduce(Signal.Timer,10);
        Assert(hold.Seeking && hold.Done && hold.Feedback==null && hold.Reduce(Signal.SeekEnd,25).Feedback=="Focus complete","Timer completion queues during seek");
        Assert(hold.Reduce(Signal.Hide,11).Reduce(Signal.Timer,12).Reduce(Signal.Show,14)==new Activity(),"Lock clears pending feedback");
        Assert(Activity.Suppress(false,false,true,"Hide")&&!Activity.Suppress(false,false,false,"Hide")&&!Activity.Suppress(false,false,true,"Slim"),"Fullscreen suppression is scoped to selected screen");
        Assert(Activity.Pick([2,3],3,2,2,n=>n==2)==3 && Activity.Pick([2],3,0,3,n=>true)==2,"Pin priority and source removal");
        Assert(Activity.Pick([2,3],0,2,2,n=>n==3)==3,"Playing source beats paused source");
        Assert(new SongInfo(Playing:true,Position:1,Length:4,Rate:2,Stamp:1000).At(2000)==3,"Timeline interpolation follows playback rate");
        var fallback=state.Reduce(Signal.GraphicsError,500);
        Assert(fallback.Software && fallback==fallback.Reduce(Signal.GraphicsError,501),"Single renderer fallback per process");
    }
    internal static async void Run(App app,Process bg,nint foreground)
    {
        int code=0;
        try
        {
            File.WriteAllText("checks.txt","");
            Replay();
            var island=app.Surface;
            await Task.Delay(300);
            bg.Refresh();
            var other=bg.MainWindowHandle;
            if(other==0)other=FindWindowW(null,"OpenNotch test surface");
            Desktop.SetWindowPos(island.Handle,0,0,0,0,0,0x13); await Task.Delay(150); Assert(other!=0,"Separate process test window present");
            Assert(Box.Place(-1920,-300,1920,1080,1.5,156,34,17,new())==new Box(-1077,-288,234,51,25),"Negative origin and 150% DPI");
            var edge=Box.Place(0,0,1280,720,2,384,220,26,new(Offset:5000));
            Assert(edge.X+edge.Width==1280,"Clamped at display edge");
            Assert(Frame.Idle.Toward(Frame.Full,1)==Frame.Full,"Animation reaches exact target");
            var screen=Screen.PrimaryScreen!;
            var area=screen.WorkingArea;
            var dpi=Desktop.Scale(screen);
            void Check(Frame frame,string label)
            {
                Desktop.GetWindowRect(island.Handle,out var r);
                var box=Box.Place(area.Left,area.Top,area.Width,area.Height,dpi,frame.W,frame.H,frame.R,app.Options);
                Assert(r.L==box.X && r.T==box.Y && r.R-r.L==box.Width && r.B-r.T==box.Height,
                    $"{label} bounds ({r.L},{r.T}) {r.R-r.L}x{r.B-r.T}");
                
                Desktop.GetWindowRect(other,out var rect);
                File.AppendAllText("checks.txt",$"Test surface {other} ({rect.L},{rect.T}) overlay {island.Handle} corner {Desktop.WindowFromPoint(new(r.L+1,r.T+1))} margin {Desktop.WindowFromPoint(new(r.R+2,r.T+5))}\n");
                Assert(Desktop.WindowFromPoint(new((r.L+r.R)/2,(r.T+r.B)/2))==island.Handle,label+" center reaches island");
                Assert(Desktop.WindowFromPoint(new(r.L+1,r.T+1))==other && Desktop.WindowFromPoint(new(r.R+2,r.T+5))==other,
                    label+" corner and outer margin reach background app");
                Assert(Desktop.GetForegroundWindow()==foreground,label+" preserves foreground");
            }
            Check(Frame.Idle,"Clock");Capture(island,"clock");
            app.Sound=new Audio(app);app.Sound.Start();
            var priorVolume=app.Sound.Level;var priorMute=app.Sound.Muted;
            app.Preview=new SongInfo("Alpine glow","Juniper Valley",false,true,true,true,true,74,224,1,Environment.TickCount64);
            app.Apply(app.Options with{Compact=true});await Task.Delay(120);
            Check(Frame.Strip,"Strip");Capture(island,"strip");
            app.Apply(app.Options with{ReduceMotion=false});
            island.Expand(true);await Task.Delay(85);island.Expand(false);await Task.Delay(240);
            Assert(!island.Animating && !island.Expanded,"Mid-transition reversal stops frame subscription");
            island.Expand(true);await Task.Delay(320); for(int j=0;j<25 && island.Animating;j++)await Task.Delay(30); await Task.Delay(50);
            Check(Frame.Full,"Panel"); Capture(island,"panel");
            Audit(island,"Island");
            app.FocusAction(1);app.FocusAction();
            Assert(app.Timer.Until!=null,"Focus timer starts");
            app.FocusAction();Assert(app.Timer.Paused>0,"Focus timer pauses");
            app.FocusAction(25);app.Preview=null;
            app.Apply(app.Options with{Hidden=true});
            Assert(!Desktop.IsWindowVisible(island.Handle),"Hidden mode removes window");
            app.Apply(app.Options with{Hidden=false,Compact=false,ReduceMotion=true});
            await Task.Delay(120);
            Check(Frame.Idle,"Restored");
            File.AppendAllText("checks.txt","Default audio endpoint available = "+app.Sound.Ready+"\\n".Replace("\\n",Environment.NewLine));
            app.Preview=new SongInfo("Alpine glow","Juniper Valley",false,true,true,true,true,74,224,1,Environment.TickCount64);
            var settings=new Settings(app){ShowActivated=false};
            settings.Show(); await Task.Delay(180);
            Capture(settings,"settings");
            Audit(settings,"Playback");
            Assert(settings.IsVisible,"Settings panel opens");
            settings.Tabs.SelectedIndex=1;await Task.Delay(80);Capture(settings,"appearance");
            Audit(settings,"Appearance");
            settings.Search.Text="dock";
            Assert(settings.TaskbarTab.IsSelected,"Search finds taskbar by dock setting");
            settings.Search.Clear();
            var before=app.Options;
            settings.HoverSample.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            foreach(string edgeName in new[]{"Bottom","Left","Right"}){
                settings.Edge.SelectedItem=edgeName;
                await Task.Delay(90);Capture(settings,"bar-"+edgeName);
                Assert((app.Options.Bar??new BarPreview()).Edge==edgeName && app.Options with{Bar=before.Bar}==before && screen.WorkingArea==area,
                    edgeName+" preview changes only sample preferences");
            }
            Assert(settings.Scene.ActualHeight>80 && settings.Scene.ActualHeight<=200,"Preview has visible bounds above the options");
            settings.AutoHide.IsChecked=true;
            settings.AllScreens.IsChecked=true;
            settings.Minimal.IsChecked=true;
            Assert(!settings.Extras.IsEnabled && app.Options.Bar is {AllScreens:true,AutoHide:true,Minimal:true},"Minimal mode keeps secondary choices and disables dependent inputs");
            settings.ResetPage.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Assert(app.Options.Bar==new BarPreview(),"Taskbar reset restores only preview defaults");
            Audit(settings,"Taskbar");
            settings.Tabs.SelectedItem=settings.AccessibilityTab;await Task.Delay(80);Audit(settings,"Accessibility");
            settings.Tabs.SelectedItem=settings.IslandTab;await Task.Delay(80);Audit(settings,"Island");Capture(settings,"island");
            settings.Tabs.SelectedItem=settings.SystemTab;await Task.Delay(150);Capture(settings,"system");
            Audit(settings,"System");
            Assert(settings.Status.Text.Contains("OpenNotch"),"Diagnostics display local metrics");
            settings.Close();
            Assert(app.Sound.Level==priorVolume && app.Sound.Muted==priorMute,"Opening settings preserves volume and mute");
            var original=app.Options;
            app.Preview=app.Preview! with{Title=new string('W',95),Artist=new string('A',80),Playing=true};
            app.Apply(original with{Attached=true,Shallow=true,Wave=true,Tinted=true,Scale=100});
            island.Expand(true,true);await Task.Delay(130);
            Desktop.GetWindowRect(island.Handle,out var attached);
            Assert(attached.T==area.Top && Desktop.WindowFromPoint(new(attached.L+2,attached.T+16))!=island.Handle
                && Desktop.WindowFromPoint(new((attached.L+attached.R)/2,attached.T+15))==island.Handle,"Native shoulder passes input outside the attached surface");
            Assert(island.WaveLine.Data!=null && island.Art.Source==null,"Playing wave with fallback artwork");
            Capture(island,"attached-long");
            app.Preview=app.Preview with{Title="Alpine glow",Artist="Juniper Valley"};
            app.Apply(app.Options with{Scale=150});await Task.Delay(100);
            Capture(island,"attached-150");
            ((System.Windows.Controls.Button)island.FocusGlyph.Parent).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            await Task.Delay(60);Capture(island,"focus");
            Assert(island.TimerPanel.IsVisible,"Panel rail opens the focus timer");
            ((System.Windows.Controls.Button)island.MusicGlyph.Parent).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            app.Preview=app.Preview with{Playing=false};
            foreach(int percent in new[]{100,150}){
                app.Apply(original with{Scale=percent,Attached=true,Wave=true,Compact=true});
                island.Expand(true,true);
                Assert(island.WaveLine.Data==null,"Paused timeline flattens at "+percent+"%");
                island.Expand(false,true);await Task.Delay(55);
                Capture(island,"compact-"+percent);
                app.Send(Signal.Volume,"Volume   64%");await Task.Delay(55);
                Assert(island.Caption.Text=="Volume   64%","Volume HUD at "+percent+"%");
                Capture(island,"hud-"+percent);
                app.Send(Signal.Dismiss);
                app.Preview=null;
                app.Apply(app.Options with{Compact=false});await Task.Delay(55);
                Capture(island,"idle-"+percent);
                app.Preview=new SongInfo("Alpine glow","Juniper Valley",false,true,true,true,true,74,224,1,Environment.TickCount64);
            }
            app.Apply(original);island.Expand(false,true);
            app.Sound.Dispose();app.Sound=null;
            app.Preview=null;
            island.Hide();
            using var observer=new Media(app);
            observer.Start(); await Task.Delay(1200);
            Assert(observer.Connected,"Windows media session manager connects");
            foreach(var row in observer.Sources.Take(3)){
                observer.Pin(row.Id); await Task.Delay(450);
                if(observer.Sources.Any(p=>p.Id==row.Id))
                    Assert(observer.Song.Source==row.Id,"Pinned session selected without playback commands");
            }
            observer.Pin(0);Assert(observer.Pinned==0,"Automatic media selection restored");
            File.AppendAllText("checks.txt","Detected session count = "+observer.Sources.Length+Environment.NewLine);
            observer.Dispose();
            if(GetWindowThreadProcessId(other,out var owner)!=0 && owner==bg.Id)PostMessageW(other,16,0,0);
            await island.Stress();
            if(Environment.GetCommandLineArgs().Contains("--motion"))await island.MeasureMotion();
        }
        catch(Exception error){File.AppendAllText("checks.txt",error.ToString());code=1;}
        finally{bg.Refresh();if(!bg.HasExited)bg.CloseMainWindow();var h=FindWindowW(null,"OpenNotch test surface");
            if(h!=0 && GetWindowThreadProcessId(h,out var pid)!=0 && pid==bg.Id)PostMessageW(h,16,0,0);
            app.Shutdown(code);}
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern nint FindWindowW(string? cls,string name);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessageW(nint h,int msg,nint w,nint l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
}
internal partial class Island
{
    // Observe layout on the dispatcher. This is not a measurement of the panel's physical presentation time.
    internal async Task MeasureMotion()
    {
        if(!SystemParameters.ClientAreaAnimation){
            File.AppendAllText("checks.txt","Motion test skipped because Windows animation is disabled\n");return;
        }
        app.Options=app.Options with{ReduceMotion=false};
        Show();
        bool open=false;
        long begin=0;
        double first=0;
        int ticks=0;
        void OnFrame(object? sender,EventArgs args){
            if(ticks++==0)first=Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        }
        frames.Tick+=OnFrame;
        var latency=new double[200];
        File.WriteAllText("motion.csv","Cycle,State,FirstUpdateMs,TransitionMs,Updates\n");
        try{
            for(int i=0;i<200;i++){
                open=!open;ticks=0;first=0;
                begin=Stopwatch.GetTimestamp();
                Expand(open);
                while(Animating){
                    if(Stopwatch.GetElapsedTime(begin).TotalSeconds>3)throw new Exception("Stalled transition");
                    await Task.Delay(10);
                }
                if(Expanded!=open || ticks==0)throw new Exception("Unexpected motion state");
                latency[i]=first;
                File.AppendAllText("motion.csv",FormattableString.Invariant(
                    $"{i/2+1},{(open?"Open":"Close")},{first:F3},{Stopwatch.GetElapsedTime(begin).TotalMilliseconds:F3},{ticks}\n"));
            }
            Array.Sort(latency);
            File.AppendAllText("checks.txt",$"PASS  100 animated cycles completed, p95 first layout update {latency[189]:F3} ms\n");
        }
        finally{frames.Tick-=OnFrame;Hide();}
    }
    [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr p,uint kind);
    [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h,IntPtr r);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r,int x,int y);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr r);
    internal async Task Stress()
    {
        // Exercise the real WPF layout and HWND without flashing a thousand popups on the user's desktop.
        topology.Stop();grace.Stop();dwell.Stop();EndAnimation();
        area=new System.Drawing.Rectangle(System.Windows.Forms.SystemInformation.VirtualScreen.Right+800,0,1024,700);
        app.Preview=new("Test session","Offline",false,true,true,true,true,25,120);
        UpdateCard();Expand(false,true);Show();
        await Task.Delay(120);
        using var process=Process.GetCurrentProcess();
        var samples=new double[2000];
        var testRegion=CreateRectRgn(0,0,1,1);
        File.WriteAllText("stress.csv","Cycles,WorkingMiB,PrivateMiB,ManagedMiB,Handles,GDI,USER\n");
        uint beforeGdi=0,beforeUser=0;
        int errors=0;
        void Sample(int count)
        {
            process.Refresh();
            var gdi=GetGuiResources(process.Handle,0);
            var user=GetGuiResources(process.Handle,1);
            if(count==0){beforeGdi=gdi;beforeUser=user;}
            File.AppendAllText("stress.csv",FormattableString.Invariant(
                $"{count},{process.WorkingSet64/1048576d:F2},{process.PrivateMemorySize64/1048576d:F2},{GC.GetTotalMemory(false)/1048576d:F2},{process.HandleCount},{gdi},{user}\n"));
        }
        try{
            for(int cycle=-100;cycle<1000;cycle++){
                if(cycle==0)Sample(0);
                for(int step=0;step<2;step++){
                    long start=Stopwatch.GetTimestamp();
                    Expand(step==0,true);
                    UpdateLayout();
                    if(cycle>=0)samples[cycle*2+step]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    if(cycle>=0 && cycle<100){
                        Desktop.GetWindowRect(Handle,out var r);
                        if(GetWindowRgn(Handle,testRegion)==0 || !PtInRegion(testRegion,(r.R-r.L)/2,(r.B-r.T)/2) ||
                            PtInRegion(testRegion,1,1)||PtInRegion(testRegion,r.R-r.L+1,5)) errors++;
                    }
                    await Dispatcher.Yield(DispatcherPriority.Background);
                }
                if(cycle>=0 && (cycle+1)%100==0)Sample(cycle+1);
            }
            await Task.Delay(1000);
            Sample(1000);
            Array.Sort(samples);
            File.AppendAllText("checks.txt",$"p95 immediate layout work {samples[1899]:F3} ms\n");
            if(errors>0)throw new Exception($"Window region mismatches {errors}");
            File.AppendAllText("checks.txt","PASS  100 cycles of native region checks\n");
            if(GetGuiResources(process.Handle,0)>beforeGdi+5||GetGuiResources(process.Handle,1)>beforeUser+5)
                throw new Exception("Unexpected native resource growth");
            File.AppendAllText("checks.txt","PASS  1,000 accelerated expand/collapse cycles without GDI or USER growth over five objects\n");
        }finally{DeleteObject(testRegion);Hide();}
    }
}
