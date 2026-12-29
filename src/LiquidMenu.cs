using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Pixel=System.Drawing.Point;

namespace OpenNotch;

// A full-sized, stationary popup. One edge-relative path drives the clip, rim
// and native hit region. Only the body grows; labels never stretch.
internal sealed class LiquidMenu:Window
{
    readonly App app;
    readonly MotionClock clock;
    readonly Grid surface=new(){Background=new SolidColorBrush(Color.FromRgb(18,22,31))};
    readonly System.Windows.Shapes.Path rim=new(){Stroke=Brushes.SlateGray,StrokeThickness=1.4,IsHitTestVisible=false};
    readonly StackPanel list=new();
    readonly ScrollViewer scroll;
    readonly BarLayout layout;
    readonly Box box;
    readonly double origin;
    readonly nint hwnd;
    readonly FrameworkElement anchor;
    bool closing,done;
    double position,from,to;
    long start;
    int duration;
    internal bool Moving=>clock.IsEnabled;
    internal double Progress=>position;
    internal bool ClosingNow=>closing;
    internal LiquidMenu(CompanionBar owner,App application,BarLayout placement,Box bar,FrameworkElement button,
        List<(string,Action)> commands,Action<Action> run)
    {
        app=application;layout=placement;anchor=button;
        Owner=owner;ShowInTaskbar=false;Topmost=true;WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        Title="OpenNotch actions";
        WindowStartupLocation=WindowStartupLocation.Manual;
        clock=new MotionClock(app);clock.Tick+=(_,_)=>Step();
        double dpi=layout.Dpi;
        var center=anchor.PointToScreen(new Point(anchor.ActualWidth*.5,anchor.ActualHeight*.5));
        var area=layout.Area;
        int w=Math.Min((int)Math.Round((layout.Side?288:272)*dpi),area.Width-(layout.Side?bar.Width+10:0));
        int h=Math.Min((int)Math.Round((commands.Count*40+(layout.Side?20:36))*dpi),area.Height-(layout.Side?0:bar.Height+10));
        w=Math.Max(1,w);h=Math.Max(1,h);
        int x=layout.Edge=="Left"?bar.X+bar.Width:layout.Side?bar.X-w:
            Math.Clamp((int)Math.Round(center.X-w*.5),area.Left,area.Right-w);
        int y=layout.Side?Math.Clamp((int)Math.Round(center.Y-h*.5),area.Top,area.Bottom-h):bar.Y-h;
        origin=layout.Side?(center.Y-y)/dpi:(center.X-x)/dpi;
        box=new(x,y,w,h,0);
        Width=w/dpi;Height=h/dpi;Left=x/dpi;Top=y/dpi;
        var margin=layout.Edge switch{"Left"=>new Thickness(26,10,10,10),"Right"=>new Thickness(10,10,26,10),_=>new Thickness(10,10,10,26)};
        scroll=new ScrollViewer{Content=list,Margin=margin,HorizontalAlignment=HorizontalAlignment.Left,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        KeyboardNavigation.SetTabNavigation(list,KeyboardNavigationMode.Cycle);
        foreach(var (name,action) in commands){
            var entry=new Button{
                Content=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center},
                ToolTip=name,Height=38,Margin=new Thickness(0,1,0,1),HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Foreground=Brushes.White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),
                Padding=new Thickness(12,0,12,0),Cursor=Cursors.Hand,FontSize=14
            };
            System.Windows.Automation.AutomationProperties.SetName(entry,name);
            var chrome=new FrameworkElementFactory(typeof(Border));
            chrome.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
            chrome.SetValue(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){Source=entry});
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(MarginProperty,new Thickness(12,0,12,0));
            presenter.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
            chrome.AppendChild(presenter);
            entry.Template=new ControlTemplate(typeof(Button)){VisualTree=chrome};
            void Highlight()=>entry.Background=entry.IsMouseOver||entry.IsKeyboardFocused?
                new SolidColorBrush(Color.FromRgb(49,66,80)):Brushes.Transparent;
            entry.MouseEnter+=(_,_)=>Highlight();entry.MouseLeave+=(_,_)=>Highlight();
            entry.GotKeyboardFocus+=(_,_)=>Highlight();entry.LostKeyboardFocus+=(_,_)=>Highlight();
            entry.Click+=(_,_)=>{if(!closing){Dismiss();run(action);}};
            list.Children.Add(entry);
        }
        surface.Children.Add(scroll);surface.Children.Add(rim);Content=surface;
        app.Materials.Attach(this,surface,rim);
        hwnd=new WindowInteropHelper(this).EnsureHandle();
        Desktop.SetWindowLongW(hwnd,-20,Desktop.GetWindowLongW(hwnd,-20)|0x80);
        Paint(Motion.Enabled(app.Options)&&app.Options.LiquidOpening?0:1);
        Loaded+=(_,_)=>{
            if(done||closing)return;
            Paint(position);
            list.Children[0].Focus();
            Go(true);
        };
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Dismiss();return;}
            if(e.Key is not (Key.Down or Key.Up or Key.Home or Key.End))return;
            int i=list.Children.IndexOf(Keyboard.FocusedElement as UIElement);
            int n=list.Children.Count;
            int index=e.Key switch{Key.Home=>0,Key.End=>n-1,Key.Up=>(i+n-1)%n,_=>(i+1)%n};
            list.Children[index].Focus();e.Handled=true;
        };
        Deactivated+=(_,_)=>{if(IsVisible && !done && !closing)Dismiss();};
        Closed+=(_,_)=>{done=true;clock.Stop();};
    }
    internal void Dismiss(bool immediate=false)
    {
        if(done)return;
        if(immediate){done=true;clock.Stop();Close();return;}
        if(!closing)Go(false);
    }
    internal void Go(bool open)
    {
        if(done)return;
        closing=!open;
        from=position;to=open?1:0;
        duration=app.Options.LiquidOpening?Motion.Duration(app.Options,(open?260:185)*Math.Abs(to-from)):0;
        if(duration==0){Finish();return;}
        start=Stopwatch.GetTimestamp();clock.Start();
    }
    void Step()
    {
        double t=Stopwatch.GetElapsedTime(start).TotalMilliseconds/duration;
        if(t>=1 || !Motion.Enabled(app.Options)){Finish();return;}
        Paint(from+(to-from)*Motion.Ease(t));
    }
    void Finish()
    {
        clock.Stop();
        if(!closing){Paint(1);return;}
        bool restore=IsActive && anchor.IsVisible;
        done=true;Close();
        if(restore && anchor.IsVisible)anchor.Focus();
    }
    internal void Paint(double progress)
    {
        position=progress;
        double span=layout.Side?Height:Width,depth=layout.Side?Width:Height;
        double root=Math.Clamp(origin,0,span);
        double t=Motion.Ease(progress),top=6+(depth-6)*progress;
        double neck=Math.Min(top*.29,16);
        double half=4+10*Math.Sin(Math.PI*progress);
        double a=(root-13)*(1-t),b=span-(span-root-13)*(1-t);
        a=Math.Clamp(a,0,span);b=Math.Clamp(b,0,span);
        double r=Math.Max(0,Math.Min(18,Math.Min((b-a)*.45,(top-neck)*.47)));
        double center=Math.Clamp(root,a+r,b-r);
        half=Math.Min(half,Math.Max(0,(b-a-2*r)*.4));
        double nl=Math.Max(a+r,center-half),nr=Math.Min(b-r,center+half);
        double left=Math.Max(a+r,nl-14),right=Math.Min(b-r,nr+14);
        Point P(double x,double y)=>layout.Edge switch{
            "Left"=>new(y,x),"Right"=>new(Width-y,x),_=>new(x,Height-y)};
        var g=new StreamGeometry();
        using(var c=g.Open()){
            void Line(double x,double y)=>c.LineTo(P(x,y),true,false);
            void Quad(double x,double y,double u,double v)=>c.QuadraticBezierTo(P(x,y),P(u,v),true,false);
            c.BeginFigure(P(nl,0),true,true);
            c.BezierTo(P(nl,neck*.7),P(nl,neck),P(left,neck),true,false);
            Line(a+r,neck);Quad(a,neck,a,neck+r);Line(a,top-r);Quad(a,top,a+r,top);
            Line(b-r,top);Quad(b,top,b,top-r);Line(b,neck+r);Quad(b,neck,b-r,neck);
            Line(right,neck);
            c.BezierTo(P(nr,neck),P(nr,neck*.7),P(nr,0),true,false);
        }
        var flat=g.GetFlattenedPathGeometry(.24,ToleranceType.Absolute).Figures[0];
        Pixel Px(Point p)=>new((int)Math.Round(p.X*layout.Dpi),(int)Math.Round(p.Y*layout.Dpi));
        var pts=new List<Pixel>{Px(flat.StartPoint)};
        foreach(var segment in flat.Segments){
            if(segment is PolyLineSegment poly)pts.AddRange(poly.Points.Select(Px));
            if(segment is LineSegment line)pts.Add(Px(line.Point));
        }
        var polygon=pts.ToArray();
        surface.Clip=rim.Data=Outline.Path(polygon,layout.Dpi);
        // Keep the labels at native scale and reveal only the rows that fit.
        double dx=layout.Edge=="Left"?0:layout.Side?Width-top:a;
        double dy=layout.Side?a:Height-top;
        scroll.RenderTransform=new TranslateTransform(dx,dy);
        double horizontal=layout.Side?top-neck:b-a;
        double vertical=layout.Side?b-a:top-neck;
        scroll.Width=Math.Max(1,horizontal-20);
        scroll.Opacity=Motion.Ease((horizontal-110)/100);
        for(int i=0;i<list.Children.Count;i++){
            double bottom=(i+1)*40-scroll.VerticalOffset;
            list.Children[i].Opacity=progress>=.999?1:Motion.Ease((vertical-bottom-3)/16);
        }
        scroll.VerticalScrollBarVisibility=progress<.999?ScrollBarVisibility.Hidden:ScrollBarVisibility.Auto;
        scroll.IsHitTestVisible=progress>.92 && !closing;
        Desktop.Place(hwnd,box,polygon);
    }
}
