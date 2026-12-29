using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Pixel=System.Drawing.Point;

namespace OpenNotch;

// Construct once in physical pixels. The HWND region and WPF clip share all vertices.
internal static class Outline
{
    internal static Pixel[] Build(int w,int h,int radius,bool attached)
    {
        var points=new List<Pixel>(44);
        void Arc(double x,double y,double r,double from,double to)
        {
            for(int i=0;i<=10;i++){
                double a=(from+(to-from)*i/10)*Math.PI/180;
                points.Add(new((int)Math.Round(x+r*Math.Cos(a)),(int)Math.Round(y+r*Math.Sin(a))));
            }
        }
        double shoulder=attached?Math.Min(radius*.58,h*.27):0;
        double corner=Math.Min(radius,Math.Min(h/2d,w/2d-shoulder));
        if(attached)Arc(w,shoulder,shoulder,-90,-180);
        else Arc(w-corner,corner,corner,-90,0);
        Arc(w-shoulder-corner,h-corner,corner,0,90);
        Arc(shoulder+corner,h-corner,corner,90,180);
        if(attached)Arc(0,shoulder,shoulder,0,-90);
        else Arc(corner,corner,corner,180,270);
        return points.ToArray();
    }
    internal static StreamGeometry Path(Pixel[] points,double dpi)
    {
        var geometry=new StreamGeometry();
        Point Dip(Pixel p)=>new(p.X/dpi,p.Y/dpi);
        using(var ctx=geometry.Open()){
            ctx.BeginFigure(Dip(points[0]),true,true);
            for(int i=1;i<points.Length;i++)ctx.LineTo(Dip(points[i]),true,false);
        }
        geometry.Freeze();
        return geometry;
    }
}
