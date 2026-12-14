using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(450)]
internal sealed class HorrorEffects : MonoBehaviour
{
    readonly Dictionary<HorrorSensoryStyle,AudioClip> synthesized = new();
    AudioSource voice;
    Volume volume;
    VolumeProfile volumeSettings;
    Vignette vignette;
    ChromaticAberration aberration;
    LensDistortion distortion;
    ColorAdjustments color;
    Coroutine playback;
    Canvas blackout;
    float cinematicTime;
    ConsumptionTendrils tendrils;
    LastHallway lastHallway;
    DeathCinematic deathCinematic;
    static readonly HashSet<string> SeenDeaths = new();
    bool deathPlaying, skipRequested;
    Camera cameraView;
    AlleyStudy.AkiPlayerVisual playerVisual;
    Vector3 eyePosition;
    Quaternion eyeRotation;
    float fieldOfView, priorCutoff, priorResonance;
    bool priorFilterEnabled, ownFilter, priorPostProcessing;
    AudioLowPassFilter muffle;
    bool suspended;
    AudioSource follower;
    AudioClip singleStep;
    AlleyStudy.AkiPlayerVisual gait;
    Vector3 trailDirection;
    float followPhase, followDistance, tail, previousPhase;
    bool noticedFollowing;
    bool wasWalking;
    internal bool CinematicRunning => deathPlaying;
    internal void RequestSkip()=>skipRequested=true;

    public void UpdateSuspension(bool value)
    {
        if (suspended==value)return;
        suspended=value;
        if(value)StopPulse();
    }

    void EnsureFx()
    {
        if(voice==null)
        {
            var source=new GameObject("Psychological sound");
            source.transform.SetParent(transform,false);
            voice=source.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.spatialBlend=.82f;
            voice.minDistance=.7f;
            voice.maxDistance=12;
            GameOptions.Route(voice,"Effects");
        }
        if(volume!=null)return;
        var volumeRoot=new GameObject("Psychological perception");
        volumeRoot.transform.SetParent(transform,false);
        volume=volumeRoot.AddComponent<Volume>();
        volume.isGlobal=true;
        volume.priority=155;
        volumeSettings=ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile=volumeSettings;
        vignette=volumeSettings.Add<Vignette>(true);
        vignette.color.value=new Color(.025f,.025f,.027f);
        vignette.smoothness.value=.72f;
        aberration=volumeSettings.Add<ChromaticAberration>(true);
        distortion=volumeSettings.Add<LensDistortion>(true);
        color=volumeSettings.Add<ColorAdjustments>(true);
        volume.weight=0;
    }

    public void Pulse(HorrorSensoryStyle style,float intensity,float seconds,AudioClip breathing,bool playAudio=true)
    {
        if(suspended||CinematicRunning||seconds<=0||intensity<=0)return;
        StopPulse();
        EnsureFx();
        playback=StartCoroutine(PulseFor(style,intensity,seconds,breathing,playAudio));
    }

