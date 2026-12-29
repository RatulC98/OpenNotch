using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace OpenNotch;

internal static class Motion
{
    internal static bool Enabled(Preferences p)=>!p.ReduceMotion && SystemParameters.ClientAreaAnimation;
    internal static int Duration(Preferences p,double ms)=>!Enabled(p)?0:
        (int)Math.Round(ms*(p.MotionSpeed switch{"Quick"=>2d/3,"Relaxed"=>1.35,_=>1}));
    internal static int Cap(string pacing,bool battery)=>pacing switch{
        "Power saver"=>30,"Balanced" when battery=>45,_=>0};
    internal static double Ease(double value)
    {
        double t=Math.Clamp(value,0,1);
        return t*t*(3-2*t);
    }

    // Integral of a cosine kernel. Each transformed interval keeps its original
    // side of the pointer, so growing an icon cannot push the pointer onto a neighbor.
    internal static double Warp(double x,double pointer,double gain)
    {
        const double radius=112;
        double d=Math.Clamp(x-pointer,-radius,radius);
        return x+gain*.5*(d+radius/Math.PI*Math.Sin(d*Math.PI/radius));
    }
}

// Subscribe only while moving. RenderingTime de-duplicates WPF layout passes.
// On battery a bounded timer lets the compositor sleep between updates.
internal sealed class MotionClock
{
    readonly App app;
    readonly DispatcherTimer limited=new(DispatcherPriority.Render);
    TimeSpan last=TimeSpan.MinValue;
    DispatcherOperation? pending;
    bool rendering;
    internal bool IsEnabled=>rendering||limited.IsEnabled;
    internal event EventHandler? Tick;
    internal MotionClock(App owner)
    {
        app=owner;
        limited.Tick+=(_,e)=>Tick?.Invoke(this,e);
    }
    internal void Start()
    {
        if(IsEnabled)return;
        int cap=Motion.Cap(app.Options.Pacing,Forms.SystemInformation.PowerStatus.PowerLineStatus==Forms.PowerLineStatus.Offline);
        if(cap>0){
            limited.Interval=TimeSpan.FromSeconds(1d/cap);limited.Start();
        }else{
            last=TimeSpan.MinValue;rendering=true;
            CompositionTarget.Rendering+=OnRender;
        }
    }
    void OnRender(object? sender,EventArgs e)
    {
        var time=((RenderingEventArgs)e).RenderingTime;
        if(time==last || pending!=null)return;
        last=time;
        // SetWindowPos inside a WPF rendering pass can replay an older HWND
        // size after layout. Commit once after this pass, before the next one.
        pending=app.Dispatcher.InvokeAsync(()=>{
            pending=null;
            if(rendering)Tick?.Invoke(this,EventArgs.Empty);
        },DispatcherPriority.Render);
    }
    internal void Stop()
    {
        limited.Stop();
        pending?.Abort();pending=null;
        if(rendering)CompositionTarget.Rendering-=OnRender;
        rendering=false;
    }
}
