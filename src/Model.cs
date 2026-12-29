using System;
using System.IO;
using System.Text.Json;

namespace OpenNotch;

public record Preferences(string Monitor = "", int Offset = 0, int Inset = 8,
    bool Hover = true, bool ReduceMotion = false, bool Hidden = false,
    string Theme = "Mint", bool Compact = false,string Fullscreen="Hide",int Schema=2)
{
    public Preferences Valid() => this with {
        Fullscreen=Fullscreen is "Show" or "Slim"?Fullscreen:"Hide", Schema=2, Monitor = Monitor ?? "", Offset = Math.Clamp(Offset,-8192,8192),
        Inset = Math.Clamp(Inset,0,120),
        Theme = Theme is "Iris" or "Amber" or "Contrast" ? Theme : "Mint"
    };
    public static Preferences Load(Preferences fallback)=>Store.Load("preferences.json",fallback).Valid();
    public void Save()=>Store.Write("preferences.json",Valid());
}
public readonly record struct Box(int X,int Y,int Width,int Height,int Radius)
{
    public static Box Place(int left,int top,int width,int height,double dpi,double w,double h,double radius,Preferences p)
    {
        int Px(double x) => (int)Math.Round(x*dpi,MidpointRounding.AwayFromZero);
        int a=Math.Clamp(Px(w),1,width), b=Math.Clamp(Px(h),1,height);
        return new(left+Math.Clamp((width-a)/2+Px(p.Offset),0,width-a),
            top+Math.Clamp(Px(p.Inset),0,height-b),a,b,Math.Clamp(Px(radius),0,Math.Min(a,b)/2));
    }
}
public readonly record struct Frame(double W,double H,double R)
{
    public static readonly Frame Idle = new(156,34,17), Strip = new(244,40,20), Full = new(384,220,26);
    public Frame Toward(Frame to,double progress)
    {
        double u=1-Math.Pow(1-Math.Clamp(progress,0,1),3);
        return new(W+(to.W-W)*u,H+(to.H-H)*u,R+(to.R-R)*u);
    }
}

