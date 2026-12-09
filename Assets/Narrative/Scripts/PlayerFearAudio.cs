using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random=UnityEngine.Random;

[DisallowMultipleComponent]
public sealed class PlayerFearAudio : MonoBehaviour
{
    public enum Reaction { Surprise, Startle, Jumpscare, Terror, Pursuit, NearMiss, Recovery, Distress }
    public enum Context { None, Telephone, Fluorescent, Footsteps, Washer, Alley, Elevator, Mirror, Outage,
        LowerLanding, Basement, RoomZero, Ito, Ceiling404, Double, Camera, Gallery, Window, Protection, Escape, Yuri }
    [Flags] public enum Channels { Voice=1, Recoil=2, Phone=4, Breathing=8, Heartbeat=16, Caption=32, All=63 }

    readonly struct Profile
    {
        internal readonly int priority;
        internal readonly float fear, recovery, recoil, chance, gain;
        internal Profile(int priority,float fear,float recovery,float recoil,float chance,float gain)
        {
            this.priority=priority;this.fear=fear;this.recovery=recovery;
            this.recoil=recoil;this.chance=chance;this.gain=gain;
        }
    }

    static readonly Profile[] Profiles={
        new(1,.18f,2,.18f,.37f,.19f),
        new(2,.36f,4,.45f,.64f,.25f),
        new(3,.65f,6,.78f,.82f,.29f),
        new(5,.91f,9,1,.92f,.34f),
        new(4,.77f,6,.34f,1,.29f),
        new(3,.70f,6,.52f,.84f,.27f),
        new(2,.52f,7,0,.24f,.19f),
        new(4,.78f,10,.14f,.69f,.24f)
    };
    static readonly string[][] Lines={
        new[]{"Huh?","What was that?","Jesus..."},
        new[]{"Shit!","Goddammit.","Something's wrong."},
        new[]{"Fuck!","Oh my God.","What the hell was that?"},
        new[]{"No, no, no.","Get away from me!","Please..."},
        new[]{"Fuck, fuck, fuck.","Come on.","Get away!"},
        new[]{"Jesus Christ.","That was close.","Shit..."},
        new[]{"Holy shit...","Okay. Okay.","I can't keep doing this."},
        new[]{"Please... just leave me alone.","I can't fucking do this anymore.","I just want to go home."}
    };

    [Header("Timing")]
    [Min(.25f)] public float reactionCooldown=2.2f;
    [Min(.25f)] public float captionCooldown=16;
    [Min(.25f)] public float nearMissCooldown=9;
    [Range(0,1)] public float heartbeatVolume=1;

    static PlayerFearAudio active;
    AudioSource voice,heart;
    AudioClip[] gasps,sharpGasps,cries,breaths;
    AudioClip lastClip;
    StoryDirector story;
    NightState state;
    UnityEngine.Object pursuer;
    float pursuitUntil,evadedAt,nearMissAt,closestDanger;
    float fear,decay=1,breathAt,voiceAt,captionAt,beatUntil,beatStrength;
    float reactionAt=-100, captionDue, captionExpires;
    int reactionPriority,voicePriority,reactionFrame;
    float cameraKick,phoneKick,motionTime;
    string pendingCaption,lastCaption;
    bool breathingVoice;
    Channels channels=Channels.All;

    internal static float Stress=>active!=null&&active.CanReact?active.fear:0;
    internal static Vector3 CameraFlinch=>active!=null?
        new Vector3(0,.005f,-.024f)*active.Motion(active.cameraKick):Vector3.zero;
    internal static float PhoneFlinch=>active!=null?active.Motion(active.phoneKick):0;
    float Now=>Time.unscaledTime;
    int Night=>Mathf.Clamp(state?.night??1,1,7);
    bool CanReact=>story!=null&&story.Running&&!story.Opening&&!story.FatalSequenceActive&&!GameTransitions.Busy&&
        !GameShell.Paused&&Time.timeScale>0&&story.CurrentId!="home"&&InteractionScanner.Active is { } player&&
        !player.menuOpen;
    bool Quiet=>story.Dialogue?.AllowsFearReaction==true&&story.Presentation?.Busy!=true;
    bool AllowsAudio=>story.Dialogue?.AllowsFearAudio==true&&story.Presentation?.Busy!=true;

