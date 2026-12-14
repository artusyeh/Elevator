using System;
using System.Collections;
using System.Linq;
using UnityEngine;

internal sealed partial class NightThreeScene
{
    internal static readonly Vector3 Junction = new Vector3(0,-.08f,58.05f);
    static readonly Vector3 crossingEntry = Junction+Vector3.left*6.4f;
    static readonly Vector3 crossingExit = Junction+Vector3.right*6.4f;
    const float crossingTriggerZ=41.55f;
    Transform shutter,vending;
    GameObject figure;
    Animator apparitionAnimator;
    HasshakuPlacement figurePlacement;
    HasshakuMotion indoorHeadroom;
    Renderer figureHat;
    float figureFloor;
    AudioClip snap,footfall;
    float lastStepSound;
    int figureStepIndex;

    void BindAlley()
    {
        var parts=SceneObjects<Transform>();
        shutter=parts.FirstOrDefault(t=>t.name.Equals("Closed aluminium shutter",StringComparison.OrdinalIgnoreCase)&&t.parent?.name=="Minato Sushi");
        vending=parts.Where(t=>t.name=="Vending Machine").OrderBy(t=>Mathf.Abs(t.position.z-12.5f)).FirstOrDefault();
    }

    void AlleyTick()
    {
        bool approaching=!Has("n3.alley.crossed")&&Mathf.Abs(Position.x)<3.5f&&Position.z<Junction.z;
        entityScore.Prepare(approaching?Mathf.SmoothStep(0,1,Mathf.InverseLerp(crossingTriggerZ-3,crossingTriggerZ,Position.z)):0);
        if(!Ready)return;
        if(shutter!=null&&!Has("n3.shutter.done")&&Near(new Vector3(-.6f,.04f,shutter.position.z),2.1f))
            StartEvent("N3-01",ShutterImpact());
        else if(!Has("n3.alley.crossed")&&Position.z>crossingTriggerZ&&Position.z<Junction.z&&Mathf.Abs(Position.x)<3.5f)
            StartEvent("N3-02",FirstCrossing(StartRule("n3.alley")));
        else if(Has("n3.alley.crossed")&&!Has("n3.alley.empty")&&Near(Junction,3.8f))
            StartEvent("N3-03",EmptyPassage());
        else if(vending!=null&&!Has("n3.vending.done")&&Near(new Vector3(.5f,.04f,vending.position.z),2.35f))
            StartEvent("N3-04",VendingBurst());
    }

    IEnumerator ShutterImpact()
    {
        Mark("n3.shutter.done");
        Stage="Shutter impact";
        var shutterParts=shutter.parent.Cast<Transform>().Where(part=>part==shutter||
            part.name.StartsWith("Shutter Slat",StringComparison.OrdinalIgnoreCase)||part.name.Equals("Shutter Bottom Handle",StringComparison.OrdinalIgnoreCase)).ToArray();
        var rest=shutterParts.Select(part=>part.localPosition).ToArray();
        var banging=Sound("Shutter buckles inward",shutter.position+shutter.parent.forward*.42f,
            Resources.Load<AudioClip>("Audio/Elevator Banging"),.55f,12);
        if(banging!=null)banging.rolloffMode=AudioRolloffMode.Linear;
        for(float t=0;t<.55f;t+=Time.deltaTime)
        {
            var movement=Vector3.forward*(Mathf.Sin(t*83)*.045f*Mathf.Exp(-t*7));
            for(int i=0;i<shutterParts.Length;i++)shutterParts[i].localPosition=rest[i]+movement;
            yield return null;
        }
        for(int i=0;i<shutterParts.Length;i++)shutterParts[i].localPosition=rest[i];
        story.PlayDialogue("n3.shutter");
        yield return new WaitForSeconds(.82f);
    }

