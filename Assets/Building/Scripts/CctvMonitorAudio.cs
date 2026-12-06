using UnityEngine;

[DefaultExecutionOrder(520)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CctvMonitor))]
public sealed class CctvMonitorAudio : MonoBehaviour
{
    [Range(0,1)] public float normalVolume=.09f;
    [Range(0,1)] public float brokenVolume=.18f;
    CctvMonitor monitor;
    AudioSource voice;
    AudioClip normal,broke;

    void Awake()
    {
        monitor=GetComponent<CctvMonitor>();
        normal=Resources.Load<AudioClip>("Audio/CCTV Normal Buzz");
        broke=Resources.Load<AudioClip>("Audio/CCTV Broken");
        var root=new GameObject("CCTV cabinet buzz");
        root.transform.SetParent(transform,false);
        voice=root.AddComponent<AudioSource>();
        voice.playOnAwake=false;
        voice.loop=true;
        voice.volume=0;
        voice.spatialBlend=1;
        voice.spread=0;
        voice.dopplerLevel=0;
        voice.rolloffMode=AudioRolloffMode.Logarithmic;
        voice.minDistance=.65f;
        voice.maxDistance=8;
        GameOptions.Route(voice,"Ambient");
    }

    void LateUpdate()
    {
        if(monitor.screen!=null)voice.transform.position=monitor.screen.bounds.center;
        if(GameShell.Paused||AudioListener.pause)return;
        var channels=monitor.system!=null?monitor.system.channels:null;
        var channel=channels!=null&&channels.Length>0?channels[Mathf.Clamp(monitor.ChannelIndex,0,channels.Length-1)]:null;
        bool powered=monitor.AudioPowered;
        bool broken=channel==null||!channel.Powered||channel.scriptedSignalLoss;
        Advance(powered,broken,Time.unscaledDeltaTime);
    }

    internal void Advance(bool powered,bool broken,float dt)
    {
        if(voice==null||dt<=0)return;
        var requested=powered?(broken?broke:normal):null;
        // A single loop switches at silence, so normal and broken recordings never stack.
        if(voice.clip!=requested)
        {
            voice.volume=Mathf.MoveTowards(voice.volume,0,dt*2);
            if(voice.volume>0)return;
            voice.Stop();
            voice.clip=requested;
        }
        if(requested==null)return;
        if(!voice.isPlaying)voice.Play();
        voice.volume=Mathf.MoveTowards(voice.volume,broken?brokenVolume:normalVolume,dt);
    }

    void OnDisable(){if(voice!=null){voice.Stop();voice.volume=0;}}
}