    void Awake()
    {
        story=GetComponent<StoryDirector>();
        voice=MakeSource("Aki gasps and breathing","Dialogue");
        heart=MakeSource("Aki heartbeat","Effects");
        heart.clip=Resources.Load<AudioClip>("Audio/Heartbeat");
        heart.loop=true;
        gasps=Load("Gasp",3);
        sharpGasps=Load("Sharp Gasp",2);
        cries=Load("Cry",2);
        breaths=Load("Breath",3);
        ResetReaction();
    }

    static AudioClip[] Load(string label,int count)
    {
        var clips=new System.Collections.Generic.List<AudioClip>(count);
        for(int i=1;i<=count;i++)
        {
            var clip=Resources.Load<AudioClip>($"Audio/Aki Reactions/{label} {i}");
            if(clip!=null)clips.Add(clip);
        }
        return clips.ToArray();
    }

    AudioSource MakeSource(string label,string bus)
    {
        var root=new GameObject(label);
        root.transform.SetParent(transform,false);
        var source=root.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.volume=0;
        source.spatialBlend=0;
        source.reverbZoneMix=0;
        GameOptions.Route(source,bus,"Effects");
        return source;
    }

    void OnEnable(){active=this;SceneManager.sceneLoaded+=SceneLoaded;}
    void OnDisable()
    {
        SceneManager.sceneLoaded-=SceneLoaded;
        ResetReaction();
        if(active==this)active=null;
    }
    void SceneLoaded(Scene scene,LoadSceneMode mode){if(mode!=LoadSceneMode.Additive)ResetReaction();}

    void ResetReaction()
    {
        if(voice!=null){voice.Stop();voice.volume=0;}
        if(heart!=null){heart.Stop();heart.volume=0;}
        state=story!=null?story.state:null;
        fear=cameraKick=phoneKick=pursuitUntil=evadedAt=nearMissAt=closestDanger=beatUntil=beatStrength=0;
        breathAt=voiceAt=captionAt=captionDue=captionExpires=0;
        reactionAt=-100;
        motionTime=.33f;
        reactionPriority=voicePriority=0;
        pursuer=null;
        pendingCaption=lastCaption=null;
        lastClip=null;
        breathingVoice=false;
        channels=Channels.All;
        if(story!=null)story.Dialogue?.ClearFearCaption();
#if UNITY_EDITOR
        preview=null;
#endif
    }

    internal static void Scare()
    {
        if(Random.value<.54f)React(Reaction.Startle);
    }
    internal static void React(Reaction reaction,Context context=Context.None,bool handset=false)
    {
        if(active!=null)active.Trigger(reaction,context,handset);
    }

    internal static void ReactToCue(string cue)
    {
        switch(cue)
        {
            case "The CRT signal drifts": case "Infant behind 402": case "Crying beyond residential door":
                React(Reaction.Surprise);break;
            case "Shutter buckles inward": case "Vending circuit overload": case "Pressure across the office glass":
            case "Presence inside the 4F feed": case "The office feed comes too close": case "Crying close behind":
            case "Impact behind door": case "Mailbox latch": case "Impact inside the elevator":
            case "Heavy movement above the cabin": case "Cabinet impact": case "Stairwell metal slam":
            case "Something at the cabin doors": case "Something close in the dark": case "Po beside Aki":
            case "Nearby thunder strike": case "Vending machine strikes pavement":
                React(Reaction.Startle);break;
            case "Crying behind Aki": React(Reaction.Distress,Context.Yuri);break;
        }
    }

    internal static void CloseScare(CloseRangeScares.Shot shot,bool full,bool handset,bool impactAudible)
    {
        if(active==null)return;
        Context context=shot switch
        {
            CloseRangeScares.Shot.Camera=>Context.Camera, CloseRangeScares.Shot.Gallery=>Context.Gallery,
            CloseRangeScares.Shot.Mirror or CloseRangeScares.Shot.Reflection=>Context.Mirror,
            CloseRangeScares.Shot.Washer=>Context.Washer,CloseRangeScares.Shot.Double=>Context.Double,
            CloseRangeScares.Shot.Ito=>Context.Ito,CloseRangeScares.Shot.Glass=>Context.Window,
            CloseRangeScares.Shot.Elevator or CloseRangeScares.Shot.Overhead=>Context.Elevator,_=>Context.None
        };
        var reaction=shot is CloseRangeScares.Shot.Face or CloseRangeScares.Shot.Crawl?Reaction.Terror:
            full||handset?Reaction.Jumpscare:Reaction.Startle;
#if UNITY_EDITOR
        if(active.TryCombinedPreview(handset))return;
        if(!impactAudible&&active.story.IsDevelopmentPreview&&
           active.story.DevelopmentEvent?.StartsWith(CloseRangeScares.PreviewPrefix,StringComparison.Ordinal)==true)
            return;
#endif
        active.Trigger(reaction,context,handset,scream:shot!=CloseRangeScares.Shot.Dark,withImpact:true);
    }

