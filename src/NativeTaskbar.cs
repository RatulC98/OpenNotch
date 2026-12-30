using System.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;
using Rect=System.Drawing.Rectangle;

namespace OpenNotch;

// Only touch Explorer's own taskbars. Keep the work-area reservation and the
// user's auto-hide setting intact. A separate process restores on pipe EOF.
internal sealed class NativeTaskbar
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern nint FindWindowExW(nint parent,nint after,string name,string? title);
    [DllImport("user32.dll")] static extern nint GetShellWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd,int command);

    internal static IEnumerable<nint> Windows()
    {
        GetWindowThreadProcessId(GetShellWindow(),out uint shell);
        if(shell==0)yield break;
        foreach(string name in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
            nint h=0;
            while((h=FindWindowExW(0,h,name,null))!=0){
                GetWindowThreadProcessId(h,out uint owner);
                if(owner==shell)yield return h;
            }
        }
    }

    // The journal contains only windows that were visible before the trial.
    // A handle alone can be recycled after an Explorer restart.
    [StructLayout(LayoutKind.Sequential)]
    struct AppBarData
    {
        public int Size;
        public nint Window;
        public uint Message,Edge;
        public Desktop.Rect Bounds;
        public nint Param;
    }
    [DllImport("shell32.dll")] static extern nuint SHAppBarMessage(uint message,ref AppBarData data);
    static bool AutoHide()
    {
        var data=new AppBarData{Size=Marshal.SizeOf<AppBarData>()};
        return (SHAppBarMessage(4,ref data)&1)!=0; // ABM_GETSTATE, ABS_AUTOHIDE
    }
    record Lease(int Pid,long Started,long[] Handles,bool AutoHide);
#if SMOKE
    const string Channel=@"Local\OpenNotch.TestRestore";
    static readonly string Root=Path.Combine(Path.GetTempPath(),"OpenNotch-replacement-test");
#else
    const string Channel=@"Local\OpenNotch.Restore";
    static readonly string Root=Store.Root;
#endif
    static readonly string Journal=Path.Combine(Root,$"taskbar-{Process.GetCurrentProcess().SessionId}.json");
    static Lease Snapshot(IEnumerable<nint> handles)
    {
        GetWindowThreadProcessId(GetShellWindow(),out uint pid);
        using var explorer=Process.GetProcessById((int)pid);
        return new((int)pid,explorer.StartTime.ToUniversalTime().Ticks,handles.Select(h=>h.ToInt64()).ToArray(),AutoHide());
    }
    static HashSet<nint> Matching(Lease lease)
    {
        var current=Windows().ToHashSet();
        if(current.Count==0)return [];
        var shell=Snapshot(current);
        if(shell.Pid!=lease.Pid || shell.Started!=lease.Started)return [];
        current.IntersectWith(lease.Handles.Select(v=>(nint)v));
        return current;
    }
    static bool Restore(Lease lease)
    {
        var windows=Matching(lease);
        foreach(var h in windows)ShowWindowAsync(h,8);
        return SpinWait.SpinUntil(()=>windows.All(Desktop.IsWindowVisible),1200);
    }
    static Lease Read()=>System.Text.Json.JsonSerializer.Deserialize<Lease>(File.ReadAllText(Journal))
        ??throw new IOException();
    internal static bool Recover()
    {
        if(!File.Exists(Journal))return false;
        try{
            if(Restore(Read()))File.Delete(Journal);
        }catch(Exception){/* Leave the marker in place and block further replacement. */}
        return true;
    }
    internal static int RequestRestore()
    {
        if(EventWaitHandle.TryOpenExisting(Channel,out var stop)){
            using(stop)stop.Set();
        }
        try{
            if(File.Exists(Journal) && !Restore(Read()))return 1;
            return 0;
        }catch(Exception){return 1;}
    }

    // Independent deadline and heartbeat. The UI cannot extend the trial
    // simply by freezing. The guard never hides a window outside the lease.
    internal static int Guard()
    {
        Lease? lease=null;
        try{
            using var stop=EventWaitHandle.OpenExisting(Channel);
            lease=Read();
            var windows=Matching(lease);
            if(windows.Count!=lease.Handles.Length || !windows.All(Desktop.IsWindowVisible)
                || stop.WaitOne(0))return 2;
            foreach(var h in windows)if(!ShowWindowAsync(h,0))return 3;
            long deadline=Environment.TickCount64+20000;
            long heartbeat=Environment.TickCount64+5000;
            var input=System.Threading.Tasks.Task.Run(Console.ReadLine);
            while(!stop.WaitOne(100)){
                long now=Environment.TickCount64;
                if(now>=deadline || now>=heartbeat)break;
                if(!input.IsCompleted)continue;
                var line=input.GetAwaiter().GetResult();
                if(line==null)break;
                if(line=="keep")deadline=long.MaxValue;
                heartbeat=now+5000;
                input=System.Threading.Tasks.Task.Run(Console.ReadLine);
            }
            return 0;
        }catch(Exception){return 1;}
        finally{if(lease!=null)try{Restore(lease);}catch(Exception){}}
    }

    Process? guard;
    EventWaitHandle? cancel;
    Lease? lease;
    HashSet<nint> owned=new();
    long started,lastPulse;
    bool wasTrial;
    internal bool Failed {get;private set;}
    internal bool Ready=>guard is {HasExited:false} && owned.Count>0 &&
        owned.All(h=>!Desktop.IsWindowVisible(h)) && cancel?.WaitOne(0)==false;

