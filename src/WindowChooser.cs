using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace OpenNotch;

internal sealed class WindowChooser : Window
{
    [StructLayout(LayoutKind.Sequential)]
    struct Thumbnail
    {
        internal uint Flags;
        internal Desktop.Rect Destination,Source;
        internal byte Opacity;
        internal int Visible,ClientOnly;
    }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(nint dest,nint source,out nint thumbnail);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(nint thumbnail,ref Thumbnail props);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(nint thumbnail,out System.Drawing.Size size);

    readonly List<nint> handles=new();
    internal int Registered=>handles.Count;
    internal readonly TaskGroup Group;
    internal WindowChooser(CompanionBar owner,TaskGroup group,FrameworkElement anchor,BarLayout layout)
    {
        Group=group;
        Owner=owner;ShowActivated=false;ShowInTaskbar=false;Topmost=true;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        Background=new SolidColorBrush(Color.FromRgb(23,26,35));
        var stack=new StackPanel{Margin=new Thickness(6)};
        var scroll=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var root=new Grid{Background=Background};
        root.Children.Add(scroll);
        Background=Brushes.Transparent;
        Content=root;
        owner.Materials.Attach(this,root);
        double dpi=layout.Dpi;
        var area=layout.Area;
        Width=Math.Min(264,area.Width/dpi);
        int limit=Math.Max(1,(int)((area.Height/dpi-110)/146));
        bool images=group.Windows.Length<=limit;
        Height=Math.Min(Math.Max(52,area.Height/dpi-78),12+group.Windows.Length*(images?146:40));
        var point=anchor.PointToScreen(new Point(anchor.ActualWidth/2,anchor.ActualHeight/2));
        Desktop.GetWindowRect(new WindowInteropHelper(owner).Handle,out var b);
        int w=(int)(Width*dpi),h=(int)(Height*dpi);
        int x=layout.Edge=="Left"?b.R+3:layout.Edge=="Right"?b.L-w-3:(int)point.X-w/2;
        int y=layout.Side?(int)point.Y-h/2:b.T-h-3;
        x=Math.Clamp(x,area.Left,Math.Max(area.Left,area.Right-w));
        y=Math.Clamp(y,area.Top,Math.Max(area.Top,area.Bottom-h));
        var slots=new List<(TaskEntry Task,Border Slot)>();
        foreach(var task in group.Windows){
            var row=new DockPanel{Height=40};
            var close=ActionButton("×","Close "+task.Title,()=>owner.Act(task,true));
            close.Width=34;DockPanel.SetDock(close,Dock.Right);
            row.Children.Add(close);
            row.Children.Add(ActionButton(task.Title,task.Title,()=>owner.Act(task)));
            stack.Children.Add(row);
            if(!images)continue;
            var slot=new Border{Height=106,Background=Brushes.Black,Cursor=Cursors.Hand,
                Child=new TextBlock{Text="Preview unavailable",Foreground=Brushes.LightGray,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
            slot.MouseLeftButtonUp+=(_,_)=>owner.Act(task);
            slots.Add((task,slot));stack.Children.Add(slot);
        }
        Closed+=(_,_)=>Release();
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        SourceInitialized+=(_,_)=>Desktop.SetWindowPos(new WindowInteropHelper(this).Handle,-1,x,y,w,h,0x10);
        Loaded+=(_,_)=>{
            if(!IsVisible)return;
            var hwnd=new WindowInteropHelper(this).Handle;
            Desktop.SetWindowPos(hwnd,-1,x,y,w,h,0x10);
            UpdateLayout();
            foreach(var (task,slot) in slots){
                if(!BarTasks.Alive(task)||DwmRegisterThumbnail(hwnd,task.Handle,out var handle)!=0)continue;
                handles.Add(handle);
                if(DwmQueryThumbnailSourceSize(handle,out var size)!=0 || size.Width<=0||size.Height<=0)continue;
                var pos=slot.PointToScreen(new Point(0,0));
                var actual=VisualTreeHelper.GetDpi(slot);
                double sw=slot.ActualWidth*actual.DpiScaleX,sh=slot.ActualHeight*actual.DpiScaleY;
                double scale=Math.Min(sw/size.Width,sh/size.Height);
                int dw=(int)(size.Width*scale),dh=(int)(size.Height*scale);
                int left=(int)(pos.X-x+(sw-dw)/2),top=(int)(pos.Y-y+(sh-dh)/2);
                var props=new Thumbnail{Flags=1|4|8,Opacity=255,Visible=1,
                    Destination=new(){L=left,T=top,R=left+dw,B=top+dh}};
                if(DwmUpdateThumbnailProperties(handle,ref props)==0)slot.Child=null;
            }
        };
    }
    void Release()
    {
        foreach(var handle in handles)DwmUnregisterThumbnail(handle);
        handles.Clear();
    }
    static Button ActionButton(string text,string label,Action action)
    {
        var button=new Button{Background=Brushes.Transparent,Foreground=Brushes.White,
            BorderThickness=new Thickness(0),Padding=new Thickness(6),ToolTip=label,
            Content=new TextBlock{Text=text,TextTrimming=TextTrimming.CharacterEllipsis},
            HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(button,label);
        button.Click+=(_,_)=>action();
        return button;
    }
}