    bool Trigger(Reaction reaction,Context context,bool handset=false,bool scream=true,bool previewing=false,
        int variation=-1,bool withImpact=false)
    {
        if(state!=story.state)ResetReaction();
        if(!CanReact)return false;
        var profile=Profiles[(int)reaction];
        float age=Now-reactionAt;
        if(!previewing&&age<.48f&&reactionPriority>=profile.priority)return false;
        if(!previewing&&context==Context.None&&reaction is not (Reaction.NearMiss or Reaction.Recovery)&&
           age<reactionCooldown&&profile.priority<=reactionPriority)return false;
        reactionAt=Now;
        reactionPriority=profile.priority;
        var available=previewing?channels:Channels.All;
        if((available&Channels.Breathing)!=0)
        {
            float intensity=profile.fear*Mathf.Lerp(.76f,1, (Night-1)/6f);
            float falloff=intensity/Mathf.Max(.5f,profile.recovery);
            decay=intensity>=fear?falloff:Mathf.Min(falloff,decay);
            fear=Mathf.Max(fear,intensity);
        }
        if((available&Channels.Heartbeat)!=0&&(profile.fear>=.60f||previewing))
        {
            beatUntil=Mathf.Max(beatUntil,Now+(reaction==Reaction.Terror?6:3.8f));
            beatStrength=Mathf.Max(beatStrength,Mathf.Max(.34f,profile.fear*.75f));
        }
        reactionFrame=Time.frameCount;
        motionTime=0;
        cameraKick=(available&Channels.Recoil)!=0?profile.recoil*(handset?.53f:1):0;
        phoneKick=(available&Channels.Phone)!=0&&handset?Mathf.Max(.48f,profile.recoil):0;
        if(AllowsAudio&&(available&Channels.Voice)!=0&&(previewing||Random.value<profile.chance)&&
           (previewing||Now>=voiceAt||profile.priority>voicePriority&&voice.isPlaying&&age>=.08f||
            reaction==Reaction.NearMiss&&age>=.75f&&(!voice.isPlaying||breathingVoice)))
        {
            bool cry=scream&&Night>=3&&(reaction==Reaction.Terror||reaction==Reaction.Jumpscare&&Night>=5)&&
                (previewing||Random.value<(reaction==Reaction.Terror?.46f:.15f));
            var pool=cry?cries:profile.priority>=3?sharpGasps:gasps;
            PlayVoice(pool,profile.gain*(withImpact?.74f:1),profile.priority,false,variation);
        }
        if((available&Channels.Caption)!=0&&Quiet&&pursuer==null&&
           (previewing||(context!=Context.None||reaction==Reaction.Recovery)&&Now>=captionAt&&
            Random.value<CaptionChance(reaction)))
        {
            pendingCaption=PickCaption(reaction,context,variation);
            captionDue=Now+.48f;
            captionExpires=Now+1;
        }
        return true;
    }

    static float CaptionChance(Reaction reaction)=>reaction switch
    {
        Reaction.Distress=>.62f,Reaction.Recovery=>.43f,Reaction.Surprise=>.13f,Reaction.Pursuit=>.17f,_=>.25f
    };

