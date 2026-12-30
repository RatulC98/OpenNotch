using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace OpenNotch;

// Windows owns the window-sized capture pool. Only a bounded crop crosses into WPF.
// D3D11 calls are confined to the UI dispatcher. Never map a full capture surface.
internal sealed class WindowFrames : IDisposable
{
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(nint adapter,int driver,nint software,uint flags,
        nint levels,uint count,uint sdk,out nint device,out int level,out nint context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi,out nint result);
    [DllImport("combase.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int WindowsCreateString(string text,int length,out nint value);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(nint value);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(nint name,in Guid iid,out nint factory);

    [StructLayout(LayoutKind.Sequential)]
    struct TextureDesc
    {
        internal int Width,Height,Mips,Array,Format,Samples,Quality,Usage,Bind,Access,Misc;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Region {internal int Left,Top,Front,Right,Bottom,Back;}
    [StructLayout(LayoutKind.Sequential)]
    struct Mapped {internal nint Data;internal int Pitch,Depth;}
    delegate int ForWindow(nint obj,nint hwnd,in Guid iid,out nint item);
    delegate int GetInterface(nint obj,in Guid iid,out nint resource);
    delegate int CreateTexture(nint device,ref TextureDesc desc,nint data,out nint texture);
    delegate void CopyRegion(nint ctx,nint target,uint sub,int x,int y,int z,nint source,uint index,ref Region box);
    delegate int Map(nint ctx,nint texture,int sub,int type,int flags,out Mapped mapped);
    delegate void Unmap(nint ctx,nint texture,int sub);

    static void Check(int hr)=>Marshal.ThrowExceptionForHR(hr);
    static void Release(ref nint obj){if(obj!=0){Marshal.Release(obj);obj=0;}}
    static GraphicsCaptureItem CreateItem(nint hwnd,bool display)
    {
        const string name="Windows.Graphics.Capture.GraphicsCaptureItem";
        Check(WindowsCreateString(name,name.Length,out var str));
        nint factory=0,item=0;
        try{
            Check(RoGetActivationFactory(str,new Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356"),out factory));
            Check(NativeCall.Method<ForWindow>(factory,display?4:3)(factory,hwnd,new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760"),out item));
            return GraphicsCaptureItem.FromAbi(item);
        }finally{Release(ref item);Release(ref factory);WindowsDeleteString(str);}
    }
    nint device,context;
    readonly Dictionary<(int Width,int Height),nint> staging=new();
    IDirect3DDevice? projected;
    Direct3D11CaptureFramePool? pool;
    GraphicsCaptureSession? session;
    GraphicsCaptureItem? item;
    int width,height;
    internal volatile bool Closed;
    internal WindowFrames(nint hwnd,bool display=false)
    {
        nint dxgi=0,abi=0;
        try{
            item=CreateItem(hwnd,display);
            var size=item.Size;
            width=size.Width;height=size.Height;
            if(width<1||height<1||(long)width*height>10000000)throw new InvalidOperationException("Window size");
            Check(D3D11CreateDevice(0,1,0,32,0,0,7,out device,out _,out context));
            var iid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Check(Marshal.QueryInterface(device,in iid,out dxgi));
            Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out abi));
            projected=MarshalInterface<IDirect3DDevice>.FromAbi(abi);
            pool=Direct3D11CaptureFramePool.CreateFreeThreaded(projected,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size);
            item.Closed+=Ended;
            session=pool.CreateCaptureSession(item);
            session.IsCursorCaptureEnabled=false;
            session.StartCapture();
        }catch{Dispose();throw;}
        finally{Release(ref abi);Release(ref dxgi);}
    }
    void Ended(GraphicsCaptureItem sender,object args)=>Closed=true;
    internal Direct3D11CaptureFrame? Next()
    {
        var frame=pool?.TryGetNextFrame();
        if(frame!=null && (frame.ContentSize.Width!=width || frame.ContentSize.Height!=height)){
            frame.Dispose();throw new InvalidOperationException("Source resized");
        }
        return frame;
    }
    [DllImport("ntdll.dll")] static extern nuint RtlCompareMemory(nint a,nint b,nuint count);
    static bool Matches(WriteableBitmap bitmap,Mapped source)
    {
        bitmap.Lock();
        try{
            nuint bytes=(nuint)bitmap.PixelWidth*4;
            for(int i=0;i<bitmap.PixelHeight;i++)
                if(RtlCompareMemory(bitmap.BackBuffer+i*bitmap.BackBufferStride,source.Data+i*source.Pitch,bytes)!=bytes)
                    return false;
            return true;
        }finally{bitmap.Unlock();}
    }
    internal WriteableBitmap Crop(Direct3D11CaptureFrame frame,Int32Rect rect,WriteableBitmap? target)
    {
        int w=rect.Width,h=rect.Height;
        if(rect.X<0||rect.Y<0||w<=0||h<=0||rect.X+w>width||rect.Y+h>height||(long)w*h>1200000)
            throw new ArgumentOutOfRangeException(nameof(rect));
        if(!staging.TryGetValue((w,h),out var texture)){
            if(staging.Count>=3){
                using var iterator=staging.GetEnumerator();
                iterator.MoveNext();
                Marshal.Release(iterator.Current.Value);
                staging.Remove(iterator.Current.Key);
            }
            var desc=new TextureDesc{Width=w,Height=h,Mips=1,Array=1,Format=87,Samples=1,Usage=3,Access=0x20000};
            Check(NativeCall.Method<CreateTexture>(device,5)(device,ref desc,0,out texture));
            staging.Add((w,h),texture);
        }
        if(target==null||target.PixelWidth!=w||target.PixelHeight!=h)
            target=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
        // The parent frame owns this surface and may supply several visible crops.
        var surface=frame.Surface;
        nint obj=MarshalInterface<IDirect3DSurface>.FromManaged(surface),access=0,src=0;
        try{
            var iid=new Guid("a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
            Check(Marshal.QueryInterface(obj,in iid,out access));
            Check(NativeCall.Method<GetInterface>(access,3)(access,new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"),out src));
            var region=new Region{Left=rect.X,Top=rect.Y,Right=rect.X+w,Bottom=rect.Y+h,Back=1};
            NativeCall.Method<CopyRegion>(context,46)(context,texture,0,0,0,0,src,0,ref region);
            Check(NativeCall.Method<Map>(context,14)(context,texture,0,1,0,out var mapped));
            try{
                if(!Matches(target,mapped))
                    target.WritePixels(new Int32Rect(0,0,w,h),mapped.Data,checked(mapped.Pitch*h),mapped.Pitch);
            }
            finally{NativeCall.Method<Unmap>(context,15)(context,texture,0);}
            return target;
        }finally{Release(ref src);Release(ref access);Release(ref obj);}
    }
    public void Dispose()
    {
        Closed=true;
        if(item!=null){item.Closed-=Ended;item=null;}
        session?.Dispose();session=null;
        pool?.Dispose();pool=null;
        projected?.Dispose();projected=null;
        foreach(var t in staging.Values)Marshal.Release(t);
        staging.Clear();Release(ref context);Release(ref device);
    }
}
