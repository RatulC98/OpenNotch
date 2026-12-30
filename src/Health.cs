using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace OpenNotch;

// No command lines, window titles, device IDs or exception messages in these files.
internal static class Recovery
{
    static string Marker=>Path.Combine(Store.Root,"startup.pending");
    internal static bool Begin()
    {
        bool failed=File.Exists(Marker);
        Mark();
        AppDomain.CurrentDomain.UnhandledException+=(_,_)=>Mark();
        return failed;
    }
    static void Mark()
    {
        try{Directory.CreateDirectory(Store.Root);File.WriteAllText(Marker,"1");}
        catch(Exception e) when(e is UnauthorizedAccessException or IOException){}
    }
    internal static void Ready()
    {
        try{File.Delete(Marker);}catch(Exception e) when(e is UnauthorizedAccessException or IOException){}
    }
}

internal static class Login
{
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name="OpenNotch";
    static string Command=>$"\"{Environment.ProcessPath}\" --startup";
    [DllImport("kernel32.dll")] static extern int GetCurrentPackageFullName(ref int length,IntPtr buffer);
    internal static bool Packaged{get{int length=0;return GetCurrentPackageFullName(ref length,0)==122;}}
    internal static async Task<(bool On,bool Editable,string Hint)> Status(bool? enable=null)
    {
        try{
            if(Packaged){
                var task=await StartupTask.GetAsync("OpenNotchLogin");
                if(enable==true && task.State==StartupTaskState.Disabled)await task.RequestEnableAsync();
                if(enable==false && task.State==StartupTaskState.Enabled)task.Disable();
                bool on=task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
                bool editable=task.State is StartupTaskState.Disabled or StartupTaskState.Enabled;
                return (on,editable,editable?"Windows startup task":"Managed by Windows. Check Startup apps.");
            }
            using var key=Registry.CurrentUser.OpenSubKey(Key,enable.HasValue);
            if(key==null)return(false,false,"Startup folder unavailable");
            var prior=key.GetValue(Name);
            if(prior!=null && !string.Equals(prior as string,Command,StringComparison.OrdinalIgnoreCase))
                return(false,false,"Another installation owns this startup entry.");
            if(enable==true)key.SetValue(Name,Command,RegistryValueKind.String);
            if(enable==false && prior!=null)key.DeleteValue(Name,false);
            return (key.GetValue(Name)!=null,true,"Portable copy · keep this folder in place");
        }
        catch(Exception){return(false,false,"Startup permission unavailable");}
    }
}

internal sealed partial class App
{
    readonly DispatcherTimer saveDelay=new(){Interval=TimeSpan.FromMilliseconds(350)};
    bool storageError;
    internal bool SafeMode {get;private set;}
    internal void SavePreferences()
    {
        saveDelay.Stop();
        if(Probe)return;
        try{(Options.TrialAccepted?Options:Options with{ReplaceTaskbar=false}).Save();storageError=false;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){
            if(!storageError)tray?.ShowBalloonTip(4000,"OpenNotch","Preferences could not be saved.",System.Windows.Forms.ToolTipIcon.Warning);
            storageError=true;
        }
    }
    internal string Health()
    {
        using var p=Process.GetCurrentProcess();
        string media=SafeMode?"recovery mode":State.Hidden?"suspended":Player?.Access??"starting";
        string audio=Sound?.Ready==true?"connected":"unavailable";
        string storage=storageError?"write failed":Store.Recovered?"loaded backup":"normal";
        return $"OpenNotch 0.10.0  ·  {(Login.Packaged?"MSIX":"Portable")}  ·  x64\n"+
            $"Media: {media}   /   Audio: {audio}\n"+
            $"Preferences: {storage}   /   Shortcut: {(Surface.Shortcut?"ready":"unavailable")}\n"+
            $"Working set: {p.WorkingSet64/1048576d:0.0} MiB   /   Private: {p.PrivateMemorySize64/1048576d:0.0} MiB\n"+
            $"Handles: {p.HandleCount}   /   Managed: {GC.GetTotalMemory(false)/1048576d:0.0} MiB";
    }
    internal void Reconnect()
    {
        if(Probe||exiting)return;
        SafeMode=false;Player?.Dispose();Player=null;
        Sound?.Dispose();Sound=new(this);Sound.Start();
        Evaluate();Materials.Refresh();Notify();
    }
}