    GameObject SpawnFigure(Vector3 start,Vector3 facing,bool tallInLobby=false)
    {
        if(media?.figure==null)return null;
        if(figure!=null)Destroy(figure);
        figure=Instantiate(media.figure,transform,false);
        figure.name="Hasshaku-sama · Night III";
        figure.transform.position=start;
        Face(figure.transform,start+facing);
        if(alley)media.FitCloseHair(figure);
        if(tallInLobby||alley)
        {
            // The body still casts a shadow. The dense hair layers need only the visible pass here.
            foreach(var hair in figure.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(hair.name.StartsWith("Hair - ",StringComparison.Ordinal))
                    hair.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        foreach(var c in figure.GetComponentsInChildren<Collider>(true))c.enabled=false;
        apparitionAnimator=figure.GetComponentInChildren<Animator>();
        indoorHeadroom=null;
        figureHat=null;
        if(apparitionAnimator!=null)
        {
            apparitionAnimator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            apparitionAnimator.applyRootMotion=false;
            if(!alley)
            {
                indoorHeadroom=new HasshakuMotion(apparitionAnimator,null,manualSampling:false);
                figureHat=figure.GetComponentsInChildren<Renderer>(true).FirstOrDefault(item=>item.name=="Hat");
                figureFloor=start.y;
            }
        }
        figurePlacement=HasshakuPlacement.Fit(figure,alley?HasshakuPlacement.OutdoorHeight:HasshakuPlacement.IndoorHeight);
        figurePlacement.Place(start,alley);
        return figure;
    }

    void LateUpdate()
    {
        if(!alley&&figure!=null)indoorHeadroom?.FitGroundHeadroom(figureHat,figureFloor,figure.transform.forward);
    }

    void PlayFigure(string action,float speed=1)
    {
        if(apparitionAnimator==null)return;
        int state=Animator.StringToHash(action);
        if(!apparitionAnimator.HasState(0,state))state=Animator.StringToHash("Base Layer."+action);
        if(apparitionAnimator.HasState(0,state))apparitionAnimator.CrossFadeInFixedTime(state,.25f);
        apparitionAnimator.speed=speed;
    }

    bool SawFigure(float range,float aperture)
    {
        if(figure==null)return false;
        var midpoint=figure.transform.position+Vector3.up*(alley?2.55f:1.36f);
        return See(midpoint,range,aperture)||See(midpoint+Vector3.up*(alley?1.02f:.62f),range,aperture);
    }

    IEnumerator FirstCrossing(bool armed)
    {
        float warnedAt=-1;
        Stage="Across the junction";
        if(SpawnFigure(crossingEntry,crossingExit-crossingEntry)==null)
        {
            if(armed)Mark("n3.alley.end");
            Mark("n3.alley.crossed");yield break;
        }
        bool closedGown=media.FitUprightGown(figure);
        var locomotion=apparitionAnimator!=null?new HasshakuMotion(apparitionAnimator,(point,_)=>FigureStep(point,.33f),
            poseWalkingPanels:!closedGown):null;
        entityScore.Begin(media?.alleyAppearance);
        Sound("Distant alley vocalization",crossingEntry,media?.po,.16f,17);
        bool seen=false;
        const float crossingDuration=11.8f;
        Vector3 previous=crossingEntry;
        var practical=FindObjectsByType<Light>(FindObjectsSortMode.None)
            .Where(item=>item.enabled&&item.type!=LightType.Directional&&item.intensity>.10f&&
                Vector3.Distance(item.transform.position,Junction+Vector3.up*2.6f)<7f)
            .OrderBy(item=>Vector3.Distance(item.transform.position,Junction+Vector3.up*2.6f)).FirstOrDefault();
        float practicalLevel=practical!=null?practical.intensity:0;
        // A narrow spill from the junction lamp picks out the cotton as she passes.
        var spill=new GameObject("Junction lamp · crossing").AddComponent<Light>();
        spill.transform.SetParent(transform);
        spill.transform.position=Junction+new Vector3(-1.2f,4.7f,-2.9f);
        spill.transform.LookAt(Junction+Vector3.up*2.4f);
        spill.type=LightType.Spot;
        spill.spotAngle=100;
        spill.innerSpotAngle=55;
        spill.range=7.4f;
        spill.color=practical!=null?practical.color:new Color(.85f,.88f,1);
        Action resetPractical=()=>{
            if(practical!=null)practical.intensity=practicalLevel;
            if(spill!=null)Destroy(spill.gameObject);
        };
        restore.Add(resetPractical);
        for(float t=0;t<crossingDuration;t+=Time.deltaTime)
        {
            var at=Vector3.Lerp(crossingEntry,crossingExit,t/crossingDuration);
            StepFigure(at);
            spill.intensity=3.3f*Mathf.SmoothStep(0,1,Mathf.Min(t,crossingDuration-t));
            if(practical!=null)
            {
                float nearby=1-Mathf.InverseLerp(1.6f,5.4f,Vector3.Distance(at+Vector3.up*2.6f,practical.transform.position));
                practical.intensity=practicalLevel*(1+.24f*nearby);
            }
            entityScore.SetProximity(Mathf.InverseLerp(15,4,Vector3.Distance(Position,figure.transform.position)));
            if(!seen&&SawFigure(24,26))
            {
                seen=true;Mark("n3.alley.witnessed");
                PlayerFearAudio.React(PlayerFearAudio.Reaction.Terror,PlayerFearAudio.Context.Alley);
                entityScore.Reveal();
                story.PlayDialogue("n3.alley.seen");
            }
            if(armed&&ThreatenAtPassage(ref warnedAt)){StopPractical();yield break;}
            yield return null;
        }
        StopPractical();
        for(float t=0;t<4;t+=Time.deltaTime)
        {
            var at=crossingExit+Vector3.right*t*.73f;
            StepFigure(at);
            if(armed&&ThreatenAtPassage(ref warnedAt))yield break;
            if(t>.72f&&warnedAt<0&&!SawFigure(24,48))break;
            yield return null;
        }

        void StopPractical()
        {
            resetPractical();
            restore.Remove(resetPractical);
        }

        void StepFigure(Vector3 at)
        {
            float distance=Vector3.Distance(at,previous);
            previous=at;
            if(locomotion==null){figurePlacement.Place(at,true);return;}
            locomotion.Sample("SlowWalk",Time.deltaTime,distance,HasshakuMotion.Stride(HasshakuMove.Upright)*figure.transform.lossyScale.x,true);
            figurePlacement.Place(at,true);
            locomotion.GroundContacts(HasshakuMove.Upright,distance);
        }
        if(figure!=null)Destroy(figure);
        entityScore.Release();
        if(armed)Mark("n3.alley.end");
        Mark("n3.alley.crossed");
    }

    bool ThreatenAtPassage(ref float warnedAt)
    {
        if(figure==null||story.ActiveRuleId!="n3.alley")return false;
        float distance=Vector3.Distance(Position,figure.transform.position);
        bool insidePassage=Position.x>2.55f&&Mathf.Abs(Position.z-Junction.z)<1.6f;
        if(!insidePassage||distance>=5)
        {
            warnedAt=-1;
            return false;
        }
        if(warnedAt<0)
        {
            warnedAt=Time.time;
            Stage="The passage goes quiet";
            entityScore.SetProximity(1);
            Sound("Pressure at the passage",figure.transform.position+Vector3.up,
                Resources.Load<AudioClip>("Audio/Entity/Window Pressure"),.65f,11);
        }
        if(Time.time-warnedAt<1.05f||Position.x<3.45f||distance>2.35f)return false;
        Stage="Hasshaku-sama stops";
        PlayFigure("HeadTilt",.70f);
        if(entityScore!=null)entityScore.enabled=false;
        story.Publish(StoryEventKind.Interaction,"n3.alley.approach");
        return story.FatalSequenceActive;
    }

    IEnumerator EmptyPassage()
    {
        Stage="Empty passage";
        Mark("n3.alley.empty");
        var from=crossingExit+Vector3.right*2.2f;
        Sound("Cloth further down the passage",from,media?.knock,.28f,10);
        if(Has("n3.alley.witnessed")&&(Near(Junction,1.8f)||See(crossingExit+Vector3.up*.7f,10,48)))
            story.PlayDialogue("n3.alley.empty");
        yield return new WaitForSeconds(1.4f);
    }

    IEnumerator VendingBurst()
    {
        Mark("n3.vending.done");
        Stage="Electrical snap";
        var lights=vending.GetComponentsInChildren<Light>(true);
        var intensities=lights.Select(l=>l.intensity).ToArray();
        var displays=vending.GetComponentsInChildren<Renderer>().Where(r=>r.sharedMaterials.Any(m=>m!=null&&m.HasProperty("_EmissionColor")&&m.GetColor("_EmissionColor").maxColorComponent>.08f)).ToArray();
        var blocks=displays.Select(r=>{var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);return block;}).ToArray();
        Action undo=()=>{
            for(int i=0;i<lights.Length;i++)if(lights[i]!=null)lights[i].intensity=intensities[i];
            for(int i=0;i<displays.Length;i++)if(displays[i]!=null)displays[i].SetPropertyBlock(blocks[i]);
        };
        restore.Add(undo);
        var point=vending.position+new Vector3(-.37f,1.12f,0);
        Sound("Vending circuit overload",point,Resources.Load<AudioClip>("Audio/Entity/CRT Signal Drift"),.82f,13);
        yield return Spark(point,.12f);
        foreach(var light in lights)light.intensity=0;
        var black=new MaterialPropertyBlock();black.SetColor("_EmissionColor",Color.black);
        foreach(var display in displays)display.SetPropertyBlock(black);
        Stage="Dark display";
        yield return new WaitForSeconds(2.1f);
        undo();restore.Remove(undo);
    }

    IEnumerator Spark(Vector3 at,float seconds)
    {
        var spark=new GameObject("Electrical arc").AddComponent<Light>();
        spark.transform.SetParent(transform,false);spark.transform.position=at;
        spark.type=LightType.Point;spark.color=new Color(.66f,.83f,1);spark.range=1.9f;spark.intensity=4;
        yield return new WaitForSeconds(seconds);
        Destroy(spark.gameObject);
    }

    AudioClip ElectricalSnap()
    {
        if(snap!=null)return snap;
        int hz=24000;
        var samples=new float[5200];
        var random=new System.Random(1310);
        for(int i=0;i<samples.Length;i++)
        {
            float time=i/(float)hz;
            samples[i]=((float)random.NextDouble()*1.4f-.7f)*Mathf.Exp(-time*23)*
                (.4f+.6f*Mathf.Abs(Mathf.Sin(time*285f)))*Mathf.Min(1,i/16f);
        }
        snap=AudioClip.Create("Electrical snap",samples.Length,1,hz,false);
        snap.SetData(samples,0);restore.Add(()=>{if(snap!=null)Destroy(snap);});
        return snap;
    }

    void FigureStep(Vector3 origin,float gain)
    {
        if(Time.time<lastStepSound+.79f)return;
        lastStepSound=Time.time;
        var recorded=media?.figureFootsteps;
        bool hasFootsteps=recorded!=null&&recorded.Length>0;
        if(footfall==null)footfall=AlleyStudy.AkiFootsteps.BootClip;
        var clip=hasFootsteps?recorded[figureStepIndex++%recorded.Length]:footfall;
        var source=Sound("Hasshaku-sama · footfall",origin+Vector3.up*.07f,clip,gain*1.38f,20);
        if(source!=null)
        {
            source.minDistance=2.3f;
            source.pitch=UnityEngine.Random.Range(.93f,1.02f);
        }
    }

    IEnumerator OfficeWindow(bool useLift)
    {
        var retry=story.CaptureHorrorCheckpoint("spawn.office",Array.Empty<string>(),"Before the office-window encounter");
        if(useLift)
        {
            Stage="Elevator moving";
            if(lift.currentFloor==1)
            {
                lift.RequestStoryFloor(2);
                yield return WaitForLift(2);
            }
            lift.RequestStoryFloor(1);
            yield return WaitForLift(1);
            useLift=lift.DoorsReady(1);
        }
        Stage="Passing the office glass";
        var turn=new Vector3(-1.08f,.035f,8.58f);
        var lip=useLift&&transport!=null?transport.HallPoint(1,0,.68f):turn;
        var start=useLift?lift.cabin.TransformPoint(new Vector3(.03f,.03f,1.17f)):new Vector3(-.86f,.035f,9.95f);
        var pass=new Vector3(-1.36f,.035f,2.11f);
        var exit=new Vector3(-.56f,.035f,-.65f);
        if(SpawnFigure(start,lip-start,true)!=null)
        {
            entityScore.Begin(media?.officeAppearance);
            if(useLift)PoseForCabinHeader();
            else PlayFigure("SlowWalk",.74f);
            yield return MoveFigure(start,lip,2.6f);
            Sound("Pressure across the office glass",lip,Resources.Load<AudioClip>("Audio/Entity/Window Pressure"),.68f,16);
            if(useLift)lift.CloseDoors();
            var path=useLift?new[]{lip,turn,pass,exit,exit+Vector3.back*2.1f}:
                new[]{lip,pass,exit,exit+Vector3.back*2.1f};
            yield return WalkPastOffice(path,useLift,retry);
            Destroy(figure);
            entityScore.Release();
        }
        if(!story.FatalSequenceActive)Mark("n3.window.done");
    }

    IEnumerator WalkPastOffice(Vector3[] path,bool straightenFromCabin,string retry)
    {
        const float metersPerSecond=.65f;
        const float straightenSeconds=1.65f;
        var lengths=new float[path.Length];
        for(int i=1;i<path.Length;i++)lengths[i]=lengths[i-1]+Vector3.Distance(path[i-1],path[i]);
        float total=lengths[lengths.Length-1];
        if(apparitionAnimator!=null)apparitionAnimator.enabled=true;
        if(straightenFromCabin)PlayFigure("StraightenUp",3.2f);
        bool walking=!straightenFromCabin,reacted=false;
        for(float distance=0;distance<=total;distance+=Time.deltaTime*metersPerSecond)
        {
            if(!walking&&distance>=straightenSeconds*metersPerSecond)
            {
                PlayFigure("SlowWalk",.74f);
                walking=true;
            }
            var at=OfficePathPoint(path,lengths,distance);
            var ahead=OfficePathPoint(path,lengths,Mathf.Min(total,distance+.08f));
            Vector3 forward=Vector3.ProjectOnPlane(ahead-at,Vector3.up);
            var heading=figure.transform.rotation;
            if(forward.sqrMagnitude>.000001f)
                heading=Quaternion.RotateTowards(heading,Quaternion.LookRotation(forward),125*Time.deltaTime);
            figure.transform.rotation=heading;
            figurePlacement.Place(at);
            if(!InOffice)
            {
                yield return ChaseOfficeExit(at,path,retry);
                yield break;
            }
            FigureStep(at,.36f);
            entityScore.SetProximity(Mathf.InverseLerp(9,2.8f,Vector3.Distance(Position,at)));
            // The glass collider can block a ray even when there is a clear view from the office.
            Vector3 chest=at+Vector3.up*1.37f;
            if(!reacted&&at.z>1.9f&&at.z<5.9f&&InOffice&&Vector3.Distance(Eye.position,chest)<7.3f&&
                Vector3.Angle(Eye.forward,chest-Eye.position)<33)
            {
                reacted=true;
                story.CloseScare(CloseRangeScares.Shot.Glass,chest);
                story.PlayDialogue(Has("n3.alley.witnessed")?"n3.window.recognized":"n3.window.unknown");
            }
            if(at.z<path[path.Length-2].z-.22f&&!SawFigure(24,48))break;
            yield return null;
        }
    }

    IEnumerator ChaseOfficeExit(Vector3 at,Vector3[] path,string retry)
    {
        Stage="Pursuit outside the office";
        Mark("n3.window.chase");
        indoorHeadroom=null;
        var entity=HallwayEntity.Attach(figure,at,figurePlacement);
        var pursuit=new EntityPatrol(entity,path,3,lift,allowSurface:false){MovementScale=1.16f};
        entityScore.Reveal();
        while(scan!=null&&!story.FatalSequenceActive)
        {
            pursuit.PursueAt(Position);
            pursuit.Tick(scan,false,Time.deltaTime,liftUnlocked:true);
            float distance=Vector3.Distance(Position,pursuit.Position);
            entityScore.SetProximity(Mathf.InverseLerp(9,1.6f,distance));
            PlayerFearAudio.TrackPursuit(this,distance,pursuit.SeesPlayer,PlayerFearAudio.Context.Window);
            if(pursuit.Captured)
            {
                Mark("n3.window.violation");
                story.LethalViolation("H01",retry,pursuit.CaptureMotion,entity.Floor);
                break;
            }
            yield return null;
        }
        PlayerFearAudio.EndPursuit(this);
    }

    static Vector3 OfficePathPoint(Vector3[] path,float[] lengths,float distance)
    {
        const float cornerRadius=.48f;
        for(int i=1;i<path.Length-1;i++)
        {
            float corner=lengths[i];
            if(distance<corner-cornerRadius)
                return Vector3.Lerp(path[i-1],path[i],Mathf.InverseLerp(lengths[i-1],corner,distance));
            if(distance>corner+cornerRadius)continue;
            var before=Vector3.MoveTowards(path[i],path[i-1],cornerRadius);
            var after=Vector3.MoveTowards(path[i],path[i+1],cornerRadius);
            float u=Mathf.InverseLerp(corner-cornerRadius,corner+cornerRadius,distance);
            return Vector3.Lerp(Vector3.Lerp(before,path[i],u),Vector3.Lerp(path[i],after,u),u);
        }
        int last=path.Length-1;
        return Vector3.Lerp(path[last-1],path[last],Mathf.InverseLerp(lengths[last-1],lengths[last],distance));
    }

    void PoseForCabinHeader()
    {
        if(apparitionAnimator==null)return;
        apparitionAnimator.Play("BendDown",0,.90f);
        apparitionAnimator.Update(0);
        apparitionAnimator.keepAnimatorStateOnDisable=true;
        apparitionAnimator.enabled=false;
        // Hold the authored bend lower only while she passes the 2.08 m cabin bulkhead.
        foreach(var joint in figure.GetComponentsInChildren<Transform>())
        {
            float angle=joint.name=="DEF_Chest"?10:joint.name=="DEF_Neck01"?22:0;
            if(angle!=0)joint.rotation=Quaternion.AngleAxis(angle,figure.transform.right)*joint.rotation;
        }
    }

    IEnumerator MoveFigure(Vector3 a,Vector3 b,float seconds)
    {
        Face(figure.transform,b);
        for(float t=0;t<seconds;t+=Time.deltaTime)
        {
            figurePlacement.Place(Vector3.Lerp(a,b,t/seconds));
            FigureStep(figure.transform.position,.30f);
            yield return null;
        }
        figurePlacement.Place(b);
    }

    IEnumerator WaitForLift(int floor)
    {
        for(float t=0;t<23&&!lift.DoorsReady(floor);t+=Time.deltaTime)yield return null;
    }
}