    IEnumerator PulseFor(HorrorSensoryStyle style,float intensity,float seconds,AudioClip breathing,bool playAudio)
    {
        var view=InteractionScanner.Active?.eyes;
        bool peripheral=style==HorrorSensoryStyle.PeripheralShadow;
        float side=UnityEngine.Random.value<.5f ? -1 : 1;
        if(view!=null)
        {
            var forward=Vector3.ProjectOnPlane(view.transform.forward,Vector3.up).normalized;
            Vector3 placement=style==HorrorSensoryStyle.Footsteps ? -forward*3.4f+Vector3.down :
                peripheral ? view.transform.right*(side*2.3f)-forward*.65f : .32f*view.transform.right;
            voice.transform.position=AudiblePoint(view.transform.position,placement);
        }
        voice.spatialBlend=style==HorrorSensoryStyle.Footsteps||peripheral ? .96f : .22f;
        NarrativeSfx.RouteIfSpatial(voice);
        bool footsteps=style==HorrorSensoryStyle.Footsteps;
        if(!footsteps&&playAudio)
            voice.PlayOneShot(style==HorrorSensoryStyle.Breath&&breathing!=null?breathing:Sound(style),
                NarrativeSfx.Level(peripheral ? .14f : .20f+intensity*.40f));
        int stepIndex=0;
        float nextStep=.14f;
        for(float time=0; time<seconds; time+=Time.deltaTime)
        {
            // Preserve the three-step scare rhythm using the full supplied recording.
            if(playAudio && footsteps && stepIndex<3 && time>=nextStep)
            {
                var step=Sound(HorrorSensoryStyle.Footsteps);
                float gain=stepIndex==0?1:stepIndex==1?.76f:.43f;
                if(step!=null)voice.PlayOneShot(step,NarrativeSfx.Level((.20f+intensity*.40f)*gain));
                stepIndex++;
                nextStep=stepIndex==1?.77f:1.43f;
            }
            float wave=Mathf.Sin(Mathf.PI*Mathf.Clamp01(time/seconds))*intensity;
            SetPerception(wave,style==HorrorSensoryStyle.Distortion?.70f:.17f);
            if(peripheral)
            {
                float glimpse=Mathf.Sin(Mathf.PI*Mathf.Clamp01((time-.30f)/.52f));
                vignette.center.value=new Vector2(.5f+side*.24f*glimpse,.5f);
                vignette.intensity.value=.16f*wave+.30f*glimpse*intensity;
            }
            yield return null;
        }
        if(volume!=null)volume.weight=0;
        playback=null;
    }

    void SetPerception(float intensity,float shape)
    {
        volume.weight=1;
        vignette.center.value=new Vector2(.5f,.5f);
        vignette.intensity.value=.43f*intensity;
        aberration.intensity.value=.36f*intensity*shape;
        distortion.intensity.value=-.19f*intensity*shape;
        color.saturation.value=-23*intensity;
        color.contrast.value=15*intensity;
    }

    static Vector3 AudiblePoint(Vector3 origin,Vector3 offset)
    {
        if(Physics.Raycast(origin,offset.normalized,out var hit,offset.magnitude,~0,QueryTriggerInteraction.Ignore))
            return origin+offset.normalized*Mathf.Max(.2f,hit.distance-.12f);
        return origin+offset;
    }

    public void BeginFollowing(InteractionScanner scanner)
    {
        EnsureFx();
        if(follower==null)
        {
            var source=new GameObject("Following footsteps");
            source.transform.SetParent(transform,false);
            follower=source.AddComponent<AudioSource>();
            follower.playOnAwake=false;
            follower.spatialBlend=1;
            follower.minDistance=1.25f;
            follower.maxDistance=13;
            NarrativeSfx.Route(follower);
        }
        if(singleStep==null)singleStep=Sound(HorrorSensoryStyle.Footsteps);
        gait=scanner.GetComponent<AlleyStudy.AkiPlayerVisual>();
        trailDirection=Vector3.ProjectOnPlane(scanner.eyes.transform.forward,Vector3.up).normalized;
        if(trailDirection.sqrMagnitude<.01f)trailDirection=scanner.transform.forward;
        followPhase=0;
        followDistance=5.6f;
        noticedFollowing=false;
        previousPhase=gait!=null ? gait.GaitPhase*2 : 0;
        wasWalking=false;
        tail=-1;
        PlayFollowingStep(scanner,.68f);
    }

