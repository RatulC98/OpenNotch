// Independent Windows .NET Framework console tool. No app content or network access.
using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;

class Soak
{
    [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr process, uint kind);
    static int Main(string[] args)
    {
        if(args.Length!=4)return 2;
        int duration=int.Parse(args[2]),interval=int.Parse(args[3]);
        if(duration<1 || duration>28800 || interval<1)return 2;
        using(var p=Process.GetProcessById(int.Parse(args[0])))
        {
            if(p.ProcessName!="OpenNotch" || p.MainModule.FileVersionInfo.ProductVersion!="0.10.0")return 3;
            using(var log=new StreamWriter(new FileStream(args[1],FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false)))
            {
                log.AutoFlush=true;
                log.WriteLine("Utc,Seconds,WorkingMiB,PrivateMiB,Handles,GDI,USER,CpuSeconds,State");
                var clock=Stopwatch.StartNew();
                while(true)
                {
                    p.Refresh();
                    bool done=clock.Elapsed.TotalSeconds>=duration;
                    if(p.HasExited)
                    {
                        log.WriteLine("{0:O},{1},,,,,,,AppExited",DateTime.UtcNow,(int)clock.Elapsed.TotalSeconds);
                        return 4;
                    }
                    log.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "{0:O},{1},{2:F2},{3:F2},{4},{5},{6},{7:F3},{8}",
                        DateTime.UtcNow,(int)clock.Elapsed.TotalSeconds,p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0,
                        p.HandleCount,GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),p.TotalProcessorTime.TotalSeconds,
                        done?"Complete":"Sampling"));
                    if(done)break;
                    var wait=Math.Min(interval*1000L,Math.Max(1,duration*1000L-clock.ElapsedMilliseconds));
                    p.WaitForExit((int)wait);
                }
            }
        }
        return 0;
    }
}
