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

    Process? guard;
    HashSet<nint> owned=new();
    long retry;
    internal bool Failed {get;private set;}

    static void Restore(HashSet<nint> handles)
    {
        foreach(var h in Windows())
            if(handles.Contains(h))ShowWindowAsync(h,8); // SW_SHOWNA
    }

    internal static int Guard()
    {
        var hidden=new HashSet<nint>();
        try{
            while(Console.ReadLine() is string line){
                var requested=line.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(nint.Parse).ToHashSet();
                var current=Windows().ToHashSet();
                foreach(var h in hidden.Except(requested).ToArray()){
                    if(current.Contains(h))ShowWindowAsync(h,8);
                    hidden.Remove(h);
                }
                foreach(var h in requested.Intersect(current))
                    if(Desktop.IsWindowVisible(h) && ShowWindowAsync(h,0))hidden.Add(h);
            }
        }catch(IOException){return 1;}
        finally{Restore(hidden);}
        return 0;
    }

    internal void Stop()
    {
        if(guard!=null){
            try{
                guard.StandardInput.Close();
                guard.WaitForExit(1000);
            }catch(IOException){}
            guard.Dispose();guard=null;
        }
        if(owned.Count>0)Restore(owned);
        owned.Clear();Failed=false;retry=0;
    }

    internal void Update(Screen[] screens)
    {
        if(Environment.TickCount64<retry)return;
        try{
            if(guard?.HasExited==true)throw new IOException();
            var targets=Windows().Where(h=>screens.Any(s=>s.DeviceName==Screen.FromHandle(h).DeviceName)
                && (owned.Contains(h)||Desktop.IsWindowVisible(h))).ToHashSet();
            if(targets.Count==0){Stop();Failed=true;return;}
            if(guard==null){
                guard=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--taskbar-guard"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
                })??throw new IOException();
            }
            if(!targets.SetEquals(owned)||targets.Any(Desktop.IsWindowVisible)){
                guard.StandardInput.WriteLine(string.Join(",",targets));
                guard.StandardInput.Flush();
                owned=targets;
            }
            Failed=false;
        }catch(Exception e) when(e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception){
            Stop();Failed=true;retry=Environment.TickCount64+10000;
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
