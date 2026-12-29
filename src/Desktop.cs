using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenNotch;

internal static class Desktop
{
    [DllImport("user32.dll")] internal static extern int GetWindowLongW(nint h,int key);
    [DllImport("user32.dll")] internal static extern int SetWindowLongW(nint h,int key,int value);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("gdi32.dll")] static extern nint CreatePolygonRgn([In] System.Drawing.Point[] points,int count,int mode);
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint h,nint region,bool redraw);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(System.Drawing.Point p,int flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint m,int type,out uint x,out uint y);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(nint h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(nint h,int id);
    [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern nint WindowFromPoint(System.Drawing.Point p);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint h,out Rect r);
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int L,T,R,B; }

    internal static double Scale(Screen screen)
    {
        nint m=MonitorFromPoint(screen.Bounds.Location,2);
        return GetDpiForMonitor(m,0,out var dpi,out _)==0 ? dpi/96d : 1;
    }
    internal static void Place(nint handle,Box b,System.Drawing.Point[] points)
    {
        SetWindowPos(handle,-1,b.X,b.Y,b.Width,b.Height,0x10|0x200);
        var r=CreatePolygonRgn(points,points.Length,1);
        // Windows owns a successful region. Free failed transfers only.
        if(r!=0 && SetWindowRgn(handle,r,true)==0) DeleteObject(r);
    }
}
