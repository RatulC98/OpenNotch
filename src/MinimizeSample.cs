using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OpenNotch;

// A separate owned surface keeps the preview independent of Explorer and
// the foreground app. The window artwork is vector-only, never a desktop grab.
internal sealed class MinimizeSample : Window
{
    internal readonly LiquidStage Stage;
    internal readonly Button Toggle=new(){Content="Minimize",Width=108,Padding=new Thickness(8)};
    internal MinimizeSample(App app,Window owner,string edge)
    {
        Owner=owner;Title="Liquid Minimize  ·  OpenNotch preview";ShowInTaskbar=false;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=660;Height=474;MinWidth=588;MinHeight=390;
        var root=new DockPanel{Background=Brushes.White};
        Content=root;
        var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(14,12,14,12)};
        DockPanel.SetDock(tools,Dock.Bottom);root.Children.Add(tools);
        Stage=new LiquidStage(app,edge);root.Children.Add(Stage);
        tools.Children.Add(Toggle);
        Toggle.Click+=(_,_)=>Stage.Animate(!Stage.Closing);
        Stage.Changed+=()=>Toggle.Content=Stage.Closing?"Restore":"Minimize";
        var group=new CheckBox{Content="Group windows",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,16,0)};
        group.Click+=(_,_)=>{Stage.Grouped=group.IsChecked==true;Stage.InvalidateVisual();};
        tools.Children.Add(group);
        var missing=new CheckBox{Content="Hide icon",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0)};
        missing.Click+=(_,_)=>Stage.SetMissing(missing.IsChecked==true);
        var move=new Button{Content="Move icon",Padding=new Thickness(10,7,10,7)};
        move.Click+=(_,_)=>Stage.MoveTarget();tools.Children.Add(missing);tools.Children.Add(move);
        missing.Click+=(_,_)=>move.IsEnabled=missing.IsChecked!=true;
        ContentRendered+=(_,_)=>Toggle.Focus();
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        Closed+=(_,_)=>Stage.Stop();
    }
}

