using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using Forms=System.Windows.Forms;

namespace OpenNotch;

internal sealed partial class App : Application
{
    internal Materials Materials=null!;
    internal readonly BarManager Bars=new();
    internal Preferences Options = new();
    internal Island Surface = null!;
    internal event Action? Changed;
    internal bool Probe;
    Settings? settings;
    Forms.NotifyIcon? tray;
    Forms.ContextMenuStrip? menu;
    Icon? icon;
    EventWaitHandle? signal;
    RegisteredWaitHandle? wait;

    [STAThread]
    public static int Main(string[] args)
    {

        if(args is ["--taskbar-guard"])return NativeTaskbar.Guard();
        if(args is ["--restore-taskbar"])return NativeTaskbar.RequestRestore();
        bool probe=false;
#if SMOKE
        if(args.Contains("--test-replacement"))return Smoke.Replacement();
        if(args.Contains("--background")) {Smoke.Background();return 0;}
        probe=args.Contains("--probe");
#endif
        using var mutex=new Mutex(true,@"Local\OpenNotch."+(probe?"Probe":"Shell"),out bool first);
        if(!first){
            if(!probe && !args.Contains("--startup") && EventWaitHandle.TryOpenExisting(@"Local\OpenNotch.Show",out var existing))
                using(existing) existing.Set();
            return 0;
        }
        int result=new App{Probe=probe,ShutdownMode=ShutdownMode.OnExplicitShutdown}.Run();
        GC.KeepAlive(mutex);return result;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var neighbors=Process.GetProcessesByName("NotchPixel");
        bool occupied=neighbors.Length>0;
        foreach(var p in neighbors)p.Dispose();
        Options=Probe ? new(Inset:110,Hover:false,ReduceMotion:true) :
            Preferences.Load(new(Offset:occupied?390:0,Attached:true,Inset:6,Dwell:150));
        bool interrupted=!Probe && NativeTaskbar.Recover();
        bool recovery=!Probe && Recovery.Begin();
        if(!Probe && (interrupted || recovery || Store.Recovered)){
            Options=Options with{ReplaceTaskbar=false,TrialAccepted=false};
            SavePreferences();
        }
        if(recovery)Options=Options with{Monitor="",ReduceMotion=true,Hidden=false,Fullscreen="Show",Offset=0,Inset=8};
        Materials=new Materials(this);
        SafeMode=recovery;
        Surface=new Island(this);
        MainWindow=Surface;
        if(!Probe)
        {
            menu=new Forms.ContextMenuStrip();
            menu.Items.Add("OpenNotch settings",null,(_,_)=>OpenSettings());
            var toggle=menu.Items.Add("Hide island",null,(_,_)=>Apply(Options with{Hidden=!Options.Hidden}));
            var strip=menu.Items.Add("Always show player",null,(_,_)=>Apply(Options with{Compact=!Options.Compact}));
            menu.Opening+=(_,_)=>{ toggle.Text=Options.Hidden?"Show island":"Hide island"; strip.Text=Options.Compact?"Automatic clock":"Always show player"; Surface.MenuOpen=true; };
            menu.Closed+=(_,_)=>Surface.MenuOpen=false;
            var bar=menu.Items.Add("Show companion bar",null,(_,_)=>Apply(Options with{BarEnabled=!Options.BarEnabled}));
            var stopGlass=menu.Items.Add("Stop live Glass",null,(_,_)=>Materials.Stop());
            var focusBar=menu.Items.Add("Focus companion bar",null,(_,_)=>Dispatcher.InvokeAsync(Bars.FocusBar));
            menu.Opening+=(_,_)=>{
                bar.Text=Options.BarEnabled?"Disable companion bar":"Enable companion bar";
                stopGlass.Visible=Materials.Authorized;
                focusBar.Enabled=Options.BarEnabled&&!SafeMode;
                bar.Enabled=!SafeMode;
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Quit OpenNotch",null,(_,_)=>Shutdown());
            icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??SystemIcons.Application;
            tray=new Forms.NotifyIcon{Text="OpenNotch",Icon=icon,ContextMenuStrip=menu,Visible=true};
            tray.MouseClick+=(_,a)=>{if(a.Button==Forms.MouseButtons.Left) OpenSettings();};
            signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\OpenNotch.Show");
            wait=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>Dispatcher.InvokeAsync(OpenSettings),null,-1,false);
        }
#if SMOKE
        Process? bg=null;
        var fg=Desktop.GetForegroundWindow();
        if(Probe){
            bg=Process.Start(Environment.ProcessPath!,"--background")!;
            bg.WaitForInputIdle(5000);
        }
#endif
        Surface.Start();StartServices(recovery);
#if SMOKE
        if(Probe) Smoke.Run(this,bg!,fg);
#endif
        if(recovery || e.Args.Contains("--settings")) OpenSettings();
        if(!Probe)Recovery.Ready();
    }

    internal void OpenSettings()
    {
        if(settings==null){
            settings=new Settings(this);
            settings.Closed+=(_,_)=>settings=null;
            settings.Show();
        }
        settings.WindowState=WindowState.Normal;
        settings.Activate();
        Desktop.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(settings).Handle);
    }
    internal void OpenTaskbarSettings()
    {
        OpenSettings();
        settings!.Search.Clear();
        settings.Tabs.SelectedItem=settings.TaskbarTab;
    }
    internal void SaveBar(BarPreview preview)
    {
        Options=Options with{Bar=preview.Valid()};
        if(!Probe)Bars.Update(this,locked,true);
        if(!Probe){saveDelay.Stop();saveDelay.Start();}
    }
    internal void Apply(Preferences next)
    {
        Options=next.Valid();
        if(!Options.BarEnabled || !Options.ReplaceTaskbar)Options=Options with{ReplaceTaskbar=false,TrialAccepted=false};
        if(!Probe){saveDelay.Stop();saveDelay.Start();}
        Surface.Refresh();Evaluate();Materials.Refresh();
        Changed?.Invoke();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        if(saveDelay.IsEnabled)SavePreferences();
        wait?.Unregister(null);signal?.Dispose();
        Materials?.Suspend(true);
        Bars.Clear();StopServices();Surface?.Stop();
        tray?.Dispose();menu?.Dispose();icon?.Dispose();
        base.OnExit(e);
    }
}
