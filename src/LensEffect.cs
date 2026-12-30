using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace OpenNotch;

// Compile once from our embedded source. ps_2_0 allows WPF's software test renderer too.
internal sealed class LensEffect : ShaderEffect
{
    const string Source="""
        sampler2D scene : register(s0);
        float4 shape : register(c0); // pixel size, radius, lens strength
        float4 optical : register(c1); // blur, tint
        float4 main(float2 uv:TEXCOORD) : COLOR {
            float2 size=shape.xy;
            float2 p=(uv-.5)*size;
            float2 q=abs(p)-size*.5+shape.z;
            float2 outer=max(q,0);
            float dist=shape.z-length(outer)-min(max(q.x,q.y),0);
            float falloff=saturate(1-dist/shape.z);
            float2 dir=normalize(max(q-max(q.x,q.y)+shape.z,0));
            float2 inward=dir*sign(p)+(uv-.5)*.42;
            float2 offset=(.25+optical.x*2.4)/size;
            float2 u=uv-inward*(falloff*falloff*shape.w)/size;
            float3 c=tex2D(scene,u).rgb*.28;
            c+=tex2D(scene,u+offset).rgb*.18;
            c+=tex2D(scene,u-offset).rgb*.18;
            offset.x=-offset.x;
            c+=tex2D(scene,u+offset).rgb*.18;
            c+=tex2D(scene,u-offset).rgb*.18;
            float glint=saturate(1-dist*.52);
            float light=saturate(.4-dot(inward,float2(.38,.52)));
            float luma=dot(c,float3(.21,.72,.07));
            c=lerp(luma.xxx,c,1.22)*(optical.y+.14*falloff);
            c+=float3(.009,.012,.019)+light*(glint*.36+falloff*.055);
            return float4(c,1);
        }
        """;
    [DllImport("d3dcompiler_47.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
    static extern int D3DCompile(byte[] code,nuint length,string? name,nint defines,nint include,string entry,
        string target,uint flags,uint flags2,out nint output,out nint errors);
    delegate nint Data(nint blob);
    delegate nuint Size(nint blob);
    static byte[] Bytes(nint blob)
    {
        var data=NativeCall.Method<Data>(blob,3)(blob);
        var size=NativeCall.Method<Size>(blob,4)(blob);
        var bytes=new byte[checked((int)size)];
        Marshal.Copy(data,bytes,0,bytes.Length);
        return bytes;
    }
    static PixelShader Compile()
    {
        var source=Encoding.ASCII.GetBytes(Source);
        var hr=D3DCompile(source,(nuint)source.Length,null,0,0,"main","ps_2_0",0,0,out var code,out var errors);
        try{
            if(hr<0)throw new InvalidOperationException(errors==0?"Shader compiler unavailable":Encoding.ASCII.GetString(Bytes(errors)));
            var shader=new PixelShader();
            using var stream=new MemoryStream(Bytes(code));
            shader.SetStreamSource(stream);
            shader.Freeze();return shader;
        }finally{
            if(errors!=0)Marshal.Release(errors);
            if(code!=0)Marshal.Release(code);
        }
    }
    static readonly Lazy<PixelShader> shader=new(Compile);
    static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(LensEffect),0,SamplingMode.Bilinear);
    static readonly DependencyProperty ShapeProperty=DependencyProperty.Register("Shape",typeof(System.Windows.Media.Media3D.Point4D),
        typeof(LensEffect),new UIPropertyMetadata(new System.Windows.Media.Media3D.Point4D(100,50,16,6),PixelShaderConstantCallback(0)));
    static readonly DependencyProperty OpticalProperty=DependencyProperty.Register("Optical",typeof(Point),typeof(LensEffect),
        new UIPropertyMetadata(new Point(.5,.46),PixelShaderConstantCallback(1)));
    internal LensEffect()
    {
        PixelShader=shader.Value;
        UpdateShaderValue(InputProperty);UpdateShaderValue(ShapeProperty);UpdateShaderValue(OpticalProperty);
    }
    internal void Configure(double width,double height,double radius,int blur,bool bend)
    {
        double depth=Math.Min(24,Math.Min(width,height)*.28);
        SetValue(ShapeProperty,new System.Windows.Media.Media3D.Point4D(Math.Max(1,width),Math.Max(1,height),radius,bend?depth:0));
        SetValue(OpticalProperty,new Point(blur/100d,bend?.64-blur*.0021:.48-blur*.0012));
    }
}
internal static class NativeCall
{
    internal static T Method<T>(nint obj,int slot) where T:Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size));
}
