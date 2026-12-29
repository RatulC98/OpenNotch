using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Screen=System.Windows.Forms.Screen;

namespace OpenNotch;

internal record TaskEntry(nint Handle,uint Pid,string Key,string Title,string Display);
internal record TaskGroup(string Key,bool Pinned,TaskEntry[] Windows)
{
    internal string Name=>Path.GetFileNameWithoutExtension(Key);
    internal string Label=>Windows.Length==1?Windows[0].Title:Windows.Length==0?Name:$"{Name} ({Windows.Length})";
}
internal static class BarTasks
{
    delegate bool Visitor(nint h,nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor callback,nint data);
    [DllImport("user32.dll")] static extern nint GetWindow(nint h,int command);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetWindowTextW(nint h,StringBuilder text,int max);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetClassNameW(nint h,StringBuilder name,int max);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] internal static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint h,int command);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint h,uint message,nint w,nint l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int attr,out int value,int size);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern bool QueryFullProcessImageNameW(nint process,int flags,StringBuilder text,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    internal static bool CanPin(string? path)=>path is {Length:>3 and <512} && char.IsAsciiLetter(path[0]) &&
        path[1]==':' && path[2]=='\\' && path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) &&
        !path.Contains('"') && !path.Contains('\0') && !path.Contains(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)
        && !Path.GetFileName(path).Equals("ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase);
    static string ImagePath(uint pid,string cls)
    {
        var p=OpenProcess(0x1000,false,pid);
        if(p!=0){
            try{
                int length=1024;
                var name=new StringBuilder(length);
                if(QueryFullProcessImageNameW(p,0,name,ref length))return name.ToString();
            }finally{CloseHandle(p);}
        }
        return $"{cls} ({pid})";
    }
    internal static TaskEntry[] List()
    {
        var items=new List<TaskEntry>();
        var names=new Dictionary<uint,string>();
        var text=new StringBuilder(512);
        EnumWindows((h,_)=>{
            if(!Desktop.IsWindowVisible(h))return true;
            int style=Desktop.GetWindowLongW(h,-20);
            if((style&0x08000080)!=0 || ((style&0x40000)==0 && GetWindow(h,4)!=0))return true;
            GetWindowThreadProcessId(h,out var pid);
            if(pid==0 || pid==Environment.ProcessId)return true;
            if(DwmGetWindowAttribute(h,14,out var cloaked,4)==0 && cloaked!=0)return true;
            GetClassNameW(h,text,text.Capacity);
            string cls=text.ToString();
            if(cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return true;
            if(GetWindowTextW(h,text,text.Capacity)==0)return true;
            if(!names.TryGetValue(pid,out var key))names[pid]=key=ImagePath(pid,cls);
            if(cls=="ApplicationFrameWindow")key=$"App {h}";
            items.Add(new(h,pid,key,text.ToString(),Screen.FromHandle(h).DeviceName));
            return true;
        },0);
        return items.OrderBy(i=>i.Handle.ToInt64()).ToArray();
    }
    internal static bool Alive(TaskEntry t)=>Desktop.IsWindowVisible(t.Handle) &&
        GetWindowThreadProcessId(t.Handle,out var pid)!=0 && pid==t.Pid;
    internal static bool Act(TaskEntry t,bool close=false)
    {
        if(!Alive(t))return false;
        if(close)return PostMessageW(t.Handle,0x10,0,0);
        if(IsIconic(t.Handle))ShowWindowAsync(t.Handle,9);
        return Desktop.SetForegroundWindow(t.Handle);
    }
    internal static bool All(string scope,bool primary)
    {
        if(scope!="As Windows")return scope=="All apps";
        try{
            const string path=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
            return Registry.GetValue(path,"MMTaskbarMode",null) switch{0=>true,1=>primary,2=>false,_=>false};
        }catch(Exception){return false;}
    }
    internal static TaskGroup[] Group(TaskEntry[] tasks,string[] pins,string display,bool all)
    {
        var cmp=StringComparer.OrdinalIgnoreCase;
        var rows=tasks.Where(w=>all||w.Display==display).ToLookup(w=>w.Key,cmp);
        return pins.Concat(rows.Select(g=>g.Key)).Distinct(cmp)
            .Select(k=>new TaskGroup(k,pins.Contains(k,cmp),rows[k].ToArray())).ToArray();
    }
    internal static ImageSource? Icon(string path)
    {
        if(!CanPin(path))return null;
        try{
            using var icon=System.Drawing.Icon.ExtractAssociatedIcon(path);
            if(icon==null)return null;
            var result=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(28,28));
            result.Freeze();return result;
        }catch(Exception){return null;}
    }
    internal static int Launch(string path)
    {
        if(!CanPin(path) || !File.Exists(path))throw new FileNotFoundException();
        var info=new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)!};
#if SMOKE
        if(string.Equals(path,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))info.ArgumentList.Add("--background");
#endif
        using var launched=Process.Start(info);
        return launched?.Id??0;
    }
    internal static void Settings(string page)
    {
        using var opened=Process.Start(new ProcessStartInfo("ms-settings:"+page){UseShellExecute=true});
    }
    // Only invoked from explicit Start and Notification Center button actions.
    internal static void ShellKey(bool notices)
    {
        foreach(int modifier in new[]{16,17,18,91,92})if(GetAsyncKeyState(modifier)<0)return;
        byte key=OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)?(byte)0x4E:(byte)0x41;
        keybd_event(0x5B,0,1,0);
        if(notices){keybd_event(key,0,0,0);keybd_event(key,0,2,0);}
        keybd_event(0x5B,0,3,0);
    }
}
