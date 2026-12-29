using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OpenNotch;

// Isolated design surface. Only generated shapes and text, no desktop or app handles.
public sealed class BarScene : FrameworkElement
{
    BarPreview bar=new();
    bool hover;
    MotionClock? clock;
    long start;
    double from,zoom,target;
    int duration;
    public BarScene()
    {
        IsVisibleChanged+=(_,_)=>{if(!IsVisible){clock?.Stop();zoom=target;}};
    }
    void Step(object? sender,EventArgs e)
    {
        double t=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds/duration;
        zoom=from+(target-from)*Motion.Ease(t);
        if(t>=1){clock?.Stop();zoom=target;}
        InvalidateVisual();
    }
    internal void Show(BarPreview options,bool sample)
    {
        bar=options;
        hover=sample;
        var app=(App)Application.Current;
        double next=hover&&bar.Dock?bar.Magnification/100d-1:0;
        if(next!=target || !Motion.Enabled(app.Options)){
            clock?.Stop();
            from=zoom;target=next;
            duration=Motion.Duration(app.Options,190);
            if(duration==0 || !IsVisible)zoom=target;
            else{
                if(clock==null){clock=new MotionClock(app);clock.Tick+=Step;}
                start=System.Diagnostics.Stopwatch.GetTimestamp();
                clock.Start();
            }
        }
        InvalidateVisual();
    }
    static SolidColorBrush Ink(string hex)
    {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
    static readonly Brush dark=Ink("#10131C"), muted=Ink("#B6C0DE"), mint=Ink("#74F1C4");
    static readonly Brush[] icons=[Ink("#609BFF"),Ink("#FFBE68"),Ink("#38CFA3"),Ink("#AA8DFF"),Ink("#EC87A9")];
    static readonly Typeface symbols=new("Segoe MDL2 Assets"), face=new("Segoe UI Semibold");
    protected override void OnRender(DrawingContext c)
    {
        double width=ActualWidth, height=ActualHeight;
        if(width<20 || height<20)return;
        double w=bar.AllScreens?(width-8)/2:width;
        Screen(0,w,height,false);
        if(bar.AllScreens)Screen(w+8,w,height,true);

        void Text(string text,double x,double y,double size,Brush brush,bool icon=false)
        {
            var line=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                icon?symbols:face,size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            c.DrawText(line,new Point(x-line.Width/2,y-line.Height/2));
        }
        void Tile(double x,double y,double side,Brush brush)=>
            c.DrawRoundedRectangle(brush,null,new Rect(x-side/2,y-side/2,side,side),side*.25,side*.25);
        void Screen(double x,double w,double h,bool secondary)
        {
            c.PushTransform(new TranslateTransform(x,0));
            var rect=new Rect(0,0,w,h);
            c.PushClip(new RectangleGeometry(rect,14,14));
            c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(29,40,77),Color.FromRgb(131,131,218),35),null,rect);
            c.DrawEllipse(Ink("#FFDFB6"),null,new Point(w*.73,h*.36),25,25);
            c.DrawEllipse(Ink("#6664B6"),null,new Point(w*.93,h*1.12),w*.81,h*.68);
            c.DrawEllipse(Ink("#414A91"),null,new Point(w*.05,h*1.06),w*.63,h*.55);
            c.DrawEllipse(Ink("#2B376C"),null,new Point(w*.78,h*1.24),w*.74,h*.62);
            bool side=bar.Edge!="Bottom";
            double space=side?h:w;
            bool tray=!bar.Minimal&&!secondary;
            double extra=76*zoom;
            double length=190+extra+(bar.Minimal?0:(bar.Music?42:0)+(bar.Timer?46:0)+(bar.Battery?40:0))
                +(tray?(bar.Sound?36:0)+(bar.Network?36:0)+(bar.Notices?36:0)+(bar.Clock?48:0):0);
            double ratio=Math.Min(Math.Min(1,(space-12)/length),side?w/206:(h-9)/158);
            double depth=46+extra;
            double gap=bar.Floating?8:0;
            double axis=bar.Edge=="Left"?gap+depth*ratio/2:(side?w:h)-gap-depth*ratio/2;
            c.PushTransform(new TranslateTransform(side?axis:w/2,side?h/2:axis));
            c.PushTransform(new ScaleTransform(ratio,ratio));
            if(bar.AutoHide&&!hover){
                c.DrawRoundedRectangle(mint,null,side?new Rect(-2,-40,4,80):new Rect(-40,-2,80,4),2,2);
                Text("Hidden",side?(bar.Edge=="Left"?64:-64):0,side?0:-17,13,Brushes.White);
            }else{
                c.PushTransform(new RotateTransform(bar.Edge=="Left"?-90:bar.Edge=="Right"?90:180));
                c.PushTransform(new TranslateTransform(-length/2,-depth/2));
                c.DrawGeometry(dark,null,Outline.Path(Outline.Build((int)length,(int)depth,19,!bar.Floating),1));
                c.Pop();c.Pop();
                double pos=-length/2+31;
                string[] glyphs=["\uE782","\uE8B7","\uE774","\uE8D6","\uE91B"];
                for(int i=0;i<5;i++){
                    bool selected=i==2;
                    double d=32*(i-2);
                    double size=22*(1+zoom*Math.Max(0,1-Math.Abs(d)/64));
                    double shift=Motion.Warp(d,0,zoom*.68)-d;
                    pos+=shift+extra/2;
                    double u=side?0:pos,v=side?pos:0;
                    Tile(u,v,size,icons[i]);
                    if(i==0){
                        for(int j=0;j<4;j++)Tile(u+(j%2==0?-3.5:3.5),v+(j<2?-3.5:3.5),5.5,dark);
                    }else Text(glyphs[i],u,v,size*.64,dark,true);
                    if(selected){
                        c.DrawEllipse(mint,null,new Point(u+(side?size/2+4:0),v+(side?0:size/2+4)),2,2);
                        if(hover){
                            bool preview=bar.Thumbnails;
                            double px=side?(bar.Edge=="Left"?110:-110):u;
                            double py=side?v:preview?-78:-50;
                            var box=new Rect(px-64,py-(preview?40:15),128,preview?80:30);
                            c.DrawRoundedRectangle(dark,null,box,10,10);
                            Text("Browser",px,py-(preview?25:0),12,Brushes.White);
                            if(preview){
                                c.DrawRoundedRectangle(muted,null,new Rect(px-55,py-12,110,44),4,4);
                                c.DrawRectangle(icons[0],null,new Rect(px-46,py-5,30,30));
                                for(int j=0;j<3;j++)c.DrawRectangle(dark,null,new Rect(px-10,py-4+j*9,52-j*7,4));
                            }
                        }
                    }
                    pos-=shift+extra/2;
                    pos+=32;
                }
                pos+=extra;
                void Detail(string text,double advance,bool symbol=false)
                {
                    Text(text,side?0:pos,side?pos:0,symbol?16:11,Brushes.White,symbol);
                    pos+=advance;
                }
                if(!bar.Minimal){
                    if(bar.Music){
                        double cx=side?0:pos,cy=side?pos:0;
                        Tile(cx,cy,26,new LinearGradientBrush(Color.FromRgb(247,161,129),Color.FromRgb(127,95,198),75));
                        c.DrawEllipse(Brushes.LemonChiffon,null,new Point(cx+4,cy-4),4,4);
                        c.DrawLine(new Pen(dark,3),new Point(cx-10,cy+5),new Point(cx,cy));
                        c.DrawLine(new Pen(dark,3),new Point(cx-1,cy),new Point(cx+10,cy+6));
                        pos+=42;
                    }
                    if(bar.Timer)Detail("25:00",46);
                    if(bar.Battery)Detail("84%",40);
                }
                if(tray){
                    if(bar.Network)Detail("\uE701",36,true);
                    if(bar.Sound)Detail("\uE767",36,true);
                    if(bar.Clock){
                        Text("09:41",side?0:pos,(side?pos:0)-7,12,Brushes.White);
                        Text("MON",side?0:pos,(side?pos:0)+7,9,muted);
                        pos+=48;
                    }
                    if(bar.Notices)Detail("\uE91C",36,true);
                }
            }
            c.Pop();c.Pop();c.Pop();c.Pop();
        }
    }
}
