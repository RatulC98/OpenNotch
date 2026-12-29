using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace OpenNotch;

internal record SongInfo(string Title="No active player", string Artist="Start playback in a media app",
    bool Playing=false, bool Toggle=false, bool Previous=false, bool Next=false, bool Seek=false,
    double Position=0, double Length=0, double Rate=1, long Stamp=0, ImageSource? Cover=null, int Source=0)
{
    internal double At(long now) => Math.Clamp(Position+(Playing?Math.Max(0,now-Stamp)*Rate/1000:0),0,Length);
}
internal record Focus(int Minutes=25, DateTimeOffset? Until=null, int Paused=0)
{
    public bool Active=>Until.HasValue || Paused>0;
    public int Left(DateTimeOffset utc)=>Until is {} end ? (int)Math.Clamp(Math.Ceiling((end-utc).TotalSeconds),0,86400)
        : Paused>0?Paused:Minutes*60;
    public Focus Toggle(DateTimeOffset now)=>Until.HasValue ? new(Minutes,null,Left(now)) : new(Minutes,now.AddSeconds(Left(now)));
    public static string Format(int seconds)=>$"{seconds/60:00}:{seconds%60:00}";
}
internal enum Signal { Pulse, Volume, Power, Timer, Dismiss, Hide, Show, SeekStart, SeekEnd, GraphicsError, Problem }
internal record Notice(string Text,long Until,int Rank);
internal record Activity(bool Hidden=false,bool Seeking=false,bool Done=false,bool Software=false,Notice? Flash=null)
{
    internal Activity Reduce(Signal kind,long now,string text="")
    {
        var state=Flash?.Until<=now ? this with{Flash=null}:this;
        if(kind==Signal.Hide)return state with{Hidden=true,Flash=null,Seeking=false,Done=false};
        if(kind==Signal.Show)return state with{Hidden=false};
        if(kind==Signal.GraphicsError)return state with{Software=true};
        if(state.Hidden)return state;
        if(kind==Signal.Timer)return state with{Done=true};
        if(kind==Signal.Dismiss)return state with{Done=false,Flash=null};
        if(kind==Signal.SeekStart || kind==Signal.SeekEnd)return state with{Seeking=kind==Signal.SeekStart};
        int rank=kind switch{Signal.Volume=>1,Signal.Power=>2,Signal.Problem=>3,_=>0};
        if(rank==0 || state.Flash?.Rank>rank)return state;
        return state with{Flash=new Notice(text,now+(kind==Signal.Volume?1200:3000),rank)};
    }
    internal string? Feedback=>Done&&!Seeking?"Focus complete":Flash?.Text;
    internal static bool Suppress(bool locked,bool hidden,bool fullscreen,string policy)
        =>locked||hidden||(fullscreen && policy=="Hide");
    internal static int Pick(int[] keys,int pin,int current,int last,Func<int,bool> playing)
    {
        if(keys.Contains(pin))return pin;
        if(keys.Contains(current)&&playing(current))return current;
        return keys.FirstOrDefault(playing,keys.Contains(last)?last:keys.Contains(current)?current:keys.FirstOrDefault());
    }
}

internal static class Store
{
#if SMOKE
    internal static readonly string Root=Path.Combine(Path.GetTempPath(),"OpenNotch-test-"+Guid.NewGuid().ToString("N"));
#else
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenNotch");
#endif
    internal static bool Recovered {get;private set;}
    internal static T Load<T>(string name,T fallback) where T:class
    {
        foreach(string suffix in new[]{"",".bak"})
        {
            try{
                var path=Path.Combine(Root,name+suffix);
                if(new FileInfo(path).Length>65536)continue;
                var data=JsonSerializer.Deserialize<T>(File.ReadAllText(path));
                if(data!=null){
                    if(suffix!=""){
                        Recovered=true;
                        try{File.Copy(path,Path.Combine(Root,name),true);}
                        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
                    }
                    return data;
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        }
        return fallback;
    }
    internal static void Write<T>(string name,T data)
    {
        Directory.CreateDirectory(Root);
        var file=Path.Combine(Root,name);
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(output,data);
                output.Flush(true);
            }
            if(File.Exists(file)) File.Replace(temp,file,file+".bak");
            else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
