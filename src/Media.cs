using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace OpenNotch;

internal sealed class Media(App app):IDisposable
{
    Manager? manager;
    CancellationTokenSource? request;
    internal string Access {get;private set;}="starting";
    int queued;
    readonly Dictionary<int,Session> sessions=new();
    internal bool Connected=>manager!=null;
    int serial, selected, revision, metadataRevision, actionId;
    bool disposed;
    internal int Generation=>metadataRevision;
    internal int Pinned {get;private set;}
    internal bool Busy {get;private set;}
    internal (int Id,string Name)[] Sources {get;private set;}=[];
    internal SongInfo Song {get;private set;}=new();
    void Schedule(int flags)
    {
        if(Interlocked.Or(ref queued,flags)!=0)return;
        app.Dispatcher.InvokeAsync(()=>{
            int pending=Interlocked.Exchange(ref queued,0);
            if(!disposed)Refresh((pending&2)!=0,(pending&4)!=0);
        },System.Windows.Threading.DispatcherPriority.Background);
    }
    internal async void Start()
    {
        try{
            var m=await Manager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(8));
            if(disposed)return;
            manager=m;
            manager.SessionsChanged+=Sessions;
            manager.CurrentSessionChanged+=Current;
            Refresh(true);
        }catch(UnauthorizedAccessException){Unavailable(true);}
        catch(Exception){Unavailable();}
    }
    void Unavailable(bool denied=false)
    {
        if(disposed)return;
        metadataRevision++;
        Access=denied?"access denied":"unavailable";
        Song=new("Media unavailable",denied?"Check Windows permissions":"Retry in settings");
        app.Notify();
    }
    void Sessions(Manager m,SessionsChangedEventArgs args)=>Schedule(2);
    void Current(Manager m,CurrentSessionChangedEventArgs args)=>Schedule(1);
    void Playback(Session s, PlaybackInfoChangedEventArgs args)=>Schedule(1);
    void Timeline(Session s,TimelinePropertiesChangedEventArgs args)=>Schedule(1);
    void Properties(Session s,MediaPropertiesChangedEventArgs args)=>Schedule(4);
    Session? Active=>sessions.GetValueOrDefault(selected);
    static string Name(Session s)
    {
        var id=s.SourceAppUserModelId.Split('!')[0].Split('_')[0];
        return System.IO.Path.GetFileNameWithoutExtension(id.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?id:id+".exe");
    }
    void Detach(Session s)
    {
        try{s.MediaPropertiesChanged-=Properties;s.PlaybackInfoChanged-=Playback;s.TimelinePropertiesChanged-=Timeline;}catch(Exception){}
    }
    internal void Pin(int id){Pinned=id;Refresh(false);}
    internal void Refresh(bool enumerate,bool metadata=false)
    {
        if(disposed||manager==null)return;
        try{
            if(enumerate){
                var all=manager.GetSessions().ToArray();
                foreach(var pair in sessions.ToArray())if(!all.Contains(pair.Value)){Detach(pair.Value);sessions.Remove(pair.Key);}
                foreach(var s in all)if(!sessions.ContainsValue(s)){
                    sessions[++serial]=s;
                    s.PlaybackInfoChanged+=Playback;s.MediaPropertiesChanged+=Properties;s.TimelinePropertiesChanged+=Timeline;
                }
                Sources=sessions.Select(p=>(p.Key,Name(p.Value))).ToArray();
                if(!sessions.ContainsKey(Pinned))Pinned=0;
            }
            var current=manager.GetCurrentSession();
            var currentId=sessions.FirstOrDefault(p=>p.Value==current).Key;
            int next=Activity.Pick(sessions.Keys.ToArray(),Pinned,currentId,selected,
                id=>sessions[id].GetPlaybackInfo()?.PlaybackStatus==Status.Playing);
            if(next!=selected){
                request?.Cancel();
                selected=next;revision++;actionId++;Busy=false;Song=new();metadata=true;
            }
            Access=next==0?"no sessions":"connected";
            if(Active is not {} source){Song=new();app.Notify();return;}
            var info=source.GetPlaybackInfo();
            var buttons=info?.Controls;
            var t=source.GetTimelineProperties();
            bool live=info?.PlaybackStatus==Status.Playing;
            double duration=Math.Max(0,(t.EndTime-t.StartTime).TotalSeconds);
            double rate=info?.PlaybackRate??1;
            double pos=(t.Position-t.StartTime).TotalSeconds;
            var lag=(DateTimeOffset.UtcNow-t.LastUpdatedTime).TotalSeconds;
            if(live && lag>0 && lag<86400)pos+=lag*rate;
            Song=Song with{Playing=live,Source=next,Toggle=buttons?.IsPlayPauseToggleEnabled==true ||
                (live?buttons?.IsPauseEnabled:buttons?.IsPlayEnabled)==true,
                Previous=buttons?.IsPreviousEnabled==true,Next=buttons?.IsNextEnabled==true,
                Seek=buttons?.IsPlaybackPositionEnabled==true&&duration>0,
                Length=duration,Position=pos,Rate=rate,Stamp=Environment.TickCount64};
            if(metadata || Song.Title is "No active player" or "Media unavailable"){
                Song=Song with{Title=Name(source),Artist="Media session",Cover=null};
                ReadDetails(source,++metadataRevision);
            }
            app.Notify();
        }catch(UnauthorizedAccessException){Unavailable(true);}
        catch(Exception){Unavailable();}
    }
    async void ReadDetails(Session s,int generation)
    {
        request?.Cancel();
        using var pending=new CancellationTokenSource(TimeSpan.FromSeconds(6));
        request=pending;
        bool CurrentRequest()=>!disposed && !pending.IsCancellationRequested && generation==metadataRevision && Active==s;
        try{
            var props=await s.TryGetMediaPropertiesAsync().AsTask(pending.Token);
            if(!CurrentRequest()||props==null)return;
            Song=Song with{Title=string.IsNullOrWhiteSpace(props.Title)?Name(s):props.Title,
                Artist=string.IsNullOrWhiteSpace(props.Artist)?Name(s):props.Artist};
            app.Notify();
            if(props.Thumbnail==null)return;
            using var input=await props.Thumbnail.OpenReadAsync().AsTask(pending.Token);
            var length=input.Size;
            if(!CurrentRequest()||length is 0 or > 4194304)return;
            using var reader=new DataReader(input.GetInputStreamAt(0));
            uint count=await reader.LoadAsync((uint)length).AsTask(pending.Token);
            if(!CurrentRequest()||count!=length)return;
            var bytes=new byte[count];reader.ReadBytes(bytes);
            var art=await Task.Run(()=>{
                using var stream=new System.IO.MemoryStream(bytes);
                var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
                b.DecodePixelWidth=168;b.DecodePixelHeight=168;b.StreamSource=stream;b.EndInit();
                // Detach the small surface from the encoded buffer and its decoder.
                var format=PixelFormats.Pbgra32;
                var decoded=new FormatConvertedBitmap(b,format,null,0);
                var pixels=new byte[168*168*4];
                decoded.CopyPixels(pixels,168*4,0);
                var result=BitmapSource.Create(168,168,96,96,format,null,pixels,168*4);
                result.Freeze();return result;
            },pending.Token);
            if(CurrentRequest()){Song=Song with{Cover=art};app.Notify();}
        }catch(Exception){ /* Optional metadata. Transport controls remain usable. */ }
        finally{if(request==pending)request=null;}
    }
    internal async void Command(int step,double? seconds=null)
    {
        if(disposed || Busy || Active is not {} s || Song.Source!=selected)return;
        if(seconds.HasValue?!Song.Seek:step switch{0=>!Song.Toggle,<0=>!Song.Previous,_=>!Song.Next})return;
        int version=revision,id=++actionId;
        Busy=true;app.Notify();
        try{
            var action=seconds.HasValue?s.TryChangePlaybackPositionAsync((s.GetTimelineProperties().StartTime+
                TimeSpan.FromSeconds(Math.Clamp(seconds.Value,0,Song.Length))).Ticks):
                step<0?s.TrySkipPreviousAsync():step>0?s.TrySkipNextAsync():
                s.GetPlaybackInfo().Controls.IsPlayPauseToggleEnabled?s.TryTogglePlayPauseAsync():
                Song.Playing?s.TryPauseAsync():s.TryPlayAsync();
            if(!await action.AsTask().WaitAsync(TimeSpan.FromSeconds(4)))throw new InvalidOperationException();
        }catch(Exception){if(!disposed && version==revision)app.Send(Signal.Problem,"Player declined command");}
        finally{if(!disposed && actionId==id){Busy=false;Refresh(false);}}
    }
    public void Dispose()
    {
        disposed=true;revision++;metadataRevision++;actionId++;request?.Cancel();
        try{if(manager!=null){manager.CurrentSessionChanged-=Current;manager.SessionsChanged-=Sessions;}}catch(Exception){}
        foreach(var s in sessions.Values)Detach(s);
        sessions.Clear();Sources=[];Song=new();
    }
}