    string PickCaption(Reaction reaction,Context context,int variation)
    {
        string authored=context switch
        {
            Context.Telephone=>"Was that breathing?",
            Context.Fluorescent=>"Jesus, that was loud.",
            Context.Footsteps=>"Those aren't mine.",
            Context.Washer=>"I unplugged it.",
            Context.Alley=>"How tall was she?",
            Context.Elevator=>"Why did it stop?",
            Context.Mirror=>"That's not me.",
            Context.Outage=>"What just went out?",
            Context.LowerLanding=>"What floor is this?",
            Context.RoomZero=>"That door wasn't there.",
            Context.Ito=>"Ito... what the fuck?",
            Context.Ceiling404=>"It's on the ceiling.",
            Context.Double=>"That's my face.",
            Context.Camera or Context.Gallery=>"That wasn't there a second ago.",
            Context.Window=>"She's right there.",
            Context.Protection=>"Oh God. She's here.",
            Context.Yuri=>Night>=6?"Yuri? That's not you, is it?":"Yuri... where did you go?",
            Context.Escape or Context.Basement=>"Come on, Aki.",
            _=>null
        };
        if(variation<0&&authored!=null&&authored!=lastCaption&&Random.value<.68f)return authored;
        var options=Lines[(int)reaction];
        int index=variation<0?Random.Range(0,options.Length):variation%options.Length;
        if(options[index]==lastCaption)index=(index+1)%options.Length;
        return options[index];
    }

    void PlayVoice(AudioClip[] pool,float gain,int priority,bool breath,int variation=-1)
    {
        if(pool.Length==0)return;
        int i=variation<0?Random.Range(0,pool.Length):variation%pool.Length;
        if(variation<0&&pool.Length>1&&pool[i]==lastClip)i=(i+Random.Range(1,pool.Length))%pool.Length;
        voice.Stop();
        voice.clip=lastClip=pool[i];
        voice.volume=Mathf.Clamp01(gain*Mathf.Lerp(.77f,1,(Night-1)/6f));
        voice.pitch=Mathf.Lerp(1.04f,.96f,(Night-1)/6f)+Random.Range(-.025f,.025f);
        voicePriority=priority;
        breathingVoice=breath;
        voice.Play();
        if(!breath)voiceAt=Now+reactionCooldown+(Night<=2?.7f:0);
    }

    float Motion(float gain)
    {
        if(gain<=0||!CanReact||GameOptions.Current.disableWalkingMotion||
           InteractionScanner.Active is not { } player||player.documentOpen||player.cutscenePlaying)return 0;
        float t=motionTime/.33f;
        return t is >=0 and <1?gain*Mathf.Clamp01(GameOptions.Current.shake)*
            Mathf.Lerp(.35f,1,Mathf.SmoothStep(0,1,t/.18f))*Mathf.Pow(1-t,2):0;
    }

    internal static void TrackPursuit(UnityEngine.Object source,float distance,bool sight,Context context)
    {
        if(active!=null)active.UpdatePursuit(source,distance,sight,context);
    }

    internal static void EndPursuit(UnityEngine.Object source)
    {
        if(active!=null&&active.pursuer==source)active.pursuitUntil=active.Now;
    }

    void UpdatePursuit(UnityEngine.Object source,float distance,bool sight,Context context)
    {
        if(state!=story.state)ResetReaction();
        if(!CanReact||source==null)return;
        bool first=pursuer!=source||Now-pursuitUntil>1.35f;
        pursuer=source;
        pursuitUntil=Now+.30f;
        evadedAt=0;
        if(first)
        {
            closestDanger=0;
            nearMissAt=Now+.6f;
            Trigger(Reaction.Pursuit,context);
        }
        float proximity=sight?1-Mathf.InverseLerp(1.3f,7f,distance):0;
        fear=Mathf.Max(fear,Mathf.Lerp(.38f,.87f,proximity));
        decay=.13f;
        beatUntil=Mathf.Max(beatUntil,Now+1.2f);
        beatStrength=Mathf.Max(beatStrength,.34f+proximity*.34f);
        if(sight&&distance<1.95f)closestDanger=Now+.95f;
        if(closestDanger>Now&&distance>2.05f&&Now>=nearMissAt)
        {
            closestDanger=0;nearMissAt=Now+nearMissCooldown;
            Trigger(Reaction.NearMiss,Context.None);
        }
    }

