using System;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace OpenNotch;

internal sealed class Audio(App app):IMMNotificationClient, IDisposable
{
    MMDeviceEnumerator? endpoints;
    MMDevice? device;
    AudioEndpointVolumeNotificationDelegate? handler;
    bool disposed;
    int generation;
    internal bool Ready=>device!=null;
    internal int Level {get;private set;}
    internal bool Muted {get;private set;}
    internal string Label=>!Ready?"Audio unavailable":Muted?"Muted":$"Volume  {Level}%";
    internal void Start()
    {
        try{endpoints=new();endpoints.RegisterEndpointNotificationCallback(this);Bind();}
        catch(Exception){Disconnect();}
    }
    void Disconnect()
    {
        generation++;
        if(device!=null){
            try{if(handler!=null)device.AudioEndpointVolume.OnVolumeNotification-=handler;}catch(Exception){}
            device.Dispose();device=null;
        }
    }
    internal void Bind()
    {
        if(disposed || endpoints==null)return;
        Disconnect();
        try{
            device=endpoints.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
            var volume=device.AudioEndpointVolume;
            var mark=generation;
            handler=data=>{
                int level=(int)Math.Round(data.MasterVolume*100);
                bool muted=data.Muted;
                app.Dispatcher.InvokeAsync(()=>{
                    if(disposed || mark!=generation || (Level==level && Muted==muted))return;
                    Level=level;Muted=muted;
                    app.Send(Signal.Volume,Label);
                    app.Notify();
                });
            };
            volume.OnVolumeNotification+=handler;
            Level=(int)Math.Round(volume.MasterVolumeLevelScalar*100); Muted=volume.Mute;
        }catch(Exception){Disconnect();}
        app.Notify();
    }
    internal void Set(int? level)
    {
        if(device==null)return;
        try{
            if(level is {} value)device.AudioEndpointVolume.MasterVolumeLevelScalar=Math.Clamp(value,0,100)/100f;
            else device.AudioEndpointVolume.Mute=!Muted;
        }catch(Exception){Bind();app.Send(Signal.Problem,"Audio output changed");}
    }
    public void OnDefaultDeviceChanged(DataFlow flow,Role role,string id)
    {if(flow==DataFlow.Render && role==Role.Multimedia)app.Dispatcher.InvokeAsync(Bind);}
    public void OnDeviceStateChanged(string id,DeviceState state){}
    public void OnDeviceAdded(string id){}
    public void OnDeviceRemoved(string id){}
    public void OnPropertyValueChanged(string id,PropertyKey key){}
    public void Dispose()
    {
        disposed=true;Disconnect();
        try{endpoints?.UnregisterEndpointNotificationCallback(this);}catch(Exception){}
        endpoints?.Dispose();
    }
}
