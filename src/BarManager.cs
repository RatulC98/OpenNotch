using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using Screen=System.Windows.Forms.Screen;
using Rect=System.Drawing.Rectangle;

namespace OpenNotch;

internal enum BarState { Hidden, Revealing, Visible, Held, Hiding }

internal readonly record struct BarLayout(Rect Area,string Edge,double Dpi,bool Floating)
{
    internal bool Side=>Edge!="Bottom";
    internal int Capacity=>Math.Max(1,(int)(((Side?Area.Height:Area.Width)/Dpi-40)/44));
    internal static BarLayout Create(Rect area,string edge,double dpi,bool floating,Rect island)
    {
        // Keep the strip contiguous when the island is offset all the way to a side.
        int depth=(int)Math.Ceiling(96*dpi);
        var band=edge switch {
            "Left"=>new Rect(area.Left,area.Top,depth,area.Height),
            "Right"=>new Rect(area.Right-depth,area.Top,depth,area.Height),
            _=>new Rect(area.Left,area.Bottom-depth,area.Width,depth)
        };
        if(island.IntersectsWith(band)){
            if(edge=="Bottom"){
                int x=island.Left-area.Left>=area.Right-island.Right?area.Left:island.Right;
                area=new(x,area.Top,Math.Max(1,Math.Max(island.Left-area.Left,area.Right-island.Right)),area.Height);
            }else area=new(area.Left,island.Bottom,area.Width,Math.Max(1,area.Bottom-island.Bottom));
        }
        return new(area,edge,dpi,floating);
    }
    internal Box Place(int count,double extra=0,double lift=0)
    {
        double dpi=Dpi;
        int Px(double value)=>(int)Math.Round(value*dpi);
        int length=Math.Min(Side?Area.Height:Area.Width,Px(44*count+32+extra));
        int depth=Math.Min(Side?Area.Width:Area.Height,Px(52+lift));
        int gap=Floating?Px(7):0;
        int x=Edge=="Left"?Area.Left+gap:Edge=="Right"?Area.Right-gap-depth:Area.Left+(Area.Width-length)/2;
        int y=Side?Area.Top+(Area.Height-length)/2:Area.Bottom-depth-gap;
        return new(x,y,Side?depth:length,Side?length:depth,Px(20));
    }
    internal bool AtEdge(System.Drawing.Point p,Box b)
    {
        if(!Area.Contains(p))return false;
        int band=Math.Max(2,(int)Math.Ceiling(3*Dpi));
        return Side?p.Y>=b.Y && p.Y<b.Y+b.Height && (Edge=="Left"?p.X<Area.Left+band:p.X>=Area.Right-band)
            :p.X>=b.X && p.X<b.X+b.Width && p.Y>=Area.Bottom-band;
    }
    internal System.Drawing.Point[] OutlinePoints(Box b)
    {
        var pts=Outline.Build(Side?b.Height:b.Width,Side?b.Width:b.Height,b.Radius,!Floating);
        for(int i=0;i<pts.Length;i++){
            var p=pts[i];
            pts[i]=Edge switch {
                "Left"=>new(p.Y,b.Height-p.X),"Right"=>new(b.Width-p.Y,p.X),_=>new(b.Width-p.X,b.Height-p.Y)
            };
        }
        return pts;
    }
}

internal sealed class BarManager
{
    readonly Dictionary<string,CompanionBar> bars=new();
    readonly Dictionary<string,ImageSource?> icons=new(StringComparer.OrdinalIgnoreCase);
    readonly NativeTaskbar native=new();
    internal bool ReplacementReady=>native.Ready;
    TaskEntry[] tasks=[];
    long next;
    internal ImageSource? Icon(string key)
    {
        if(!icons.TryGetValue(key,out var image))icons[key]=image=BarTasks.Icon(key);
        return image;
    }
    internal void FocusBar()
    {
        var id=Screen.FromPoint(System.Windows.Forms.Cursor.Position).DeviceName;
        (bars.GetValueOrDefault(id)??bars.Values.FirstOrDefault())?.FocusBar();
    }
    internal void Clear()
    {
        native.Stop();
        foreach(var bar in bars.Values)bar.Dispose();
        bars.Clear();icons.Clear();tasks=[];next=0;
    }
    internal void Update(App app,bool locked,bool force=false)
    {
        if(locked || app.SafeMode || !app.Options.BarEnabled){
            if(bars.Count>0)Clear();
            return;
        }
        var p=app.Options.Bar??new();
        var screens=Screen.AllScreens;
        string selected=screens.FirstOrDefault(s=>s.DeviceName==app.Options.Monitor)?.DeviceName??Screen.PrimaryScreen!.DeviceName;
        var enabled=screens.Where(s=>p.AllScreens||s.DeviceName==selected).ToArray();
        bool replace=app.Options.ReplaceTaskbar && !app.Probe;
        if(!replace)native.Stop();
        foreach(string name in bars.Keys.Where(k=>!enabled.Any(s=>s.DeviceName==k)).ToArray()){
            bars[name].Dispose();bars.Remove(name);
        }
        long now=Environment.TickCount64;
        if(force || now>=next){
            next=now+1050;
            tasks=BarTasks.List();
            foreach(string key in icons.Keys.Where(k=>!tasks.Any(t=>t.Key==k)&&!(app.Options.Pins??[]).Contains(k)).ToArray())
                icons.Remove(key);
        }
        Rect island=default;
        if(app.Surface.IsVisible && Desktop.GetWindowRect(app.Surface.Handle,out var r))
            island=Rect.FromLTRB(r.L,r.T,r.R,r.B);
        foreach(var screen in enabled){
            string id=screen.DeviceName;
            if(!bars.TryGetValue(id,out var bar))bars[id]=bar=new CompanionBar(app);
            var layout=BarLayout.Create(replace?native.Area(screen):screen.WorkingArea,p.Edge,Desktop.Scale(screen),p.Floating,island);
            var fg=Desktop.GetForegroundWindow();
            bool full=app.IsFullscreen(id);
            bool max=!full && BarTasks.IsZoomed(fg) && Screen.FromHandle(fg).DeviceName==id;
            bool suppressed=full && p.HideFull;
            var effective=max&&p.HideMax?p with{AutoHide=true}:p;
            bar.Update(layout,effective,screen.Primary,BarTasks.Group(tasks,app.Options.Pins??[],id,BarTasks.All(p.Scope,screen.Primary)),suppressed);
        }
        if(replace){
            if(app.Surface.Shortcut && !app.OtherReplacement())native.Update(enabled,!app.Options.TrialAccepted);
            else{native.Stop();app.ReplacementLost();return;}
            if(native.Failed)app.ReplacementLost();
        }
    }
}