    void LateUpdate()
    {
        if(state!=story.state)ResetReaction();
        if(GameShell.Paused||AudioListener.pause)
        {
            Silence();
            pendingCaption=null;
            cameraKick=phoneKick=0;
            return;
        }
        if(!CanReact)
        {
            if(fear>0||pursuer!=null||heart.isPlaying||voice.isPlaying||pendingCaption!=null||cameraKick>0||phoneKick>0)
                ResetReaction();
            return;
        }
#if UNITY_EDITOR
        TickPreview();
#endif
        if(motionTime<.33f&&Time.frameCount!=reactionFrame)
            motionTime+=Mathf.Min(.075f,Time.unscaledDeltaTime);
        float dt=Time.deltaTime;
        fear=Mathf.Max(0,fear-dt*decay);
        if(pursuer!=null&&Now>pursuitUntil)
        {
            if(evadedAt==0)evadedAt=Now+1.55f;
            if(Now>=evadedAt)
            {
                pursuer=null;
                Trigger(Reaction.Recovery,Context.None);
            }
        }
        if(!Quiet)pendingCaption=null;
        if(!AllowsAudio)
        {
            Silence();
            return;
        }
        if(pendingCaption!=null&&Now>=captionDue)
        {
            if(Now<=captionExpires&&story.Dialogue.TryFearCaption(pendingCaption))
            {
                lastCaption=pendingCaption;
                captionAt=Now+captionCooldown;
            }
            pendingCaption=null;
        }
        float target=Now<beatUntil?beatStrength*heartbeatVolume*.42f:0;
        heart.volume=Mathf.MoveTowards(heart.volume,target,dt*(target>heart.volume?1.4f:.32f));
        if(target>0&&heart.clip!=null&&!heart.isPlaying)heart.Play();
        if(target==0&&heart.volume==0&&heart.isPlaying){heart.Stop();beatStrength=0;}
        var walker=InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>();
        float exertion=walker!=null&&walker.Sprinting&&walker.GroundVelocity.sqrMagnitude>4?walker.Exertion:0;
        float urgency=Mathf.Max(fear,exertion*.62f);
        if(Quiet&&urgency>.28f&&Now>=breathAt&&!voice.isPlaying)
        {
            float volume=Mathf.Max(fear*.26f,exertion*.17f);
            PlayVoice(breaths,volume,0,true);
            breathAt=Now+(voice.clip!=null?voice.clip.length:1)+Mathf.Lerp(1.40f,.13f,urgency);
        }
        if(breathingVoice&&voice.isPlaying&&urgency<=.28f)
            voice.volume=Mathf.MoveTowards(voice.volume,0,dt*.6f);
    }

    void Silence()
    {
        if(voice.isPlaying)voice.Stop();
        if(heart.isPlaying)heart.Stop();
        heart.volume=0;
        story.Dialogue?.ClearFearCaption();
    }

#if UNITY_EDITOR
    public const string PreviewId="AKI-REACTIONS";
    sealed class Preview
    {
        internal Reaction reaction;
        internal Context context;
        internal int variation;
        internal bool handset,combined;
        internal float readyAt,deadline;
        internal PhoneControls phone;
    }
    Preview preview;

    internal void ConfigurePreview(int stage,bool combined=false)
    {
        if(state!=story.state)ResetReaction();
        channels=(Channels)UnityEditor.SessionState.GetInt(PreviewId+".channels",(int)Channels.All);
        preview=new Preview
        {
            reaction=(Reaction)Mathf.Clamp(stage,0,Profiles.Length-1),
            context=(Context)UnityEditor.SessionState.GetInt(PreviewId+".context",0),
            variation=UnityEditor.SessionState.GetInt(PreviewId+".variation",-1),
            handset=UnityEditor.SessionState.GetBool(PreviewId+".phone",false)||channels==Channels.Phone,
            combined=combined,readyAt=Now+.3f,deadline=Now+3f
        };
    }

    bool TryCombinedPreview(bool handset)
    {
        if(preview==null||!preview.combined)return false;
        var request=preview;
        preview=null;
        Trigger(request.reaction,request.context,handset,previewing:true,variation:request.variation,withImpact:true);
        return true;
    }

    void TickPreview()
    {
        if(preview==null||preview.combined||Now<preview.readyAt)return;
        var request=preview;
        if(!Quiet&&Now<request.deadline)return;
        if(request.handset&&request.phone==null)
        {
            request.phone=InteractionScanner.Active.GetComponentInChildren<PhoneControls>(true);
            if(request.phone!=null)
            {
                request.phone.SetOpen(true);
                request.phone.applications.Open(PhoneApplications.Page.Camera);
                request.readyAt=Now+.5f;
                return;
            }
        }
        preview=null;
        Trigger(request.reaction,request.context,request.handset,previewing:true,variation:request.variation);
    }
#endif
}