#if SMOKE
    internal void TerminateTestGuard()
    {
        guard!.Kill();guard.WaitForExit(2000);
    }
#endif
    internal void Stop()
    {
        try{
            cancel?.Set();
            if(guard!=null){
                guard.StandardInput.Close();
                guard.WaitForExit(1600);
            }
        }catch(Exception){}
        finally{
            guard?.Dispose();guard=null;
            cancel?.Dispose();cancel=null;
            if(lease!=null)Recover();
            lease=null;owned.Clear();
        }
    }

    internal void Update(Screen[] screens,bool trial=false)
    {
        Failed=false;
        try{
            var targets=Windows().Where(h=>screens.Any(s=>s.DeviceName==Screen.FromHandle(h).DeviceName)).ToHashSet();
            long now=Environment.TickCount64;
            if(guard==null){
                if(targets.Count==0 || !targets.All(Desktop.IsWindowVisible) || File.Exists(Journal))
                    throw new IOException();
                cancel=new EventWaitHandle(false,EventResetMode.ManualReset,Channel,out bool first);
                if(!first){cancel.Dispose();cancel=null;throw new IOException();}
                Directory.CreateDirectory(Root);
                var snapshot=Snapshot(targets);
                using(var stream=new FileStream(Journal,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    System.Text.Json.JsonSerializer.Serialize(stream,snapshot);
                    stream.Flush(true);
                }
                lease=snapshot;
                owned=targets;started=now;lastPulse=0;
                guard=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--taskbar-guard"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
                })??throw new IOException();
            }
            if(guard.HasExited || lease!.AutoHide!=AutoHide() || cancel!.WaitOne(0) || !targets.SetEquals(owned)
                || now-started>2500 && !Ready)throw new IOException();
            if(now-lastPulse>=750 || lastPulse==0 || wasTrial!=trial){
                wasTrial=trial;
                guard.StandardInput.WriteLine(trial?"trial":"keep");
                lastPulse=now;
            }
        }catch(Exception){
            Stop();Failed=true;
        }
    }
    internal Rect Area(Screen screen)
    {
        var area=screen.WorkingArea;
        foreach(var h in owned){
            if(Desktop.IsWindowVisible(h)||Screen.FromHandle(h).DeviceName!=screen.DeviceName ||
                !Desktop.GetWindowRect(h,out var r))continue;
            var strip=Rect.Intersect(screen.Bounds,Rect.FromLTRB(r.L,r.T,r.R,r.B));
            if(strip.Width>0 && strip.Height>0)area=Rect.Union(area,strip);
        }
        return area;
    }
}
