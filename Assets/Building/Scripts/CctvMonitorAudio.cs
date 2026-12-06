using UnityEngine;

[DefaultExecutionOrder(520)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CctvMonitor))]
public sealed class CctvMonitorAudio : MonoBehaviour
{
    [Range(0,1)] public float normalVolume=.09f;
    [Range(0,1)] public float brokenVolume=.18f;
    [Tooltip("CCTV buzz reaches silence at this distance, and is always muted outside 1F.")]
    [Range(1,6)] public float audibleDistance=4;
    float firstFloorBaseY, floorGain=1;
    CctvMonitor monitor;
    AudioSource voice;
    AudioClip normal,broke;

    void Awake()
    {
        monitor=GetComponent<CctvMonitor>();
        for(var parent=transform;parent!=null;parent=parent.parent)
            if(parent.name=="Apartment"){firstFloorBaseY=parent.position.y;break;}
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
        voice.rolloffMode=AudioRolloffMode.Linear;
        voice.minDistance=.65f;
        voice.maxDistance=audibleDistance;
        voice.reverbZoneMix=0;
        voice.mute=true;
        GameOptions.Route(voice,"Ambient");
    }

    void LateUpdate()
    {
        if(monitor.screen!=null)voice.transform.position=monitor.screen.bounds.center;
        voice.maxDistance=Mathf.Max(1,audibleDistance);
        var camera=Camera.main;
        var listener=camera!=null?camera.GetComponent<AudioListener>():null;
        floorGain=listener!=null&&listener.isActiveAndEnabled
            ?FirstFloorGain(listener.transform.position.y-firstFloorBaseY):0;
        // Mute immediately at the floor/range boundary; a volume fade alone could leak upstairs.
        voice.mute=floorGain<=0||listener==null||
            Vector3.Distance(listener.transform.position,voice.transform.position)>=voice.maxDistance;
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
        voice.volume=Mathf.MoveTowards(voice.volume,(broken?brokenVolume:normalVolume)*floorGain,dt);
    }

    internal static float FirstFloorGain(float listenerHeight)
    {
        // Apartment floors are 2.9 m apart. Fade within 1F, then silence both upper floors and B1.
        float edge=Mathf.Min(listenerHeight,2.9f-listenerHeight);
        return Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.35f));
    }

    void OnDisable(){if(voice!=null){voice.Stop();voice.volume=0;}}
}