    public void TickFollowing(InteractionScanner scanner,Vector3 velocity,float travelled,float dt)
    {
        float speed=velocity.magnitude;
        if(speed>.19f)
        {
            trailDirection=Vector3.Slerp(trailDirection,velocity/speed,1-Mathf.Exp(-4*dt));
            float lockIn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,5.5f,travelled));
            followDistance=Mathf.Lerp(5.6f,1.48f,Mathf.Clamp01(travelled/8));
            float beat=gait!=null ? gait.GaitPhase*2 : previousPhase+(1.04f+speed*.33f)*2*dt;
            float beatsElapsed=Mathf.Repeat(beat-previousPhase,1);
            previousPhase=beat;
            float correction=Mathf.DeltaAngle(followPhase*360,(beat-.20f)*360)/360;
            float next=followPhase+Mathf.Lerp(dt*1.58f,beatsElapsed+correction*dt*5,lockIn);
            if(next>=1)
            {
                PlayFollowingStep(scanner,Mathf.Lerp(.63f,.79f,lockIn));
                if(!noticedFollowing&&travelled>1.8f)
                {
                    noticedFollowing=true;
                    PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle,PlayerFearAudio.Context.Footsteps);
                }
            }
            followPhase=Mathf.Repeat(Mathf.Max(0,next),1);
            tail=-1;
            wasWalking=true;
        }
        else
        {
            if(gait!=null)previousPhase=gait.GaitPhase*2;
            // A single late footfall leaves a short pause before the hallway falls quiet.
            if(wasWalking){tail=.32f;wasWalking=false;}
            if(tail>=0 && (tail-=dt)<=0)
            {
                tail=-1;
                PlayFollowingStep(scanner,.70f);
            }
        }
    }

    void PlayFollowingStep(InteractionScanner scanner,float volumeScale)
    {
        var origin=scanner.eyes.transform.position;
        var lateral=Vector3.Cross(Vector3.up,trailDirection)*UnityEngine.Random.Range(-.21f,.21f);
        var position=AudiblePoint(origin,-trailDirection*followDistance+lateral);
        float ground=scanner.transform.position.y;
        if(Physics.Raycast(position,Vector3.down,out var floor,2.8f,~0,QueryTriggerInteraction.Ignore))
            ground=floor.point.y;
        follower.transform.position=new Vector3(position.x,ground+.10f,position.z);
        follower.pitch=UnityEngine.Random.Range(.88f,1.02f);
        follower.PlayOneShot(singleStep,NarrativeSfx.Level(volumeScale));
    }

    public void FollowingScare()
    {
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Footsteps);
        var player=InteractionScanner.Active;
        if(follower==null||player==null)return;
        follower.Stop();
        var origin=player.eyes.transform.position;
        follower.transform.position=AudiblePoint(origin,trailDirection*-.62f+player.transform.right*.40f-Vector3.up*.22f);
        follower.pitch=.78f;
        follower.PlayOneShot(Sound(HorrorSensoryStyle.Distortion),NarrativeSfx.Level(.37f));
    }

    public void SuspendFollowing(bool value)
    {
        if(follower!=null)follower.mute=value;
    }

    public void StopFollowing()
    {
        if(follower!=null)
        {
            follower.Stop();
            follower.mute=false;
        }
        gait=null;
    }

    public void PlayDeath(StoryDirector story,HorrorProfile profile,HorrorEncounter encounter,DeathVariant variant,
        DeathCamera? cameraOverride,Action finished,string attackMotion=null,Vector3? attacker=null)
    {
        StopPulse();
        EnsureFx();
        skipRequested=false;
        deathPlaying=true;
        playback=StartCoroutine(Death(story,profile,encounter,variant,cameraOverride,finished,attackMotion,attacker));
    }

    IEnumerator Death(StoryDirector story,HorrorProfile profile,HorrorEncounter encounter,DeathVariant variant,
        DeathCamera? cameraOverride,Action finished,string attackMotion,Vector3? attacker)
    {
        var scanner=InteractionScanner.Active;
        cameraView=scanner?.eyes;
        story.Presentation.Close();
        story.Presentation.Finish();
        story.Presentation.Restrict(true);
        var phone=FindFirstObjectByType<PhoneControls>();
        if(phone!=null){phone.SetOpen(false);phone.SetFlashlight(false);}
        if(cameraView==null){deathPlaying=false;finished();yield break;}

        var view=cameraView.transform;
        eyePosition=view.localPosition;
        eyeRotation=view.localRotation;
        fieldOfView=cameraView.fieldOfView;
        var cameraData=cameraView.GetUniversalAdditionalCameraData();
        priorPostProcessing=cameraData.renderPostProcessing;
        cameraData.renderPostProcessing=true;
        muffle=cameraView.GetComponent<AudioLowPassFilter>();
        ownFilter=muffle==null;
        if(ownFilter)muffle=cameraView.gameObject.AddComponent<AudioLowPassFilter>();
        priorFilterEnabled=muffle.enabled;
        priorCutoff=muffle.cutoffFrequency;
        priorResonance=muffle.lowpassResonanceQ;
        muffle.cutoffFrequency=20000;
        muffle.enabled=true;
        var body=scanner.GetComponent<CharacterController>();
        playerVisual=scanner.GetComponent<AlleyStudy.AkiPlayerVisual>();
        if(playerVisual!=null)playerVisual.SetCinematicCamera(true);
        var momentum=body!=null?Vector3.ProjectOnPlane(body.velocity,Vector3.up):Vector3.zero;
        blackout=PresentationUI.Canvas(gameObject,1100);
        var shade=PresentationUI.Ink(PresentationUI.Fill("Closing darkness",blackout.transform),null,Color.clear);
        var perspective=cameraOverride??variant.camera;
        bool previouslySeen=SeenDeaths.Contains(variant.id);
        if(previouslySeen)
        {
            var hint=PresentationUI.Rect("Skip death cinematic",blackout.transform,Vector2.right,Vector2.right,
                new Vector2(-190,57),new Vector2(290,36));
            PresentationUI.Text(hint,GameTypography.Current?.regular,"[Space] Skip",24,
                new Color(.73f,.72f,.67f),TextAnchor.MiddleRight);
        }
        bool lastHallwayEncounter=encounter?.id=="n4.dark";
#if UNITY_EDITOR
        lastHallwayEncounter|=story.IsDevelopmentPreview&&story.state.night==4;
#endif
        if(variant.id=="C03"&&lastHallwayEncounter&&perspective==DeathCamera.FirstPerson)
        {
            lastHallway=FindFirstObjectByType<LastHallway>(FindObjectsInactive.Include);
            if(lastHallway!=null)
            {
                voice.spatialBlend=0;
                lastHallway.Begin(cameraView,body,voice);
                float duration=lastHallway.Duration;
                float hallGround=playerVisual!=null?playerVisual.CinematicRig.position.y:0;
                var hallFall=Resources.Load<AnimationClip>("Narrative/Deaths/Aki Fold");
                for(float time=0;time<duration;time+=Mathf.Min(Time.unscaledDeltaTime,.12f))
                {
                    if(SkippingDeath(previouslySeen))break;
                    float beat=time/duration;
                    if(playerVisual!=null&&hallFall!=null)
                        playerVisual.SetKeyedDeath(default,Vector3.zero,false,hallGround,
                            true,null,hallFall,Mathf.InverseLerp(.55f,.79f,beat));
                    cinematicTime=beat;
                    lastHallway.Frame(time);
                    muffle.cutoffFrequency=Mathf.Lerp(18000,920,Mathf.SmoothStep(0,1,time/duration));
                    yield return null;
                }
                shade.color=Color.black;
                yield return null;
                lastHallway.End();
                lastHallway=null;
                FinishDeath(variant,finished);
                yield break;
            }
        }
        if(!variant.tendrils)
        {
            deathCinematic=new DeathCinematic(story,scanner,playerVisual,variant,perspective,blackout.transform,attackMotion,attacker);
            float duration=Mathf.Max(1,variant.seconds);
            for(float time=0;time<duration;time+=Mathf.Min(Time.unscaledDeltaTime,.13f))
            {
                if(SkippingDeath(previouslySeen))break;
                float t=time/duration;
                deathCinematic.Animate(t);
                SetPerception(Mathf.SmoothStep(.03f,1,t),variant.mirror?.96f:.72f);
                if(perspective==DeathCamera.Surveillance)color.saturation.value=-84;
                muffle.cutoffFrequency=Mathf.Lerp(18000,900,t*t);
                float cut=perspective==DeathCamera.FirstPerson?0:1-Mathf.InverseLerp(.025f,.17f,time);
                float blackoutAmount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(variant.blackoutAt,.99f,t));
                shade.color=new Color(.005f,.004f,.004f,Mathf.Max(cut,blackoutAmount));
                yield return null;
            }
            shade.color=Color.black;
            yield return null;
            deathCinematic.Dispose();
            deathCinematic=null;
            FinishDeath(variant,finished);
            yield break;
        }
        tendrils=new ConsumptionTendrils(cameraView,scanner.transform);
        var entangled=Resources.Load<AnimationClip>("Narrative/Deaths/Aki Entangled");
        float floorHeight=playerVisual!=null?playerVisual.CinematicRig.position.y:0;
        if(perspective!=DeathCamera.FirstPerson)
        {
            playerVisual?.SetExternalDeathCamera(true);
            deathCinematic=new DeathCinematic(story,scanner,playerVisual,variant,perspective,blackout.transform);
        }
        var eyelidRect=PresentationUI.Fill("Eyelids",blackout.transform);
        var eyelids=eyelidRect.gameObject.AddComponent<DeathEyelids>();
        eyelids.raycastTarget=false;
        bool reducedFlashing=GameOptions.Current.reducedFlashing;
        voice.spatialBlend=0;
        GameOptions.Route(voice,"Effects");
        if(encounter?.deathIntro!=null)voice.PlayOneShot(encounter.deathIntro,NarrativeSfx.Level(.6f));
        var breath=profile.breathing!=null?profile.breathing:Sound(HorrorSensoryStyle.Breath);
        float intro=Mathf.Clamp(encounter?.deathIntroSeconds??.7f,0,1.6f);
        float total=Mathf.Clamp(variant.id=="G06"?profile.deathSeconds:variant.seconds,8,10);
        float nextBreath=intro*.5f, lastTime=0;
        bool hitFloor=false;
        var groundImpact=Resources.Load<AudioClip>("Audio/Extinguisher Floor Impact");
        var surfacePressure=Resources.Load<AudioClip>("Audio/Entity/Window Pressure");
        for(float time=0;time<total;time+=Mathf.Min(Time.unscaledDeltaTime,.13f))
        {
            if(SkippingDeath(previouslySeen))break;
            float t=Mathf.Clamp01((time-intro)/(total-intro));
            float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.collapseWindow.x,profile.collapseWindow.y,t));
            float floorFall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.57f,.88f,t));
            if(playerVisual!=null)
            {
                if(entangled!=null)playerVisual.SetKeyedDeath(default,Vector3.zero,perspective!=DeathCamera.FirstPerson,
                    floorHeight,true,null,entangled,t);
                else playerVisual.SetDeathPose(.70f*drop+.30f*floorFall);
            }
            if(playerVisual==null)
                view.localPosition=eyePosition+Vector3.down*(Mathf.Min(1.39f,Mathf.Max(0,eyePosition.y-.21f))*(.65f*drop+.35f*floorFall));
            float shudder=Mathf.Sin(t*48)*.38f*Mathf.Sin(t*Mathf.PI)*GameOptions.Current.shake;
            float bow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,.87f,t));
            float roll=2.8f*drop+shudder*.5f-25*floorFall*(playerVisual!=null?playerVisual.DeathLeanSide:1);
            view.localRotation=eyeRotation*Quaternion.Euler(8f*drop+17f*bow-10*floorFall+shudder,5.5f*drop-7f*floorFall,roll);
            cameraView.fieldOfView=Mathf.Lerp(fieldOfView,fieldOfView*.89f,Mathf.SmoothStep(0,1,t));
            SetPerception(Mathf.SmoothStep(.03f,1,t),.72f);
            muffle.cutoffFrequency=Mathf.Lerp(17000,440,Mathf.Pow(t,.56f));
            if(time<.85f&&body!=null&&body.enabled&&!scanner.GetComponent<AlleyStudy.AlleyWalker>().seated)
                body.Move(momentum*(Mathf.Clamp01(1-time/.85f)*Mathf.Min(.05f,time-lastTime)));
            cinematicTime=t;
            deathCinematic?.Animate(t,false);
            float darkness=Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.darknessWindow.x,profile.darknessWindow.y,t));
            float closure=0;
            if(!reducedFlashing)
            {
                float first=Blink(t,.48f,.506f,.512f,.551f)*.43f;
                float second=Blink(t,.655f,.685f,.697f,.761f)*.66f;
                float finalClose=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,.98f,t));
                closure=Mathf.Max(first,Mathf.Max(second,finalClose));
                darkness=Mathf.Max(darkness,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.93f,1,closure)));
            }
            shade.color=new Color(.006f,.004f,.004f,darkness);
            eyelids.SetClosure(closure);
            if(!hitFloor&&t>=.61f)
            {
                hitFloor=true;
                if(groundImpact!=null)voice.PlayOneShot(groundImpact,.52f);
                if(surfacePressure!=null)voice.PlayOneShot(surfacePressure,.31f);
            }
            if(time>=nextBreath&&t<.87f)
            {
                voice.pitch=Mathf.Lerp(.96f,.74f,t);
                voice.PlayOneShot(breath,Mathf.Lerp(.38f,.86f,t));
                nextBreath=time+Mathf.Lerp(1.55f,.85f,t);
            }
            lastTime=time;
            yield return null;
        }
        if(playerVisual!=null)playerVisual.SetDeathPose(1);
        shade.color=Color.black;
        yield return null;
        deathCinematic?.Dispose();
        deathCinematic=null;
        tendrils?.Dispose();
        tendrils=null;
        FinishDeath(variant,finished);
    }

    bool SkippingDeath(bool seen)=>skipRequested||seen&&Keyboard.current?.spaceKey.wasPressedThisFrame==true;

    void FinishDeath(DeathVariant variant,Action finished)
    {
        SeenDeaths.Add(variant.id);
        deathPlaying=false;
        playback=null;
        finished();
        if(blackout!=null)blackout.gameObject.SetActive(false);
        if(voice!=null)voice.Stop();
    }

    void LateUpdate()
    {
        if((tendrils!=null||lastHallway!=null&&cinematicTime>.54f)&&playerVisual!=null&&deathCinematic==null&&cameraView!=null)
        {
            var start=cameraView.transform.position;
            var target=playerVisual.CinematicEyes;
            if(lastHallway!=null)target=Vector3.Lerp(start,target,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,.63f,cinematicTime)));
            target.y=Mathf.Max(target.y,playerVisual.CinematicRig.position.y+.16f);
            var path=target-start;
            if(path.sqrMagnitude>.00001f&&Physics.SphereCast(start,.105f,path.normalized,out var obstruction,path.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!obstruction.transform.IsChildOf(playerVisual.transform))
                target=start+path.normalized*Mathf.Max(0,obstruction.distance-.015f);
            cameraView.transform.position=target;
        }
        if(tendrils!=null)tendrils.Animate(cinematicTime);
        deathCinematic?.FrameCamera();
    }

    static float Blink(float time,float begin,float shut,float release,float open)
    {
        if(time<=shut)return Mathf.SmoothStep(0,1,Mathf.InverseLerp(begin,shut,time));
        return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(release,open,time));
    }

    AudioClip Sound(HorrorSensoryStyle style)
    {
        if(style==HorrorSensoryStyle.Footsteps)return AlleyStudy.AkiFootsteps.BootClip;
        if(synthesized.TryGetValue(style,out var clip))return clip;
        const int rate=22050;
        const float seconds=1.7f;
        var samples=new float[Mathf.RoundToInt(rate*seconds)];
        var random=new System.Random(37+(int)style*19);
        float air=0;
        for(int i=0;i<samples.Length;i++)
        {
            float t=i/(float)rate;
            air=.87f*air+.13f*(float)(random.NextDouble()*2-1);
            float envelope=Mathf.Sin(Mathf.PI*t/seconds);
            samples[i]=style switch {
                HorrorSensoryStyle.Tinnitus => .13f*envelope*envelope*(Mathf.Sin(t*12570)+.19f*Mathf.Sin(t*13121)),
                HorrorSensoryStyle.Distortion => envelope*(.27f*air+.13f*Mathf.Sin(t*115+t*t*38)),
                _ => envelope*envelope*(.64f*air+.09f*Mathf.Sin(t*69))
            };
        }
        clip=AudioClip.Create(style.ToString(),samples.Length,1,rate,false);
        clip.SetData(samples,0);
        synthesized.Add(style,clip);
        return clip;
    }

    internal void StopPulse()
    {
        if(playback!=null){StopCoroutine(playback);playback=null;}
        if(voice!=null){voice.Stop();voice.pitch=1;}
        if(volume!=null)volume.weight=0;
    }

    public void ResetEffects()
    {
        StopPulse();
        deathPlaying=false;
        skipRequested=false;
        suspended=false;
        cinematicTime=0;
        if(lastHallway!=null){lastHallway.End();lastHallway=null;}
        if(tendrils!=null){tendrils.Dispose();tendrils=null;}
        deathCinematic?.Dispose();
        deathCinematic=null;
        if(blackout!=null){Destroy(blackout.gameObject);blackout=null;}
        if(cameraView!=null)
        {
            cameraView.transform.SetLocalPositionAndRotation(eyePosition,eyeRotation);
            cameraView.fieldOfView=fieldOfView;
            cameraView.GetUniversalAdditionalCameraData().renderPostProcessing=priorPostProcessing;
            cameraView.GetComponentInParent<AlleyStudy.AlleyWalker>()?.SyncLookPitch();
        }
        cameraView=null;
        if(playerVisual!=null){playerVisual.SetDeathPose(0);playerVisual.SetCinematicCamera(false);}
        playerVisual=null;
        if(muffle!=null)
        {
            if(ownFilter){muffle.enabled=false;Destroy(muffle);}
            else{muffle.cutoffFrequency=priorCutoff;muffle.lowpassResonanceQ=priorResonance;muffle.enabled=priorFilterEnabled;}
        }
        muffle=null;
    }

    void OnDestroy()
    {
        ResetEffects();
        if(volumeSettings!=null)Destroy(volumeSettings);
        // singleStep is a shared Resources asset; only synthesized clips are owned here.
        foreach(var clip in synthesized.Values)Destroy(clip);
    }
}

