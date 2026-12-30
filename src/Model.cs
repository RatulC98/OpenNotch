using System;
using System.Linq;

namespace OpenNotch;

public record Preferences(string Monitor = "", int Offset = 0, int Inset = 8,
    bool Hover = true, bool ReduceMotion = false, bool Hidden = false,
    string Theme = "Mint", bool Compact = false,string Fullscreen="Hide",int Schema=6,
    bool Attached=false, int Scale=100, int OpenScale=100, int Corners=100,
    bool Tabular=true, bool Shallow=false, bool Tinted=false, bool Wave=false, BarPreview? Bar=null,
    bool BarEnabled=false, string[]? Pins=null, string Material="Solid",int Blur=50,
    string MotionSpeed="Normal",string Pacing="Balanced",int Dwell=180,bool LiquidOpening=true, bool ReplaceTaskbar=false, bool TrialAccepted=false)
{
    public Preferences Valid() => this with {
        Fullscreen=Fullscreen is "Show" or "Slim"?Fullscreen:"Hide", Schema=6,
        Material=Material is "Acrylic" or "Glass"?Material:"Solid", Blur=Math.Clamp(Blur,0,100),
        MotionSpeed=MotionSpeed is "Quick" or "Relaxed"?MotionSpeed:"Normal",
        Pacing=Pacing is "Fluid" or "Power saver"?Pacing:"Balanced", Dwell=Dwell==150?150:180,
        Pins=Pins is {Length:>0}?Pins.Where(BarTasks.CanPin).Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray():null,
        Scale=Math.Clamp(Scale,80,150), OpenScale=Math.Clamp(OpenScale,85,135),
        Corners=Math.Clamp(Corners,25,125), Bar=Bar?.Valid(), Monitor = Monitor ?? "", Offset = Math.Clamp(Offset,-8192,8192),
        Inset = Math.Clamp(Inset,0,120),
        Theme = Theme is "Iris" or "Amber" or "Contrast" ? Theme : "Mint"
    };
    public static Preferences Load(Preferences fallback)
    {
        var p=Store.Load("preferences.json",fallback).Valid();
        return p with{ReplaceTaskbar=p.BarEnabled && p.ReplaceTaskbar && p.TrialAccepted};
    }
    public void Save()=>Store.Write("preferences.json",Valid());
}
public readonly record struct Box(int X,int Y,int Width,int Height,int Radius)
{
    public static Box Place(int left,int top,int width,int height,double dpi,double w,double h,double radius,Preferences p)
    {
        int Px(double x) => (int)Math.Round(x*dpi,MidpointRounding.AwayFromZero);
        int a=Math.Clamp(Px(w),1,width), b=Math.Clamp(Px(h),1,height);
        return new(left+Math.Clamp((width-a)/2+Px(p.Offset),0,width-a),
            top+Math.Clamp(Px(p.Attached?0:p.Inset),0,height-b),a,b,Math.Clamp(Px(radius),0,Math.Min(a,b)/2));
    }
}
public readonly record struct Frame(double W,double H,double R)
{
    public static readonly Frame Idle = new(156,34,17), Strip = new(244,40,20), Full = new(384,220,26);
    public static readonly Frame Low = new(410,174,25);
    public Frame Toward(Frame to,double progress)
    {
        double u=1-Math.Pow(1-Math.Clamp(progress,0,1),3);
        return new(W+(to.W-W)*u,H+(to.H-H)*u,R+(to.R-R)*u);
    }
}



public record BarPreview(string Edge="Bottom", bool Floating=false, bool AllScreens=false,
    bool AutoHide=false, bool Minimal=false, bool Music=true, bool Clock=true,
    bool Thumbnails=true, bool Dock=false, int Magnification=140,
    string Scope="Own screen", bool HideMax=false, bool HideFull=true, string Speed="Normal",
    bool Timer=true, bool Battery=true, bool Sound=true, bool Network=true, bool Notices=true)
{
    public BarPreview Valid()=>this with {
        Scope=Scope is "All apps" or "As Windows"?Scope:"Own screen",
        Speed=Speed is "Slow" or "Fast" or "Instant"?Speed:"Normal",
        Edge=Edge is "Left" or "Right"?Edge:"Bottom", Magnification=Math.Clamp(Magnification,110,175)
    };
}
