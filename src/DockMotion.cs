using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace OpenNotch;

internal partial class CompanionBar
{
    MotionClock dockClock=null!;
    double pointer,gain,targetGain,spread,targetSpread;
    long lastStep;
    internal bool DockMoving=>dockClock.IsEnabled;
    bool CanZoom=>config.Dock && Motion.Enabled(app.Options) && !blocked && IsVisible;
    void InitDock()
    {
        dockClock=new MotionClock(app);
        dockClock.Tick+=(_,_)=>StepDock();
        MouseMove+=(_,e)=>{
            if(!CanZoom || menu!=null || IsMouseCaptureWithin || e.LeftButton==MouseButtonState.Pressed)return;
            var screen=PointToScreen(e.GetPosition(this));
            var area=layout.Area;
            AimDock((layout.Side?screen.Y-area.Top-area.Height*.5:screen.X-area.Left-area.Width*.5)/layout.Dpi);
        };
        MouseLeave+=(_,_)=>{if(menu==null && chooser==null)RelaxDock();};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)ResetDock();};
        Closed+=(_,_)=>dockClock.Stop();
    }
    double Free=>Math.Max(0,(layout.Side?layout.Area.Height:layout.Area.Width)/layout.Dpi-Row.Children.Count*44-34);
    internal void AimDock(double position)
    {
        if(!CanZoom)return;
        pointer=position;
        targetGain=Math.Min(config.Magnification/100d-1,Free/112);
        AnimateDock();
    }
    void RelaxDock(){targetGain=0;AnimateDock();}
    void Spread(bool open)
    {
        targetSpread=open && Motion.Enabled(app.Options)?Math.Min(84,Math.Max(0,Free-gain*112)):0;
        if(!open && !IsMouseOver)targetGain=0;
        AnimateDock();
    }
    void AnimateDock()
    {
        if(!IsVisible||disposed||blocked)return;
        if(!Motion.Enabled(app.Options)){ResetDock();return;}
        if(!dockClock.IsEnabled)lastStep=Stopwatch.GetTimestamp();
        if(gain!=targetGain||spread!=targetSpread)dockClock.Start();
        else if(gain>0)ApplyDock();
    }
    void StepDock()
    {
        var now=Stopwatch.GetTimestamp();
        double elapsed=Stopwatch.GetElapsedTime(lastStep,now).TotalMilliseconds;
        lastStep=now;
        if(!Motion.Enabled(app.Options)||!IsVisible){ResetDock();return;}
        double amount=1-Math.Exp(-elapsed/Motion.Duration(app.Options,42));
        gain+=(targetGain-gain)*amount;
        spread+=(targetSpread-spread)*amount;
        if(Math.Abs(targetGain-gain)<.004)gain=targetGain;
        if(Math.Abs(targetSpread-spread)<.25)spread=targetSpread;
        ApplyDock();
        if(gain==targetGain && spread==targetSpread)dockClock.Stop();
    }
    void ResetDock()
    {
        dockClock.Stop();
        bool changed=gain!=0 || spread!=0;
        gain=spread=targetGain=targetSpread=0;
        if(changed && !disposed)ApplyDock();
    }
    internal void ApplyDock()
    {
        int n=Row.Children.Count;
        double spacing=44+spread/Math.Max(1,n-1);
        for(int i=0;i<n;i++){
            double index=i-(n-1)*.5;
            double a=Motion.Warp(index*spacing-22,pointer,gain);
            double b=Motion.Warp(index*spacing+22,pointer,gain);
            double move=(a+b)*.5-index*44, size=(b-a)/44;
            var child=Row.Children[i];
            child.RenderTransformOrigin=new Point(.5,.5);
            child.RenderTransform=new MatrixTransform(size,0,0,size,layout.Side?0:move,layout.Side?move:0);
        }
        Place();
    }
}