internal sealed class LiquidStage : FrameworkElement
{
    readonly MotionClock clock;
    readonly App app;
    readonly string edge;
    readonly DrawingGroup card=new();
    static readonly Brush mint=Ink("#72F2CD"), navy=Ink("#132035"), blue=Ink("#8C9CFF"),
        pale=Ink("#E7EEF7"),muted=Ink("#71849B"),coral=Ink("#FFAA8B");
    static SolidColorBrush Ink(string color)
    {
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));brush.Freeze();return brush;
    }
    static void Text(DrawingContext c,string text,double x,double y,double size,Brush brush)
    {
        var value=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface("Segoe UI Semibold"),size,brush,1);
        c.DrawText(value,new Point(x,y));
    }
    static void Icon(DrawingContext c,Point center,int index)
    {
        c.PushTransform(new TranslateTransform(center.X,center.Y));
        c.DrawRoundedRectangle(index switch{0=>blue,1=>mint,_=>coral},null,new Rect(-16,-16,32,32),9,9);
        if(index==1){
            for(int i=0;i<3;i++)c.DrawRoundedRectangle(navy,null,new Rect(-8+6*i,1-4*i,4,7+4*i),2,2);
        }else if(index==0)c.DrawEllipse(null,new Pen(navy,3),new Point(),7,7);
        else c.DrawRoundedRectangle(navy,null,new Rect(-8,-6,16,12),3,3);
        c.Pop();
    }
    internal LiquidStage(App owner,string dockEdge)
    {
        app=owner;edge=dockEdge;ClipToBounds=true;
        clock=new MotionClock(app);clock.Tick+=Step;
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)Stop();};
        using(var c=card.Open()){
            c.DrawRoundedRectangle(Brushes.White,null,new Rect(0,0,300,178),17,17);
            Icon(c,new Point(34,32),1);
            Text(c,"Activity",60,18,18,navy);
            Text(c,"This week",61,41,11,muted);
            c.DrawRoundedRectangle(pale,null,new Rect(18,70,264,90),12,12);
            int[] heights=[21,34,25,52,39,69,57,46,58,37,55,63];
            for(int i=0;i<heights.Length;i++)c.DrawRoundedRectangle(i==5?navy:blue,null,
                new Rect(32+20*i,149-heights[i],12,heights[i]),5,5);
            c.DrawRoundedRectangle(muted,null,new Rect(247,30,12,2),1,1);
            c.DrawEllipse(coral,null,new Point(274,31),5,5);
        }
        card.Freeze();
    }
    internal bool Grouped,Closing;
    internal bool Moving=>clock.IsEnabled;
    internal double Progress,Offset;
    internal event Action? Changed;
    double from,target,iconFrom,iconTo;
    long stamp,iconStamp;
    int duration,iconDuration;
    internal void Stop(){clock.Stop();Progress=target;Offset=iconTo;InvalidateVisual();}
    bool missing;
    internal void SetMissing(bool value)
    {
        missing=value;
        if(missing)Stop();
        InvalidateVisual();
    }
    internal void Animate(bool minimize)
    {
        Closing=minimize;from=Progress;target=minimize?1:0;stamp=Stopwatch.GetTimestamp();
        duration=!missing?Motion.Duration(app.Options,540*Math.Abs(target-from)):0;
        Changed?.Invoke();
        if(duration==0 || !IsVisible)Stop();else clock.Start();
    }
    internal void MoveTarget()
    {
        iconFrom=Offset;iconTo=iconTo>0?0:1;iconStamp=Stopwatch.GetTimestamp();
        iconDuration=Motion.Duration(app.Options,270);
        if(iconDuration==0 || !IsVisible)Stop();else clock.Start();
    }
    void Step(object? sender,EventArgs args)
    {
        if(!Motion.Enabled(app.Options)){Stop();return;}
        double t=duration==0?1:Stopwatch.GetElapsedTime(stamp).TotalMilliseconds/duration;
        double u=iconDuration==0?1:Stopwatch.GetElapsedTime(iconStamp).TotalMilliseconds/iconDuration;
        Progress=from+(target-from)*Motion.Ease(t);
        Offset=iconFrom+(iconTo-iconFrom)*Motion.Ease(u);
        if(t>=1 && u>=1)Stop();
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext c)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<200 || h<180)return;
        bool side=edge!="Bottom",left=edge=="Left";
        c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(24,43,75),Color.FromRgb(80,70,152),40),null,new Rect(0,0,w,h));
        c.DrawEllipse(Ink("#395881"),null,new Point(w*.14,h*1.24),w*.62,h*.78);
        c.DrawEllipse(Ink("#514E9D"),null,new Point(w*.97,h*1.18),w*.59,h*.87);
        var dock=side?new Point(left?40:w-40,h*.5):new Point(w*.5,h-40);
        c.DrawRoundedRectangle(navy,null,new Rect(dock.X-(side?27:86),dock.Y-(side?86:27),side?54:172,side?172:54),22,22);
        Point Place(double n)=>new(dock.X+(side?0:n*50),dock.Y+(side?n*50:0));
        Point destination=Place(Offset);
        Icon(c,Place(-1),0);Icon(c,Place(1-Offset),2);if(!missing)Icon(c,destination,1);
        if(Grouped && !missing){
            c.DrawEllipse(Brushes.White,null,new Point(destination.X+14,destination.Y-14),9,9);
            Text(c,"2",destination.X+11,destination.Y-22,11,navy);
        }
        double t=Progress;
        double x=(w-300)/2+(side?(left?30:-30):0),y=(h-178)/2-(side?0:32);
        if(Grouped){
            c.PushTransform(new TranslateTransform(x+10,y-10));
            c.PushOpacity(.74);c.DrawDrawing(card);c.Pop();c.Pop();
        }
        if(t>=1)return;
        if(t<=0){c.PushTransform(new TranslateTransform(x,y));c.DrawDrawing(card);c.Pop();return;}
        // The edge nearest the icon leads, the far edge follows. Interpolate
        // each cross-section independently and keep slices adjacent.
        double length=side?300:178, breadth=side?178:300;
        double origin=side?x:y,finish=side?destination.X:destination.Y;
        double cross=side?y:x,center=side?destination.Y:destination.X;
        double Along(double f){
            double lead=left?1-f:f;
            double k=t+.82*t*(1-t)*(lead-.5);
            return (origin+length*f)*(1-k)+(finish+12*(f-.5))*k;
        }
        c.PushOpacity(Math.Clamp((1-t)*6,0,1));
        for(int i=0;i<96;i++){
            double a=i/96d,b=(i+1)/96d,f=(a+b)/2;
            double k=Motion.Ease(t+1.65*t*(1-t)*Math.Sin(Math.PI*((left?1-f:f)-.5))*.5);
            double width=breadth*(1-k)+12*k,mid=(cross+breadth/2)*(1-k)+center*k;
            double z=Along(a),scale=(Along(b)-z)/(length/96);
            var clip=side?new Rect(z,mid-width/2,Along(b)-z+1.35,width):new Rect(mid-width/2,z,width,Along(b)-z+1.35);
            c.PushClip(new RectangleGeometry(clip));
            double start=z-scale*length*a;
            c.PushTransform(new MatrixTransform(side?new Matrix(scale,0,0,width/breadth,start,mid-width/2):
                new Matrix(width/breadth,0,0,scale,mid-width/2,start)));
            c.DrawDrawing(card);c.Pop();c.Pop();
        }
        c.Pop();
    }
}
