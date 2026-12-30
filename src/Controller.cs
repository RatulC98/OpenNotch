using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.IO;

namespace OpenNotch;

internal sealed partial class App
{
    internal Media? Player;
    internal Audio? Sound;
    static readonly SongInfo Empty=new();
    internal SongInfo Song=>Preview??Player?.Song??Empty;
    internal SongInfo? Preview {get;set;}
    internal Activity State=new();
    internal Focus Timer=new();
    internal DateTimeOffset Now=>DateTimeOffset.UtcNow;
    internal int Seconds=>Timer.Left(Now);
    internal bool Slim=>fullscreen && Options.Fullscreen=="Slim";
    internal string Battery="AC power";
    internal event Action? Pulse;
    readonly DispatcherTimer heartbeat=new(){Interval=TimeSpan.FromMilliseconds(400)};
    readonly DispatcherTimer expiry=new();
    bool locked,fullscreen,exiting,low;
    bool? ac;
    int previousSeconds=-1;
    long lastPower;
    [DllImport("user32.dll")] static extern nint GetShellWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(nint h,System.Text.StringBuilder name,int capacity);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);

    internal void Notify()=>Changed?.Invoke();
    internal void Send(Signal kind,string message="")
    {
        var next=State.Reduce(kind,Environment.TickCount64,message);
        if(State==next)return;
        if(next.Flash!=State.Flash && !Probe){
            expiry.Stop();
            if(next.Flash is {} flash){
                expiry.Interval=TimeSpan.FromMilliseconds(Math.Max(1,flash.Until-Environment.TickCount64));
                expiry.Start();
            }
        }
        State=next;
        Notify();
    }
    internal void StartServices(bool recovery)
    {
        if(Probe)return;
        SafeMode=recovery;
        saveDelay.Tick+=(_,_)=>SavePreferences();
        Timer=Store.Load("timer.json",new Focus());
        if(Timer.Minutes is <1 or >120 ||Timer.Paused is <0 or >7200)Timer=new();
        SystemEvents.SessionSwitch+=Session;
        SystemEvents.PowerModeChanged+=Power;
        DispatcherUnhandledException+=Graphics;
        if(!SafeMode){Sound=new(this);Sound.Start();}
        expiry.Tick+=(_,_)=>{expiry.Stop();Send(Signal.Pulse);};
        heartbeat.Tick+=TickServices;
        Evaluate();CheckPower();TickServices(null,EventArgs.Empty);
        heartbeat.Start();
    }
    void Graphics(object sender,DispatcherUnhandledExceptionEventArgs args)
    {
        if(State.Software || args.Exception is not COMException error ||
            (uint)error.HResult is not (0x887A0005 or 0x887A0006 or 0x887A0007 or 0x88980406))return;
        System.Windows.Media.RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        Send(Signal.GraphicsError);
        Materials.Stop("Graphics device lost");
        Surface.InvalidateVisual();args.Handled=true;
    }
    void Session(object sender,SessionSwitchEventArgs args)
    {
        Dispatcher.InvokeAsync(()=>{
            if(exiting)return;
            if(args.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.RemoteDisconnect or SessionSwitchReason.ConsoleDisconnect)locked=true;
            if(args.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.RemoteConnect or SessionSwitchReason.ConsoleConnect)locked=false;
            if(locked && Options.ReplaceTaskbar && !Options.TrialAccepted)RestoreTaskbar();
            Materials.Suspend(locked);
            Evaluate();Surface.Refresh();
        });
    }
    void Power(object sender,PowerModeChangedEventArgs args)=>Dispatcher.InvokeAsync(()=>{
        if(exiting)return;
        Materials.Suspend(args.Mode==PowerModes.Suspend || locked);
        if(args.Mode==PowerModes.Resume){Sound?.Bind();Player?.Refresh(true,true);Surface.Refresh();}
        TickServices(null,EventArgs.Empty);CheckPower();
    });
    void CheckPower()
    {
        lastPower=Environment.TickCount64;
        var p=Forms.SystemInformation.PowerStatus;
        if(p.PowerLineStatus==Forms.PowerLineStatus.Unknown)return;
        bool online=p.PowerLineStatus==Forms.PowerLineStatus.Online;
        int percent=(int)Math.Round(p.BatteryLifePercent*100);
        bool hasBattery=p.BatteryChargeStatus!=Forms.BatteryChargeStatus.Unknown &&
            !p.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery) && percent is >=0 and <=100;
        string label=hasBattery?$"{(online?"Plugged in":"Battery")}  {percent}%":"AC power";
        bool warn=hasBattery && !online && percent<=20;
        if(ac!=null && (online!=ac || warn&&!low))Send(Signal.Power,warn?$"Low battery  {percent}%":label);
        ac=online;low=warn;
        if(label!=Battery){Battery=label;Notify();}
    }
    internal static bool Covers(System.Drawing.Rectangle b,int left,int top,int right,int bottom) =>
        left<=b.Left+1 && top<=b.Top+1 && right>=b.Right-1 && bottom>=b.Bottom-1;
    internal bool IsFullscreen(string display)
    {
        var h=Desktop.GetForegroundWindow();
        if(h==0||h==Surface.Handle||h==GetShellWindow()||IsIconic(h)||!Desktop.GetWindowRect(h,out var r))return false;
        var monitor=Forms.Screen.FromHandle(h);
        if(monitor.DeviceName!=display)return false;
        var b=monitor.Bounds;
        if(!Covers(b,r.L,r.T,r.R,r.B))return false;
        if((Desktop.GetWindowLongW(h,-16)&0x01C00000)==0x01C00000)return false;
        var cls=new System.Text.StringBuilder(128);GetClassNameW(h,cls,128);
        return cls.ToString() is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }
    internal void Evaluate()
    {
        if(Probe||exiting)return;
        bool wasSlim=Slim;
        fullscreen=IsFullscreen(Surface.Display);
        Bars.Update(this,locked);
        bool hide=Activity.Suppress(locked,Options.Hidden,fullscreen,Options.Fullscreen);
        if(hide && !State.Hidden){
            Player?.Dispose();Player=null;
            Send(Signal.Hide);Surface.Refresh();
        }else if(!hide && (State.Hidden || Player==null&&!SafeMode)){
            Send(Signal.Show);Surface.Refresh();
            if(!SafeMode){Player=new(this);Player.Start();Notify();}
        }else if(wasSlim!=Slim)Surface.Refresh();
    }
    void TickServices(object? sender,EventArgs args)
    {
        Evaluate();
        if(Environment.TickCount64-lastPower>=30000)CheckPower();
        Send(Signal.Pulse);
        if(Timer.Until!=null && Seconds==0){
            Timer=new(Timer.Minutes);SaveTimer();Send(Signal.Timer);Notify();
        }
        int left=Seconds;
        if(left!=previousSeconds || Song.Playing && (Surface.Expanded||settings!=null)){
            previousSeconds=left;Pulse?.Invoke();
        }
    }
    void SaveTimer()
    {
        if(Probe)return;
        try{Store.Write("timer.json",Timer);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){Send(Signal.Problem,"Timer could not be saved");}
    }
    internal void FocusAction(int? reset=null)
    {
        Send(Signal.Dismiss);
        Timer=reset.HasValue?new Focus(Math.Clamp(reset.Value,1,120)):Timer.Toggle(Now);
        SaveTimer();Notify();
    }
    void StopServices()
    {
        exiting=true;heartbeat.Stop();expiry.Stop();
        if(Probe)return;
        SystemEvents.SessionSwitch-=Session;SystemEvents.PowerModeChanged-=Power;
        Player?.Dispose();Sound?.Dispose();
    }
}
