using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class PlayerFearAudio : MonoBehaviour
{
    [Header("Voice reactions")]
    [Range(0,1)] public float whimperVolume=.18f;
    public Vector2 blackoutWhimperInterval=new Vector2(12,22);
    [Header("Heartbeat")]
    [Range(0,1)] public float heartbeatVolume=1f;
    [Min(.1f)] public float heartbeatFadeIn=1.2f;
    [Min(0)] public float heartbeatLinger=6;
    [Min(.1f)] public float heartbeatFadeOut=8;
    AudioSource voice,heart,exertion;
    AudioClip whimper;
    NightState state;
    float elapsed,holdUntil,nextWhimper,scareUntil,voiceCooldown;
    bool hadPresence,hadBlackout;

    void Awake()
    {
        whimper=Resources.Load<AudioClip>("Audio/Female Whimper");
        voice=MakeSource("Aki voice reactions",1);
        heart=MakeSource("Aki heartbeat",0);
        heart.clip=Resources.Load<AudioClip>("Audio/Heartbeat");
        heart.loop=true;
        exertion=MakeSource("Aki sprint breathing",0);
        exertion.clip=whimper;
        ResetAudio();
    }

    AudioSource MakeSource(string title,float spatial)
    {
        var root=new GameObject(title);root.transform.SetParent(transform,false);
        var source=root.AddComponent<AudioSource>();
        source.playOnAwake=false;source.volume=0;source.spatialBlend=spatial;
        source.dopplerLevel=0;source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=.8f;source.maxDistance=5;source.reverbZoneMix=0;
        GameOptions.Route(source,"Effects");
        return source;
    }

    void OnEnable(){SceneManager.sceneLoaded+=SceneLoaded;}
    void OnDisable(){SceneManager.sceneLoaded-=SceneLoaded;ResetAudio();}
    void SceneLoaded(Scene scene,LoadSceneMode mode){ResetAudio();}
    void ResetAudio()
    {
        if(voice!=null){voice.volume=0;voice.Stop();}
        if(heart!=null){heart.volume=0;heart.Stop();}
        if(exertion!=null){exertion.volume=0;exertion.Stop();}
        elapsed=holdUntil=nextExertion=0;
        nextWhimper=float.PositiveInfinity;scareUntil=voiceCooldown=0;
        hadPresence=hadBlackout=false;
    }
    static float Interval(Vector2 range)=>Random.Range(Mathf.Max(1,range.x),Mathf.Max(Mathf.Max(1,range.x),range.y));

    internal static void Scare()
    {
        var story=StoryDirector.Active;
        if(story==null||!story.Running||story.Opening||GameShell.Paused||GameTransitions.Busy)return;
        story.GetComponent<PlayerFearAudio>()?.QueueScare();
    }
    internal void QueueScare()
    {
        if(voice.isPlaying||elapsed<voiceCooldown)return;
        scareUntil=elapsed+8;
    }

    internal static void ReactToCue(string cue)
    {
        switch(cue)
        {
            case "Shutter buckles inward": case "Vending circuit overload":
            case "Pressure across the office glass": case "The CRT signal drifts":
            case "Presence inside the 4F feed": case "The office feed comes too close":
            case "Crying beyond residential door": case "Infant behind 402": case "Crying close behind": case "Impact behind door": case "Mailbox latch":
            case "Impact inside the elevator": case "Heavy movement above the cabin":
            case "Cabinet impact": case "Stairwell metal slam":
            case "Something at the cabin doors": case "Something close in the dark":
            case "Po beside Aki": case "Nearby thunder strike":
            case "Vending machine strikes pavement": case "Room 503 collapse":
            case "Crying behind Aki": Scare();break;
        }
    }

    void LateUpdate()
    {
        if(GameShell.Paused||AudioListener.pause)return;
        var story=StoryDirector.Active;
        if(story!=null&&state!=story.state){state=story.state;ResetAudio();}
        var view=InteractionScanner.Active?.eyes;
        if(view!=null)voice.transform.position=view.transform.position-view.transform.up*.15f+view.transform.forward*.08f;
        bool playing=story!=null&&story.Running&&!story.Opening&&!GameTransitions.Busy&&view!=null;
        if(!playing)
        {
            hadPresence=hadBlackout=false;holdUntil=scareUntil=0;nextWhimper=float.PositiveInfinity;
            heart.volume=Mathf.MoveTowards(heart.volume,0,Time.unscaledDeltaTime);
            voice.volume=Mathf.MoveTowards(voice.volume,0,Time.unscaledDeltaTime*3);
            if(heart.volume==0&&heart.isPlaying)heart.Stop();
            if(voice.volume==0&&voice.isPlaying)voice.Stop();
            if(exertion.isPlaying)exertion.Stop();
            return;
        }
        bool quiet=story.Dialogue?.CurrentId==null&&story.Presentation?.Busy!=true&&
            !story.FatalSequenceActive&&InteractionScanner.Active?.menuOpen!=true;
        bool blackout=story.ActiveRuleId=="n4.dark"||
            (!BuildingPower.MainSupply&&story.Has("n4.outage"));
        var walker=InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>();
        float fatigue=quiet&&walker!=null?walker.Exertion:0;
        if(!quiet&&exertion.isPlaying)exertion.Stop();
        if(exertion.clip!=null&&fatigue>.42f&&walker!=null&&walker.Sprinting&&!exertion.isPlaying&&elapsed>nextExertion)
        {
            exertion.pitch=.86f+fatigue*.12f;
            exertion.volume=.09f+fatigue*.14f;
            exertion.Play();
            nextExertion=elapsed+Mathf.Max(exertion.clip.length+1,Mathf.Lerp(5,2.2f,fatigue));
        }
        Advance(Time.deltaTime,HasshakuPlacement.AnyPresent,quiet,blackout);
    }

    float nextExertion;

    internal void Advance(float dt,bool presence,bool allowWhimper,bool blackout=false)
    {
        if(dt<=0)return;
        elapsed+=dt;
        if(presence)
        {
            holdUntil=elapsed+heartbeatLinger;
            if(!hadPresence)QueueScare();
        }
        hadPresence=presence;
        bool frightened=presence||elapsed<holdUntil;
        float target=frightened?heartbeatVolume:0;
        if(target>0&&heart.clip!=null&&!heart.isPlaying)heart.Play();
        float speed=Mathf.Max(.01f,heartbeatVolume)/Mathf.Max(.1f,target>heart.volume?heartbeatFadeIn:heartbeatFadeOut);
        heart.volume=Mathf.MoveTowards(heart.volume,target,dt*speed);
        if(target==0&&heart.volume==0&&heart.isPlaying)heart.Stop();

        if(blackout&&!hadBlackout)
        {
            QueueScare();
            nextWhimper=elapsed+Interval(blackoutWhimperInterval);
        }
        hadBlackout=blackout;
        if(!blackout)nextWhimper=float.PositiveInfinity;
        bool react=elapsed<scareUntil;
        bool randomDuringBlackout=blackout&&elapsed>=nextWhimper;
        if(voice.isPlaying||!allowWhimper||whimper==null||elapsed<voiceCooldown||(!react&&!randomDuringBlackout))return;
        voice.clip=whimper;voice.volume=whimperVolume;voice.Play();
        scareUntil=0;voiceCooldown=elapsed+whimper.length+2;
        nextWhimper=blackout?elapsed+Mathf.Max(whimper.length+2,Interval(blackoutWhimperInterval)):float.PositiveInfinity;
    }
}