internal sealed class DeathEyelids : Graphic
{
    const int edgeSegments=32;
    float closure;

    internal void SetClosure(float value)
    {
        if(Mathf.Approximately(closure,value))return;
        closure=value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(closure<=0)return;
        Rect rect=GetPixelAdjustedRect();
        AddLid(mesh,rect,true,closure);
        AddLid(mesh,rect,false,Mathf.InverseLerp(.12f,1,closure));
    }

    static void AddLid(VertexHelper mesh,Rect rect,bool upper,float amount)
    {
        if(amount<=0)return;
        int baseIndex=mesh.currentVertCount;
        float outer=upper?rect.yMax:rect.yMin;
        float direction=upper?-1:1;
        var black=new Color32(0,0,0,255);
        var clear=new Color32(0,0,0,0);
        for(int i=0;i<=edgeSegments;i++)
        {
            float u=i/(float)edgeSegments;
            float centered=2*u-1;
            float crease=.37f+.034f*centered+.045f*centered*centered;
            float closedY=Mathf.Lerp(rect.yMin,rect.yMax,crease);
            float curve=(upper?.48f:.37f)*amount*(1-amount)*centered*centered;
            float edge=Mathf.Lerp(outer,closedY,amount)+direction*rect.height*curve;
            float feather=rect.height*Mathf.Min(.075f,amount*.29f);
            float x=Mathf.Lerp(rect.xMin,rect.xMax,u);
            mesh.AddVert(new Vector3(x,outer),black,Vector2.zero);
            mesh.AddVert(new Vector3(x,edge-direction*feather*.35f),black,Vector2.zero);
            mesh.AddVert(new Vector3(x,edge+direction*feather),clear,Vector2.zero);
            if(i==0)continue;
            int column=baseIndex+(i-1)*3;
            mesh.AddTriangle(column,column+1,column+4);
            mesh.AddTriangle(column,column+4,column+3);
            mesh.AddTriangle(column+1,column+2,column+5);
            mesh.AddTriangle(column+1,column+5,column+4);
        }
    }
}
