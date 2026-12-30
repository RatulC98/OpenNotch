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
    // Explicit desktop integration test only. Regular probes never hide Explorer.
    internal static int Replacement()
    {
        var screen=Screen.PrimaryScreen!;
        var h=NativeTaskbar.Windows().FirstOrDefault(w=>Screen.FromHandle(w).Primary && Desktop.IsWindowVisible(w));
        if(h==0)return 2;
        bool Wait(bool visible)=>System.Threading.SpinWait.SpinUntil(()=>Desktop.IsWindowVisible(h)==visible,4000);
        NativeTaskbar.Recover();
        var originalArea=screen.WorkingArea;
        var native=new NativeTaskbar();
        native.Update([screen],true);
        if(!Wait(false)){native.Stop();return 7;}
        using(var command=Process.Start(Environment.ProcessPath!,"--restore-taskbar")!){
            if(!command.WaitForExit(5000) || command.ExitCode!=0 || !Wait(true)){native.Stop();return 8;}
        }
        native.Stop();
        native.Update([screen],true);
        if(!Wait(false)){native.Stop();return 9;}
        long start=Environment.TickCount64;
        while(!Desktop.IsWindowVisible(h) && Environment.TickCount64-start<23000){
            System.Threading.Thread.Sleep(350);native.Update([screen],true);
            if(native.Failed)break;
        }
        native.Stop();
        if(Environment.TickCount64-start is <18000 or >22500 || !Wait(true))return 10;
        native.Update([screen]);
        if(!Wait(false)){native.Stop();return 3;}
        bool atEdge=native.Area(screen).Bottom==screen.Bounds.Bottom;
        native.Stop();
        if(!Wait(true))return 4;
        if(!atEdge || Screen.PrimaryScreen!.WorkingArea!=originalArea)return 5;
        native.Update([screen],true);
        if(!Wait(false)){native.Stop();return 11;}
        native.TerminateTestGuard();
        native.Update([screen],true);
        if(!native.Failed || !Wait(true)){native.Stop();return 12;}
        native.Update([screen],true);
        if(!Wait(false)){native.Stop();return 13;}
        if(!System.Threading.SpinWait.SpinUntil(()=>Desktop.IsWindowVisible(h),7500)){native.Stop();return 14;}
        native.Stop();
        native.Update([screen]);
        if(!Wait(false)){native.Stop();return 6;}
        // Deliberately exit without Stop. The outer harness checks recovery.
        return 0;
    }
    public static void Background()
    {
        var app=new Application();
        var bg=new Window{Title="OpenNotch test surface",WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize,Background=Brushes.SlateGray,
            Width=510,Height=280,Topmost=true,ShowActivated=false,ShowInTaskbar=true};
        var tile=new DrawingGroup();
        using(var dc=tile.Open()){
            dc.DrawRectangle(Brushes.LightSkyBlue,null,new Rect(0,0,48,48));
            dc.DrawRectangle(Brushes.DarkSlateBlue,null,new Rect(0,0,24,24));
            dc.DrawRectangle(Brushes.DarkSlateBlue,null,new Rect(24,24,24,24));
        }
        bg.Background=new DrawingBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,48,48)};
        var wa=SystemParameters.WorkArea;
        bg.Left=wa.Left+(wa.Width-bg.Width)/2;bg.Top=wa.Top+90;
        bg.SourceInitialized+=(_,_)=>{
            var source=HwndSource.FromHwnd(new WindowInteropHelper(bg).Handle)!;
            source.AddHook((nint hwnd,int msg,nint w,nint l,ref bool handled)=>{
                if(msg==0x8007 && bg.IsActive){
                    handled=true;
                    bg.Dispatcher.InvokeAsync(async ()=>{
                        var second=new Window{Owner=bg,ShowInTaskbar=false,Width=96,Height=64,Title="Focus fixture"};
                        second.Show();second.Activate();
                        await Task.Delay(1550);
                        second.Close();bg.Activate();
                    });
                }
                return 0;
            });
        };
        var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(150)};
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
                   System.Windows.Controls.ComboBox or System.Windows.Controls.ListBox or System.Windows.Controls.TabItem)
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
        Assert(migrated==new Preferences("DISPLAY2",-71,16,false,true,false,"Amber",true,"Slim",6),"0.4 fixture retains placement, hover, motion and accent");
        var revised=migrated with{Bar=new BarPreview("Right",Dock:true),Attached=true,Wave=true,Scale=125};
        revised.Save();
        Assert(Preferences.Load(new())==revised,"Phase 5 preferences round-trip");
        foreach(double factor in new[]{1d,1.5d}){
            var bounds=Box.Place(0,0,1920,1080,factor,440,174,25,revised);
            var path=Outline.Path(Outline.Build(bounds.Width,bounds.Height,bounds.Radius,true),factor);
            Assert(bounds.Y==0 && !path.FillContains(new Point(3,14)) && path.FillContains(new Point(220,3)),
                $"Attachment and shoulder cutout at {factor:P0}");
        }
        File.WriteAllText(preferences,"""{"Schema":3,"Bar":{"Edge":"Left","Floating":true,"Clock":false}}""");
        var phase5=Preferences.Load(new());
        new Preferences(BarEnabled:true,ReplaceTaskbar:true).Save();
        Assert(!Preferences.Load(new()).ReplaceTaskbar,"Unconfirmed replacement never resumes");
        new Preferences(BarEnabled:true,ReplaceTaskbar:true,TrialAccepted:true).Save();
        Assert(Preferences.Load(new()).ReplaceTaskbar,"Confirmed replacement persists");
        phase5.Save();
        Assert(!phase5.BarEnabled && phase5.Bar is {Edge:"Left",Floating:true,Clock:false,HideFull:true},"Phase 5 preview upgrades without enabling the companion");
        var phase6=phase5 with{BarEnabled=true,Pins=[Environment.ProcessPath!]};
        phase6.Save();
        var fromDisk=Preferences.Load(new());
        Assert(fromDisk.BarEnabled && fromDisk.Pins!.Single()==Environment.ProcessPath,"Persist companion opt-in and shared pin");
        Assert(new Preferences(Material:"broken",Blur:150).Valid() is {Material:"Solid",Blur:100},"Unknown materials and excess blur fail safely");
        Assert(Materials.Restriction(true,false,false,false,true)=="High contrast" &&
            Materials.Restriction(false,true,false,false,true)=="Remote session" &&
            Materials.Restriction(false,false,true,false,true)=="Power saver" &&
            Materials.Restriction(false,false,false,true,true)=="Software rendering" &&
            Materials.Restriction(false,false,false,false,false)=="Windows transparency disabled","Material safety rules");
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
    // Render the actual controls at reproducible progress values. Never read desktop pixels.
    static void Storyboard(CompanionBar bar,LiquidMenu menu,string edge)
    {
        bool side=edge!="Bottom";
        int w=side?398:668,h=side?624:304;
        var sheet=new RenderTargetBitmap(w*6,h*6,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        var anchor=(FrameworkElement)bar.Row.Children[0];
        using(var c=visual.RenderOpen()){
            for(int i=0;i<36;i++){
                bar.SampleDock(Motion.Ease(Math.Min(1,i/12d)));
                bar.UpdateLayout();
                menu.Paint(Motion.Ease(Math.Max(0,i-13)/22d));menu.UpdateLayout();
                double x=side?(edge=="Left"?0:w-bar.Width):(w-bar.Width)/2;
                double y=side?(h-bar.Height)/2:h-bar.Height;
                var point=anchor.TranslatePoint(new Point(anchor.ActualWidth/2,anchor.ActualHeight/2),bar);
                c.PushTransform(new TranslateTransform(i%6*w,i/6*h));
                void Draw(Window window,double left,double top){
                    var frame=new RenderTargetBitmap((int)Math.Round(window.Width),(int)Math.Round(window.Height),96,96,PixelFormats.Pbgra32);
                    frame.Render(window);
                    c.DrawImage(frame,new Rect(left,top,window.Width,window.Height));
                }
                Draw(bar,x,y);
                if(i>=13){
                    double mx=side?(edge=="Left"?bar.Width:x-menu.Width):x+point.X-menu.Width/2;
                    double my=side?y+point.Y-menu.Height/2:y-menu.Height;
                    Draw(menu,mx,my);
                }
                c.Pop();
            }
        }
        sheet.Render(visual);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(sheet));
        using var output=File.Create("motion-"+edge+".png");
        encoder.Save(output);
    }
    static async Task PhaseEight(App app)
    {
        var saved=app.Options;
        var screen=Screen.PrimaryScreen!;
        var area=screen.WorkingArea;
        double dpi=Desktop.Scale(screen);
        var p=saved with{ReduceMotion=false,MotionSpeed="Normal",LiquidOpening=true};
        app.Options=p;
        Assert(Motion.Cap("Balanced",true)==45 && Motion.Cap("Balanced",false)==0 &&
            Motion.Cap("Fluid",true)==0 && Motion.Cap("Power saver",false)==30,"Frame pacing policy");
        Assert(Motion.Duration(p with{ReduceMotion=true},220)==0,"Reduced motion skips interpolation");
        if(Motion.Enabled(p)){
            Assert(Motion.Duration(p with{MotionSpeed="Quick"},220)==147 && Motion.Duration(p,160)==160 &&
                Motion.Duration(p with{MotionSpeed="Relaxed"},220)==297,"Independent transition timings");
        }
        for(int x=-240;x<=240;x++){
            double a=Motion.Warp(x-22,x,.75),b=Motion.Warp(x+22,x,.75);
            if(a>=x||b<=x||b-a<73)throw new Exception("Dock geometry drift");
        }
        Assert(true,"Dock intervals contain their pointer across 481 positions");
        foreach(int hz in new[]{60,120}){
            double previous=0;
            for(int i=0;i<=Math.Ceiling(hz*.22);i++){
                var frame=Frame.Strip.Toward(Frame.Full,i/(hz*.22));
                if(frame.W<previous || frame.W>Frame.Full.W)throw new Exception("Non-monotone expansion");
                previous=frame.W;
            }
            Assert(previous==Frame.Full.W,$"Synthetic {hz} Hz timeline ends exactly on expanded bounds");
        }
        var oldPreview=app.Preview;
        var art=new DrawingImage(new GeometryDrawing(new LinearGradientBrush(Colors.Salmon,Colors.MediumPurple,50),
            null,new RectangleGeometry(new Rect(0,0,84,84))));
        app.Preview=new SongInfo("Horizon","Ocean drive",true,true,true,true,true,12,60,1,Environment.TickCount64,art);
        app.Apply(p with{Dwell=150,Wave=true,Compact=true});
        var island=app.Surface;
        island.Expand(false,true);island.Expand(true);
        await Task.Delay(330);
        double first=island.Position.Value;
        await Task.Delay(150);
        if(Motion.Enabled(p))Assert(island.Position.Value>first && island.Following,"Visible playhead follows the session timestamp");
        app.Send(Signal.SeekStart);double held=island.Position.Value;await Task.Delay(100);
        Assert(!island.Following && held==island.Position.Value,"Pointer seek owns the playhead");
        app.Send(Signal.SeekEnd);
        app.Preview=app.Preview with{Playing=false};
        app.Notify();
        Assert(!island.Following && island.WaveLine.Data==null,"Paused wave is flat with no playhead ticks");
        island.Expand(false,true);
        Assert(!island.Following && !island.Animating,"Collapsed island has no motion subscription");
        app.Preview=oldPreview;
        app.Apply(p);
        if(!Environment.GetCommandLineArgs().Contains("--phase8"))island.Hide();
        using var bar=new CompanionBar(app);
        foreach(string edge in new[]{"Bottom","Left","Right"}){
            var layout=BarLayout.Create(area,edge,dpi,false,default);
            var opts=new BarPreview(Edge:edge,Dock:true);
            bar.Update(layout,opts,true,[],false);
            await Task.Delay(90);
            Capture(bar,"rest-"+edge);
            var handle=new WindowInteropHelper(bar).Handle;
            Desktop.GetWindowRect(handle,out var initial);
            bar.AimDock(22);
            await Task.Delay(420);
            Capture(bar,"dock-"+edge);
            Desktop.GetWindowRect(handle,out var big);
            Assert(!bar.DockMoving && (layout.Side?Math.Abs(initial.T+initial.B-big.T-big.B):
                Math.Abs(initial.L+initial.R-big.L-big.R))<=2,edge+" dock settles about its center");
            if(Motion.Enabled(p))Assert(big.R-big.L>initial.R-initial.L && big.B-big.T>initial.B-initial.T,edge+" dock grows on both axes");
            var anchor=(FrameworkElement)bar.Row.Children[0];
            bar.QuickActions(anchor);
            var menu=bar.Flyout!;
            await Task.Delay(380);
            Assert(menu.IsVisible && menu.Progress==1 && !menu.Moving,edge+" quick actions settle and unsubscribe");
            var focus=System.Windows.Input.Keyboard.FocusedElement;
            var hwnd=new WindowInteropHelper(menu).Handle;
            Desktop.GetWindowRect(hwnd,out var rect);
            Assert(Desktop.WindowFromPoint(new((rect.L+rect.R)/2,(rect.T+rect.B)/2))==hwnd &&
                Desktop.WindowFromPoint(new(rect.L+1,rect.T+1))!=hwnd,edge+" menu native region matches rounded body");
            foreach(var (step,t) in new[]{("start",.10),("mid",.59),("reverse",.39),("finish",1d)}){
                menu.Paint(t);Capture(menu,"menu-"+edge+"-"+step);
            }
            if(Environment.GetCommandLineArgs().Contains("--storyboard"))Storyboard(bar,menu,edge);
            if(Motion.Enabled(p)){
                menu.Paint(.56);menu.Go(false);var previous=menu.Progress;menu.Go(true);
                Assert(menu.Progress==previous,edge+" mid-flight menu reversal preserves geometry");
                await Task.Delay(250);
                Assert(menu.IsKeyboardFocusWithin && focus==System.Windows.Input.Keyboard.FocusedElement,edge+" keyboard focus survives retargeting");
            }
            bar.Dismiss();await Task.Delay(340);
            Assert(bar.Flyout==null && !menu.Moving,edge+" dismissal releases menu clock");
            app.Options=p with{ReduceMotion=true};
            bar.Update(layout,opts,true,[],false);
            bar.OpenMenu(anchor,[("Taskbar settings",()=>{}),("Close",()=>{})]);
            await Task.Delay(70);
            Assert(bar.Flyout is {Progress:1,Moving:false} && !bar.DockMoving,edge+" instant context menu in reduced motion");
            bar.Dismiss(true);
            app.Options=p;
            var tiny=layout with{Area=new(area.X+100,area.Y+100,334,334)};
            bar.Update(tiny,opts,true,[],false);
            await Task.Delay(90);
            ((System.Windows.Controls.Button)bar.Row.Children[^1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            await Task.Delay(380);
            Assert(bar.Flyout is {Progress:1,Moving:false},edge+" overflow menu");
            Capture(bar.Flyout!,"overflow-"+edge);
            bar.Dismiss(true);
        }
        app.Options=saved;
    }
    static async Task TestBar(App app,nint other,int pid,Screen screen)
    {
        var area=screen.WorkingArea;
        var dpi=Desktop.Scale(screen);
        var task=BarTasks.List().Single(w=>w.Handle==other && w.Pid==pid);
        Assert(task.Title=="OpenNotch test surface" && BarTasks.CanPin(task.Key),"Enumerate only the known fixture by HWND and PID, with its full executable identity");
        var sibling=task with{Handle=1234,Display="test"};
        var local=BarTasks.Group([task,sibling],[task.Key],screen.DeviceName,false);
        var all=BarTasks.Group([task,sibling],[task.Key],screen.DeviceName,true);
        Assert(local is [{Pinned:true,Windows.Length:1}] && all is [{Windows.Length:2}],"Shared pin, local tasks and grouped all-display mode");
        Assert(BarTasks.Group([], [task.Key],screen.DeviceName,true) is [{Pinned:true,Windows.Length:0}],"Pin survives last window closing");
        Assert(!BarTasks.CanPin(@"\\server\file.exe") && !BarTasks.CanPin("notepad.exe /arg"),"Only absolute local executable paths can be pinned");
        var p=new BarPreview();
        var normal=BarLayout.Create(area,"Bottom",dpi,false,default);
        var avoid=BarLayout.Create(new(-1920,0,1920,1080),"Left",1.5,false,new(-1920,0,250,280));
        Assert(avoid.Area.Top==280 && avoid.Place(8).Y>=280,"Avoid attached island at negative monitor origin and 150% DPI");
        using(var bar=new CompanionBar(app)){
            foreach(string edge in new[]{"Bottom","Left","Right"}){
                var layout=BarLayout.Create(area,edge,dpi,edge=="Right",default);
                bar.Update(layout,p with{Edge=edge,Floating=layout.Floating},true,local,false);
                await Task.Delay(110);
                var expected=layout.Place(bar.Row.Children.Count);
                var hwnd=new WindowInteropHelper(bar).Handle;
                Desktop.GetWindowRect(hwnd,out var r);
                Assert(bar.IsVisible && r.L==expected.X && r.T==expected.Y && r.R-r.L==expected.Width && r.B-r.T==expected.Height,
                    edge+" real companion bounds");
                Assert(Desktop.WindowFromPoint(new((r.L+r.R)/2,(r.T+r.B)/2))==hwnd && screen.WorkingArea==area,edge+" native input without work-area reservation");
                Capture(bar,"companion-"+edge);
            }
            bar.Update(normal,p,true,local,false);await Task.Delay(90);
            Audit(bar,"Companion");
            bar.Choose(local[0],(FrameworkElement)bar.Row.Children[1],false);
            await Task.Delay(130);
            var view=bar.Chooser!;
            Assert(view.IsVisible && view.Registered==1,"DWM thumbnail registered for the test fixture");
            bar.Dismiss();
            Assert(view.Registered==0 && bar.Chooser==null,"Chooser releases its DWM handle");
            bar.Update(normal,p with{AutoHide=true},true,local,true);
            bar.Update(normal,p with{AutoHide=true},true,local,false);
            var box=normal.Place(bar.Row.Children.Count);
            Assert(!bar.IsVisible && normal.AtEdge(new(box.X+10,area.Bottom-1),box) && !normal.AtEdge(new(box.X+10,area.Bottom-12),box),"Hidden bar owns no input surface and uses a bounded reveal zone");
            bar.Transition(true);
            Assert(bar.IsVisible && bar.State==BarState.Visible,"Reduced motion reveals instantly");
            bar.Transition(false);
            Assert(!bar.IsVisible,"Hide removes the whole companion window");
            app.Options=app.Options with{ReduceMotion=false};
            bar.Update(normal,p with{AutoHide=true,Speed="Fast"},true,local,false);
            bar.Transition(true);await Task.Delay(190);
            Assert(bar.IsVisible,"Reveal transition reaches a visible window");
            bar.Transition(false);await Task.Delay(190);
            Assert(!bar.IsVisible,"Slide-out releases the native surface");
            app.Options=app.Options with{ReduceMotion=true};
            var narrow=normal with{Area=new(area.Left,area.Top,240,260),Dpi=1};
            bar.Update(narrow,p,true,local,false);
            Assert(bar.Row.Children.Count==narrow.Capacity && System.Windows.Automation.AutomationProperties.GetName(bar.Row.Children[^1])=="More","Overflow appears before clipping");
            bar.Update(normal,p with{Minimal=true},false,local,false);
            Assert(bar.Row.Children.Count==2,"Minimal mode shows Start plus app group");
            bar.Update(normal,p,false,local,false);
            Assert(bar.Row.Children.Count==5,"Secondary bar omits primary tray controls");
            bar.Update(normal,p,true,local,true);
            Assert(!bar.IsVisible,"Suppression removes native companion");
        }
        Assert(task.Key.Equals(Environment.ProcessPath,StringComparison.OrdinalIgnoreCase),"Launch fixture identity matches this test executable");
        using(var launched=Process.GetProcessById(BarTasks.Launch(task.Key))){
            try{
                TaskEntry? fixture=null;
                for(int i=0;i<40 && fixture==null;i++){
                    await Task.Delay(100);
                    fixture=BarTasks.List().FirstOrDefault(t=>t.Pid==launched.Id && t.Title==task.Title);
                }
                Assert(fixture!=null,"Launch a pinned test desktop app");
                var pair=BarTasks.Group([task,fixture!],[task.Key],screen.DeviceName,true);
                Assert(pair is [{Windows.Length:2}],"Group two live fixture windows under one pin");
                using var host=new CompanionBar(app);
                host.Update(normal,p,true,pair,false);
                await Task.Delay(130);
                host.Choose(pair[0],(FrameworkElement)host.Row.Children[1],false);
                await Task.Delay(160);
                var preview=host.Chooser!;
                Assert(preview.Registered==2,"Two live DWM previews in the group chooser");
                host.Dismiss();
                InteractiveStart();
                host.FocusBar();await Task.Delay(120);
                bool focused=host.IsActive;
                File.AppendAllText("checks.txt",$"Native bar foreground = {Desktop.GetForegroundWindow()==new WindowInteropHelper(host).Handle}, fixture alive = {BarTasks.Alive(fixture!)}\n");
                bool accepted=BarTasks.Act(fixture!);
                for(int retry=0;retry<20 && Desktop.GetForegroundWindow()!=fixture!.Handle;retry++)await Task.Delay(40);
                File.AppendAllText("checks.txt",$"Test host active = {focused}, foreground request accepted = {accepted}\n");
                Assert(Desktop.GetForegroundWindow()==fixture!.Handle,"Switch to the launched test app");
                Assert(BarTasks.Act(fixture!,true),"Request normal close on the test app");
                await launched.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(6));
                Assert(!BarTasks.Alive(fixture!) && !BarTasks.Act(fixture!),"Reject stale task after process exit");
                host.Update(normal,p,true,local,false);
                Assert(host.Row.Children.Count==9,"App removal preserves other companion controls");
            }finally{if(!launched.HasExited)launched.CloseMainWindow();}
        }
        var original=app.Options;
        app.Options=original with{BarEnabled=true,Bar=p};
        app.Bars.Update(app,false,true);
        Assert(app.Windows.OfType<CompanionBar>().Count()==1,"Manager enables one companion");
        app.Bars.Update(app,true);
        Assert(!app.Windows.OfType<CompanionBar>().Any(),"Session lock tears down all bars");
        app.Bars.Update(app,false,true);
        app.Options=original;app.Bars.Update(app,false);
        Assert(!app.Windows.OfType<CompanionBar>().Any() && app.Surface.IsVisible && screen.WorkingArea==area,"Disable leaves island and native work area intact");
    }
    static async Task RecordTestIsland(Island island)
    {
        // The probe shows only generated art, track and checkerboard pixels here.
        using var capture=new WindowFrames(island.Handle);
        for(int i=0;i<40;i++){
            await Task.Delay(45);
            using var frame=capture.Next();
            if(frame==null)continue;
            var bounds=new Int32Rect(0,0,frame.ContentSize.Width,frame.ContentSize.Height);
            var pixels=capture.Crop(frame,bounds,null);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(pixels));
            using var file=File.Create("glass-recording.png");
            encoder.Save(file);
            Assert(true,"Windows capture received the synthetic island during live rendering");
            return;
        }
        throw new Exception("Missing test recording frame");
    }
    static void InteractiveStart()
    {
        if(!Environment.GetCommandLineArgs().Contains("--interactive"))return;
        var go=new System.Windows.Controls.Button{Content="Run foreground checks",IsDefault=true};
        var prompt=new Window{Title="OpenNotch test controls",Content=go,Topmost=true,Width=310,Height=112,
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        go.Click+=(_,_)=>prompt.DialogResult=true;
        var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(70)};
        timeout.Tick+=(_,_)=>prompt.Close();timeout.Start();
        try{if(prompt.ShowDialog()!=true)throw new OperationCanceledException();}
        finally{timeout.Stop();}
    }
    // Explicit opt-in only. No desktop pixels are serialized.
    static async Task CheckDisplayGlass(App app,Process background)
    {
        var island=app.Surface;
        app.Apply(app.Options with{Material="Glass",Inset=110});
        island.Expand(true,true);
        await Task.Delay(300);
        Assert(!app.Materials.Authorized && !app.Materials.Streaming,"Glass selection alone never starts desktop capture");
        var screen=Screen.PrimaryScreen!;
        using var bar=new CompanionBar(app);
        bar.Update(BarLayout.Create(screen.WorkingArea,"Bottom",Desktop.Scale(screen),false,default),new(),true,[],false);
        try{
            InteractiveStart();
            app.Materials.SelectDisplay();
            for(int i=0;i<50 && bar.Skin.Active!="Glass";i++)await Task.Delay(65);
            File.AppendAllText("checks.txt",app.Materials.Status+Environment.NewLine);
            Assert(app.Materials.Streaming && bar.Skin.Active=="Glass" && app.Materials.Status.Contains("Active Glass  ·"),
                "Desktop refraction reaches island and dock");
            background.Refresh();
            Desktop.SetForegroundWindow(background.MainWindowHandle);
            await Task.Delay(220);
            var before=Desktop.GetForegroundWindow();
            bar.FocusBar();
            island.Expand(false,true);
            await Task.Delay(420);
            File.AppendAllText("checks.txt",$"Focus changed = {Desktop.GetForegroundWindow()!=before}, bar = {bar.Skin.Active}, {app.Materials.Status}\n");
            Assert(Desktop.GetForegroundWindow()!=before && app.Materials.Streaming && bar.Skin.Active=="Glass",
                "Desktop Glass survives a focus change and resize");
            app.Materials.Suspend(true);
            Assert(!app.Materials.Streaming && !app.Materials.Authorized,"Display capture released on lock");
        }finally{app.Materials.Stop();}
    }
    internal static async void Run(App app,Process bg,nint foreground)
    {
        int code=0;
        try
        {
            File.WriteAllText("checks.txt","");
            Replay();
            if(Environment.GetCommandLineArgs().Contains("--phase8")){await PhaseEight(app);return;}
            if(Environment.GetCommandLineArgs().Contains("--desktop-glass-test")){
                await CheckDisplayGlass(app,bg);return;
            }
            var shader=new LensEffect();shader.Configure(320,110,30,50,true);
            Assert(true,"Lens shader compiled. WPF tier "+(RenderCapability.Tier>>16));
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
            if(GetWindowThreadProcessId(other,out var fixturePid)!=0 && fixturePid==bg.Id){
                using var frames=new WindowFrames(other);
                bool sampled=false;
                for(int attempt=0;attempt<50;attempt++){
                    await Task.Delay(40);
                    using var f=frames.Next();
                    if(f==null)continue;
                    var crop=frames.Crop(f,new Int32Rect(15,15,120,60),null);
                    var pixel=new byte[4];crop.CopyPixels(new Int32Rect(10,10,1,1),pixel,4,0);
                    sampled=true;
                    Assert(pixel[3]==255 && pixel[0]>40,"Bounded D3D11 crop from generated test window");
                    break;
                }
                Assert(sampled,"Capture produced at least one frame");
            }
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
            File.AppendAllText("checks.txt",island.MotionState+Environment.NewLine);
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
            var hoverBefore=app.Options.Hover;
            settings.Hover.IsChecked=!hoverBefore;
            settings.Hover.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert(app.Options.Hover!=hoverBefore,"Hover switch applies immediately");
            settings.Hover.IsChecked=hoverBefore;
            settings.Hover.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert(settings.IsVisible,"Settings panel opens");
            settings.Tabs.SelectedIndex=1;await Task.Delay(80);Capture(settings,"appearance");
            Audit(settings,"Appearance");
            var beforeMaterial=app.Options;
            foreach(var material in new[]{"Solid","Acrylic","Glass"}){
                settings.SurfaceChoice.SelectedItem=material;
                settings.Frost.Value=50;
                await Task.Delay(120);
                Assert(!settings.SampleMaterial.Failed && app.Options.Material==material && !app.Materials.Streaming,
                    material+" sample renders without capture");
                File.AppendAllText("checks.txt",app.Materials.Status+Environment.NewLine);
                Capture(settings,"material-"+material);
                settings.SampleMaterial.Pattern="Checker";
                settings.SampleMaterial.Draw(0);
                Capture(settings,"checker-"+material);
                settings.SampleMaterial.Draw(12);
                Capture(settings,"shift-"+material);
                settings.SampleMaterial.Pattern="Spectrum";
            }
            foreach(var pattern in new[]{"Dark","Light"}){
                settings.SampleMaterial.Pattern=pattern;
                settings.SampleMaterial.Draw(0);
                Capture(settings,"glass-"+pattern);
            }
            settings.SampleMaterial.Pattern="Spectrum";
            settings.SurfaceChoice.SelectedItem=beforeMaterial.Material;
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
            foreach(var edgeName in new[]{"Bottom","Left","Right"}){
                var sample=new MinimizeSample(app,settings,edgeName);
                sample.Show();await Task.Delay(90);
                var stage=sample.Stage;
                var focus=System.Windows.Input.Keyboard.FocusedElement;
                app.Options=app.Options with{ReduceMotion=true};
                stage.Animate(true);
                Assert(stage.Progress==1 && !stage.Moving,"Reduced motion snaps "+edgeName);
                stage.Animate(false);
                app.Options=app.Options with{ReduceMotion=false};
                stage.Grouped=true;
                stage.Animate(false);stage.Stop();
                foreach(var (step,value) in new[]{("open",0d),("mid",.48),("closed",1d)}){
                    stage.Grouped=step!="open";stage.Progress=value;stage.InvalidateVisual();await Task.Delay(50);
                    Capture(sample,"minimize-"+edgeName+"-"+step);
                }
                stage.Animate(false);await Task.Delay(130);
                double position=stage.Progress;
                stage.Animate(true);stage.MoveTarget();
                Assert(stage.Progress==position,edgeName+" minimize reverses from painted geometry");
                await Task.Delay(830);
                Assert(stage.Progress==1 && stage.Offset==1 && !stage.Moving &&
                    focus==System.Windows.Input.Keyboard.FocusedElement,edgeName+" grouped target moves and settles without focus changes");
                stage.SetMissing(true);stage.Animate(false);
                Assert(stage.Progress==0 && !stage.Moving,edgeName+" missing target restores immediately");
                sample.Close();app.Options=app.Options with{ReduceMotion=before.ReduceMotion};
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
            await TestBar(app,other,bg.Id,screen);
            if(GetWindowThreadProcessId(other,out var glassPid)!=0 && glassPid==bg.Id){
                var fixture=BarTasks.List().Single(t=>t.Handle==other && t.Pid==bg.Id);
                app.Apply(original with{Material="Glass",Inset=110});
                island.Expand(true,true);
                app.Materials.Select(fixture);
                BarTasks.Act(fixture);
                for(int i=0;i<45 && !app.Materials.Status.Contains("Active Glass");i++)await Task.Delay(80);
                File.AppendAllText("checks.txt","Live test "+app.Materials.Status+Environment.NewLine);
                Assert(app.Materials.Status.Contains("Active Glass") || app.Materials.Status.Contains("Active Solid"),
                    "Glass request resolves to a live surface or a system restriction");
                if(app.Materials.Status.Contains("Active Glass")){
                    await Task.Delay(120);
                    Capture(island,"glass-live");
                    Assert(app.Materials.Streaming,"Window-backed live Glass active");
                    await RecordTestIsland(island);
                    using(var glassBar=new CompanionBar(app)){
                        Acrylic.DwmGetWindowAttribute(other,9,out var bounds,16);
                        var work=System.Drawing.Rectangle.FromLTRB(bounds.L,bounds.T,bounds.R,bounds.B);
                        glassBar.Update(BarLayout.Create(work,"Bottom",dpi,false,default),new BarPreview(),true,
                            BarTasks.Group([fixture],[],screen.DeviceName,true),false);
                        await Task.Delay(420);
                        Capture(glassBar,"glass-bar");
                        Assert(glassBar.Skin.Active=="Glass" && app.Materials.Streaming && glassBar.IsVisible,"Glass shared by island and test companion");
                    }
                    PostMessageW(fixture.Handle,0x8007,0,0);
                    for(int j=0;j<25 && app.Materials.Streaming;j++)await Task.Delay(50);
                    Assert(fixture.Handle!=Desktop.GetForegroundWindow(),"Fixture switched foreground windows");
                    Assert(!app.Materials.Streaming && app.Materials.Authorized,"Changing foreground pauses sampling without losing consent");
                    for(int i=0;i<55 && !app.Materials.Streaming;i++)await Task.Delay(80);
                    Assert(app.Materials.Streaming,"Returning to the selected window resumes sampling");
                    app.Materials.Suspend(true);
                    Assert(!app.Materials.Authorized && !app.Materials.Streaming,"Session lock revokes Glass consent");
                    app.Materials.Suspend(false);
                }
                app.Materials.Stop();
                Assert(!app.Materials.Authorized && !app.Materials.Streaming,"Stopping Glass releases consent and capture");
                app.Apply(original);island.Expand(false,true);
            }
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
            if(Environment.GetCommandLineArgs().Contains("--materials-only"))return;
            await PhaseEight(app);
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
    internal string MotionState=>$"Island frame {frame.W} × {frame.H}, target {target.W} × {target.H}, expanded {expanded}, animating {Animating}, subscribed {frames.IsEnabled}, width {Width}";
    internal bool Following=>playhead.IsEnabled;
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
                Desktop.GetWindowRect(Handle,out var native);
                if(Math.Abs(native.R-native.L-frame.W*scale)>1 || Math.Abs(native.B-native.T-frame.H*scale)>1)
                    throw new Exception("Animation and native window diverged: "+MotionState);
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

internal partial class CompanionBar
{
    internal void SampleDock(double phase)
    {
        pointer=22;
        gain=phase*.4;
        ApplyDock();
    }
}
