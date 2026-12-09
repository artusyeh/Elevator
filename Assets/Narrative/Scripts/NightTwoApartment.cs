using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal sealed partial class NightTwoScene
{
    readonly List<Action> restore=new();
    Transform washer,washerDrum,washerDoor,plug,cabinetDoor,extinguisher,officeGlass,fixture;
    RoomAccessLock laundryDoor;
    Vector3 washerForward;
    Vector3 DrumHeight=>washerFront-Vector3.up*.40f;
    NarrativeInteractable secondFloorLight;
    AudioSource motor;
    LineRenderer cable;
    Light[] fixtureLights;
    Transform[] brokenEmitters;
    Transform hair;
    Quaternion washerNeutral;
    bool washerOpened,roomOpened,washerRunning,drumScare,hasRestored,stepsRunning,stepsFlash;
    bool washerOpenedOnce,stairsWarning;
    bool fourKnocksActive;
    string washerRetry,stairsRetry;
    float stairsGrace,wrongStairDistance,backwardStairRise;
    float stepsStarted,washerStarted,washerExitTime=-1,washerUnpluggedAt=-1;
    Vector3 washerFront,socket,loosePlug;
    static readonly Vector3 cabinetSite=new Vector3(1.73f,5.80f,9.0f);
    Vector3 tubeSite=new Vector3(0,14.15f,6.50f);
    static readonly Vector3 reception=new Vector3(-2.075f,1.60f,3.25f);
    bool LaundryActive=>Has("n2.washer.unplugged")&&!Has("n2.laundry.finished");

    Transform Hinge(Transform item,string name,Vector3 at,bool inheritFromScene)
    {
        var oldParent=item.parent;
        var oldLocal=item.localPosition;
        var oldRotation=item.localRotation;
        var oldScale=item.localScale;
        var pivot=new GameObject(name).transform;
        pivot.SetParent(transform,false);pivot.position=at;
        item.SetParent(pivot,true);
        if(inheritFromScene)restore.Add(()=>
        {
            if(item==null||oldParent==null)return;
            item.SetParent(oldParent,false);
            item.SetLocalPositionAndRotation(oldLocal,oldRotation);item.localScale=oldScale;
            if(pivot!=null)Destroy(pivot.gameObject);
        });
        return pivot;
    }

    void BuildLaundry()
    {
        var room=Objects<Transform>().FirstOrDefault(t=>t.name=="Room 306");
        laundryDoor=Objects<RoomAccessLock>().FirstOrDefault(item=>item.roomNumber=="306");
        if(room==null||laundryDoor?.entrance==null)return;
        washer=room.Cast<Transform>().Where(t=>t.name=="washing-machine")
            .OrderBy(t=>Mathf.Abs(t.position.z-laundryDoor.transform.position.z)).FirstOrDefault();
        if(washer==null)return;

        washerForward=washer.forward;
        washerNeutral=washer.rotation;
        restore.Add(()=>{if(washer!=null)washer.rotation=washerNeutral;});
        var parts=washer.GetComponentsInChildren<Transform>(true);
        washerDrum=parts.FirstOrDefault(t=>t.name=="drum");
        var washerLeaf=parts.FirstOrDefault(t=>t.name=="door");
        washerFront=washerDrum!=null?washerDrum.position+washerForward*.105f:washer.position+Vector3.up*.40f+washerForward*.27f;
        if(washerDrum!=null)
        {
            Quaternion drumRest=washerDrum.localRotation;
            restore.Add(()=>{if(washerDrum!=null)washerDrum.localRotation=drumRest;});
        }
        if(washerLeaf!=null)
        {
            washerDoor=Hinge(washerLeaf,"306 washing machine hinge",washerLeaf.position,true);
            washerDoor.SetParent(washer,true);
            washerDoor.localRotation=Quaternion.identity;
        }

        // Mount the outlet on the north wall beside the machine, reachable from its front.
        socket=new Vector3(4.28f,6.40f,8.94f);
        loosePlug=new Vector3(4.36f,6.20f,8.78f);
        var plastic=NightMaterial("Dark plug moulding",new Color(.075f,.072f,.06f),.72f);
        Piece("306 wall socket",transform,socket+Vector3.forward*.026f,new Vector3(.136f,.09f,.018f),
            NightMaterial("Old ivory socket plate",new Color(.52f,.45f,.32f),.67f));
        plug=Piece("306 mains plug",transform,socket,new Vector3(.059f,.047f,.081f),plastic);
        var prong=NightMaterial("Plug brass prongs",new Color(.41f,.31f,.12f),.39f,.75f);
        foreach(float x in new[]{-.013f,.013f})
            Piece("Plug prong",plug,socket+new Vector3(x,0,.047f),new Vector3(.0059f,.013f,.022f),prong);
        cable=new GameObject("Washer power lead").AddComponent<LineRenderer>();
        cable.transform.SetParent(transform,false);cable.sharedMaterial=plastic;cable.widthMultiplier=.012f;cable.positionCount=19;
        cable.numCornerVertices=3;cable.numCapVertices=2;
        motor=Emitter("306 drum motor",washerFront,8);
        motor.clip=MakeSound(NightSound.Washer);motor.loop=true;motor.volume=NarrativeSfx.Level(.35f);
        Target(transform,"Inspect the washing machine",washerFront+washerForward*.10f+Vector3.up*.19f,new Vector3(.23f,.31f,.49f),
            ()=>story.Working&&roomOpened&&!Has("n2.washer.checked"),InspectWasher);
        Target(transform,"Unplug the washing machine",socket+Vector3.back*.075f,new Vector3(.23f,.20f,.17f),
            ()=>story.Working&&roomOpened&&Has("n2.washer.checked")&&!Has("n2.washer.unplugged")&&!drumScare,Unplug);
        var lid=Target(transform,"Open the washer door",washerFront+washerForward*.15f,new Vector3(.12f,.35f,.40f),
            ()=>story.Working&&roomOpened&&Has("n2.washer.restarted")&&LaundryActive&&!washerOpened&&!drumScare,OpenWasher);
        lid.ContextPrompt=()=>washerOpenedOnce?"Force the washer door open again":lid.Prompt;
    }

    void InspectWasher()
    {
        if(drumScare)return;
        StartScare(MechanicalKnocks());
    }

    IEnumerator MechanicalKnocks()
    {
        drumScare=true;
        washerRunning=true;
        for(int i=0;i<4;i++)
        {
            Cue(NightSound.Bang,washerFront,.59f+.08f*i);
            yield return new WaitForSeconds(.65f-.12f*i);
        }
        if(Has("n2.washer.unplugged"))washerRunning=false;
        story.PlayDialogue("n2.washer");
        drumScare=false;
        Mark("n2.washer.checked");
    }

    void Unplug()
    {
        washerRunning=false;
        OfficeInteractionAudio.Play(this,"Washer Unplug",.5f,socket,maxDistance:4);
        story.PlayDialogue("n2.unplugged");
        washerUnpluggedAt=Time.time;
        Mark("n2.washer.unplugged");
    }

    void OpenWasher()
    {
        if(!LaundryActive||!story.RuleEncounterActive)return;
        if(washerOpenedOnce){story.LethalViolation("G05",washerRetry);return;}
        washerRetry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before opening the washing machine",
            new Vector3(2.80f,5.84f,8.06f),washerFront)??
            story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before opening the washing machine");
        washerOpenedOnce=true;
        story.Publish(StoryEventKind.DoorOpened,"n2.washer.lid");
        if(story.FatalSequenceActive)return;
        washerOpened=true;
        StartScare(HairInDrum());
    }

    IEnumerator HairInDrum()
    {
        drumScare=true;
        Cue(NightSound.Latch,washerFront,.56f);
        yield return new WaitForSeconds(.40f);
        if(hair==null)MakeDrumHair();
        hair.gameObject.SetActive(true);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Washer);
        story.CloseScare(CloseRangeScares.Shot.Washer,washerFront);
        for(float t=0;t<.72f;t+=Time.deltaTime)
        {
            hair.localScale=new Vector3(Mathf.SmoothStep(.10f,.9f,t/.72f),1,1);
            yield return null;
        }
        yield return new WaitForSeconds(.50f);
        washerOpened=false;
        Cue(NightSound.Metal,washerFront,.78f);
        hair.gameObject.SetActive(false);
        drumScare=false;
        if(story.FatalSequenceActive)yield break;
        // The second opening is deliberate. Walking away ends the danger and advances the usual assignment.
        washerStarted=Time.time-3.6f;
        washerExitTime=-1;
    }

    bool UpdateBackwardStairs(Vector3 at,Vector3 displacement,float dt,bool preview=false)
    {
        bool onFlight=at.x< -2.37f&&at.z>9.75f&&at.y>.32f&&at.y<2.70f&&
            (lift==null||!lift.IsInside(scan.transform));
        if(!stairsWarning)
        {
            if(!onFlight||Has("n2.stairs.done")||!CanScare||!preview&&story.FinishedWorkCount<2)return false;
            stairsRetry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before entering the staircase encounter");
            stairsWarning=true;
            stairsGrace=3.5f;
            wrongStairDistance=backwardStairRise=0;
            Cue(NightSound.Step,at+Vector3.up*1.8f,.58f);
            story.Presentation.Say("Aki","Those weren't there before.",2.1f);
        }
        if(!onFlight)
        {
            stairsWarning=false;
            Mark("n2.stairs.done");
            return false;
        }
        if(!Free||GameTransitions.Busy)return true;
        stairsGrace-=dt;
        if(stairsGrace>0||displacement.sqrMagnitude>.30f||Mathf.Abs(displacement.y)<dt*.13f)return true;
        var travel=Vector3.ProjectOnPlane(displacement,Vector3.up);
        if(travel.magnitude<dt*.15f)return true;
        var facing=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        float forward=Vector3.Dot(travel.normalized,facing);
        if(forward<-.38f)
        {
            backwardStairRise+=Mathf.Abs(displacement.y);
            wrongStairDistance=Mathf.Max(0,wrongStairDistance-travel.magnitude);
        }
        else if(forward>.58f)wrongStairDistance+=travel.magnitude;
        if(backwardStairRise>=.62f)
        {
            stairsWarning=false;
            Mark("n2.stairs.done");
        }
        else if(wrongStairDistance>=2.65f)
        {
            stairsWarning=false;
            story.LethalViolation("G01",stairsRetry);
        }
        return true;
    }

    void MakeDrumHair()
    {
        hair=new GameObject("Wet strands inside drum").transform;
        hair.SetParent(transform,false);hair.position=washerFront+washerForward*.01f;
        hair.rotation=Quaternion.LookRotation(-washerForward)*Quaternion.Euler(0,-90,0);
        var wet=NightMaterial("Black wet hair",new Color(.012f,.010f,.008f),.32f);
        var rng=new System.Random(302);
        for(int j=0;j<44;j++)
        {
            var strand=new GameObject("Tapered strand").AddComponent<LineRenderer>();
            strand.transform.SetParent(hair,false);strand.sharedMaterial=wet;strand.useWorldSpace=false;
            strand.positionCount=10;
            strand.widthCurve=AnimationCurve.EaseInOut(0,.0035f,1,.0006f);
            float spread=(float)rng.NextDouble()*.25f-.125f;
            float length=.07f+(float)rng.NextDouble()*.20f;
            float bow=(float)rng.NextDouble()*.05f;
            for(int i=0;i<strand.positionCount;i++)
            {
                float t=i/(float)(strand.positionCount-1);
                strand.SetPosition(i,new Vector3(t*length,.10f-bow-.24f*t*t,spread+Mathf.Sin(t*4+j)*.011f));
            }
        }
    }

    void UpdateLaundry(Vector3 p)
    {
        if(washer==null)return;
        roomOpened=laundryDoor.entrance.open;
        bool disconnected=Has("n2.washer.unplugged");
        float dt=Time.deltaTime;
        if(!disconnected&&!washerRunning&&!Has("n2.washer.checked")&&(roomOpened||Near(DrumHeight,2.5f)))washerRunning=true;
        if(disconnected&&Has("n2.laundry.finished")&&!drumScare)washerRunning=false;
        if(washerDoor!=null)washerDoor.localRotation=Quaternion.RotateTowards(washerDoor.localRotation,Quaternion.Euler(0,washerOpened?-67:0,0),dt*(washerOpened?210:410));
        plug.position=Vector3.MoveTowards(plug.position,disconnected?loosePlug:socket,dt*.64f);
        plug.rotation=Quaternion.RotateTowards(plug.rotation,disconnected?Quaternion.Euler(0,55,-17):Quaternion.identity,dt*180);
        DrawCable();
        if(washerRunning&&!motor.isPlaying)motor.Play();
        if(!washerRunning&&motor.isPlaying)motor.Stop();
        if(washerRunning)
        {
            if(washerDrum!=null)washerDrum.Rotate(washerForward,dt*(disconnected?880:285),Space.World);
            washer.rotation=washerNeutral*Quaternion.Euler(0,.17f*Mathf.Sin(Time.time*107),.24f*Mathf.Sin(Time.time*76));
        }
        else washer.rotation=washerNeutral;
        if(!LaundryActive)return;
        if(Has("n2.washer.restarted")&&washerStarted<=0)
        {
            washerStarted=Time.time;
            washerRunning=true;
        }
        if(!Has("n2.washer.restarted"))
        {
            if(washerUnpluggedAt<0)washerUnpluggedAt=Time.time;
            bool leftRoom=Mathf.Abs(p.y-5.8f)>.55f||p.x>laundryDoor.transform.position.x+.18f;
            if((leftRoom||Time.time-washerUnpluggedAt>6)&&Free&&!story.RuleEncounterActive&&!ScarePlaying)
            {
                Mark("n2.laundry.restart");
                if(story.RuleEncounterActive)
                {
                    Mark("n2.washer.restarted");
                    washerRunning=true;
                    washerStarted=Time.time;
                    Cue(NightSound.Bang,washerFront,.91f);
                }
            }
        }
        else if(!drumScare&&Time.time-washerStarted>3.5f)
        {
            if(Time.time-washerStarted>15){Mark("n2.laundry.exit");return;}
            if(Near(DrumHeight,3.6f))washerExitTime=-1;
            else if(washerExitTime<0)washerExitTime=Time.time;
            else if(Time.time-washerExitTime>1.2f)Mark("n2.laundry.exit");
        }
    }

    void DrawCable()
    {
        Vector3 start=washer.position+new Vector3(.22f,.23f,.27f);
        Vector3 end=plug.position+Vector3.back*.038f;
        Vector3 mid=(start+end)*.5f-Vector3.up*.28f;
        for(int i=0;i<cable.positionCount;i++)
        {
            float t=i/(float)(cable.positionCount-1);
            Vector3 at=Vector3.Lerp(Vector3.Lerp(start,mid,t),Vector3.Lerp(mid,end,t),t);
            at.y=Mathf.Max(at.y,5.818f);cable.SetPosition(i,at);
        }
    }

    void BuildPatrolEffects()
    {
        Target(transform,"Answer the four knocks",reception+Vector3.left*.13f,new Vector3(.22f,.53f,.71f),
            ()=>fourKnocksActive,AnswerFourKnocks);
        var all=Objects<Transform>();
        var middle=new Vector3(0,5.45f,6.50f);
        secondFloorLight=Objects<NarrativeInteractable>().FirstOrDefault(t=>Vector3.Distance(t.transform.position,middle)<.09f);
        if(secondFloorLight!=null)
        {
            string signal=secondFloorLight.signal,observation=secondFloorLight.observation;
            secondFloorLight.signal="n2.light2.checked";
            secondFloorLight.observation="Looks steady right now. I'll put that in the report.";
            restore.Add(()=>{if(secondFloorLight!=null){secondFloorLight.signal=signal;secondFloorLight.observation=observation;}});
            Target(transform,"Check the corridor lights",new Vector3(0,4.67f,6.5f),new Vector3(.77f,.34f,.88f),
                ()=>story.Working&&!Has("n2.light2.checked")&&Near(middle-Vector3.up*2.55f,1.85f),
                ()=>secondFloorLight.Interact(scan));
        }
        fixture=all.Where(t=>t.name=="Fluorescent Light"&&t.parent!=null&&
                t.parent.name=="Residential Corridor"&&Mathf.Abs(t.position.y-tubeSite.y)<.6f&&
                Mathf.Abs(t.position.x-tubeSite.x)<1.4f)
            .OrderBy(t=>(t.position-tubeSite).sqrMagnitude).FirstOrDefault();
        if(fixture!=null)
        {
            tubeSite=fixture.position;
            fixtureLights=fixture.GetComponentsInChildren<Light>();
            brokenEmitters=fixture.GetComponentsInChildren<Transform>().Where(t=>t.name=="Diffuser"||
                t.name.Contains("fluorescent_lights_",StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach(var item in brokenEmitters)
            {
                bool enabled=item.gameObject.activeSelf;
                restore.Add(()=>{if(item!=null)item.gameObject.SetActive(enabled);});
            }
            foreach(var item in fixtureLights)
            {
                bool enabled=item.enabled;
                restore.Add(()=>{if(item!=null)item.enabled=enabled;});
            }
        }
        officeGlass=all.FirstOrDefault(t=>t.name=="Reception Glass"&&Vector3.Distance(t.position,reception)<.1f);
        var real=all.FirstOrDefault(t=>t.name=="fire-extinguisher"&&Vector3.Distance(t.position,cabinetSite)<.12f);
        if(real==null)return;
        extinguisher=Instantiate(real,transform,true);
        foreach(var collider in extinguisher.GetComponentsInChildren<Collider>())collider.enabled=false;
        bool old=real.gameObject.activeSelf;
        real.gameObject.SetActive(false);
        restore.Add(()=>{if(real!=null)real.gameObject.SetActive(old);});
        extinguisher.position+=new Vector3(.03f,.22f,0);
        var enamel=NightMaterial("Worn extinguisher cabinet enamel",new Color(.235f,.108f,.076f),.67f,.30f);
        var frame=cabinetSite+new Vector3(.045f,.58f,0);
        Piece("Fire cabinet · rear",transform,frame+Vector3.right*.15f,new Vector3(.038f,.78f,.40f),enamel);
        Piece("Fire cabinet · shelf",transform,frame-Vector3.up*.38f,new Vector3(.32f,.036f,.40f),enamel);
        Piece("Fire cabinet · top",transform,frame+Vector3.up*.38f,new Vector3(.32f,.036f,.40f),enamel);
        Piece("Fire cabinet · side A",transform,frame+Vector3.forward*.195f,new Vector3(.32f,.78f,.033f),enamel);
        Piece("Fire cabinet · side B",transform,frame-Vector3.forward*.195f,new Vector3(.32f,.78f,.033f),enamel);
        var panel=Piece("Fire cabinet · door",transform,frame-Vector3.right*.18f,new Vector3(.028f,.77f,.41f),enamel);
        Piece("Cabinet pull",panel,panel.position+new Vector3(-.024f,0,.145f),new Vector3(1.15f,.13f,.085f),enamel);
        cabinetDoor=Hinge(panel,"Fire cabinet hinge",panel.position-Vector3.forward*.197f,false);
    }

    IEnumerator FourKnocks()
    {
        Mark("n2.fourknocks.heard");
        var clip=Resources.Load<AudioClip>("Audio/Door Knock");
        for(int strike=0;strike<4;strike++)
        {
            Cue(clip,reception,.57f,8,1.12f);
            yield return new WaitForSeconds(strike==2?.32f:.26f);
        }
        fourKnocksActive=true;
        for(float t=0;t<7f&&fourKnocksActive&&story.IsInArea("office.zone");t+=Time.deltaTime)yield return null;
        fourKnocksActive=false;
        Mark("n2.fourknocks.done");
    }

    void AnswerFourKnocks()
    {
        if(!fourKnocksActive)return;
        fourKnocksActive=false;
        Mark("n2.fourknocks.violation");
        story.MinorViolation();
    }

    void UpdatePatrol(Vector3 p)
    {
        int floor=1+Mathf.RoundToInt(p.y/2.9f);
        bool corridor=floor>=2&&floor<=6&&Mathf.Abs(p.y-(floor-1)*2.9f)<.45f&&Mathf.Abs(p.x)<1.52f&&p.z>5.8f&&p.z<11.9f;
        if(Has("n2.tube.broken"))DisableTube();
        if(stepsRunning)
        {
            if(!story.RuleEncounterActive){stepsRunning=false;return;}
            var view=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up);
            if(Has("n2.steps.turned")&&!stepsFlash&&Vector3.Angle(view,stepsDirection)<32)
            {
                stepsFlash=true;
                Cue(NightSound.Step,p+stepsDirection*1.15f+Vector3.up*.10f,.93f);
                StartCoroutine(ForwardFlicker());
            }
            if(Time.time-stepsStarted>5&&!corridor&&Vector3.Distance(p,stepsStart)>3.2f)
                Mark("n2.steps.safe");
            return;
        }
        if(!CanScare||!corridor)return;
        if(fixture!=null&&floor==5&&!Has("n2.tube.broken")&&
#if UNITY_EDITOR
            (developmentEvent==null||developmentEvent=="N2-10")&&
#endif
            Mathf.Abs(p.z-tubeSite.z)<1.30f)
        {
            StartScare(BurstTube());
            return;
        }
        if(!feetMoving||movementTime<.24f)return;
        if(extinguisher!=null&&!Has("n2.cabinet.done")&&floor==3&&Mathf.Abs(p.z-9)<1.17f)
        {
            StartScare(FallingExtinguisher());
            return;
        }
        if(p.z>6.8f&&p.z<9.4f&&!ResidentOnPatrolFloor(yuri,p)&&!ResidentOnPatrolFloor(sato,p))
            TryStartFollowing(p);
    }

    static bool ResidentOnPatrolFloor(NarrativeActor resident,Vector3 player)=>
        resident!=null&&resident.gameObject.activeInHierarchy&&Mathf.Abs(resident.transform.position.y-player.y)<1.25f&&
        (resident.transform.position-player).sqrMagnitude<20.25f;

    bool TryStartFollowing(Vector3 position)
    {
        if(Has("horror.complete.n2.steps")||story.FinishedWorkCount<2||Time.time<stepsRetry)return false;
        var view=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        if(Mathf.Abs(view.z)<.65f)return false;
        stepsRetry=Time.time+1.25f;
        Mark("n2.steps.begin");
        if(story.ActiveRuleId!="n2.steps")return false;
        stepsDirection=view;
        stepsStart=position;
        stepsStarted=Time.time;
        stepsRunning=true;
        return true;
    }

    IEnumerator ForwardFlicker()
    {
        var lights=Objects<Light>().Where(l=>l.enabled&&Vector3.Distance(l.transform.position,WorkPosition+Vector3.up*2.4f)<3.4f&&l.transform.position.y>WorkPosition.y+1f)
            .OrderBy(l=>Vector3.Distance(l.transform.position,WorkPosition+stepsDirection*1.4f)).Take(2).ToArray();
        var levels=lights.Select(l=>l.intensity).ToArray();
        for(int pulse=0;pulse<5;pulse++)
        {
            for(int i=0;i<lights.Length;i++)if(lights[i]!=null)lights[i].intensity=pulse%2==0?levels[i]*.07f:levels[i];
            yield return new WaitForSeconds(pulse==2?.14f:.08f);
        }
        for(int i=0;i<lights.Length;i++)if(lights[i]!=null)lights[i].intensity=levels[i];
    }

    IEnumerator FallingExtinguisher()
    {
        Mark("n2.cabinet.done");
        for(float t=0;t<.22f;t+=Time.deltaTime)
        {cabinetDoor.rotation=Quaternion.Euler(0,Mathf.SmoothStep(0,102,t/.22f),0);yield return null;}
        Cue(NightSound.Latch,cabinetSite+Vector3.up*.8f,.85f);
        Vector3 start=extinguisher.position;
        for(float t=0;t<.46f;t+=Time.deltaTime)
        {
            float a=t/.46f;
            extinguisher.position=start+new Vector3(-.51f*a,.25f*a-.43f*a*a,.15f*a);
            extinguisher.rotation=Quaternion.Euler(0,-90,-85*a);
            yield return null;
        }
        var landed=new Vector3(start.x-.51f,5.94f,start.z+.15f);
        extinguisher.position=landed;
        extinguisher.rotation=Quaternion.Euler(0,-90,-90);
        PlayerFearAudio.Scare();
        Cue(Resources.Load<AudioClip>("Audio/Extinguisher Floor Impact"),landed,.80f,15,2.4f);
        story.PlayDialogue("n2.extinguisher");
        for(float t=0;t<.89f;t+=Time.deltaTime)
        {
            float a=1-Mathf.Pow(1-t/.89f,2);
            extinguisher.position=new Vector3(landed.x,5.94f,landed.z+.48f*a);
            extinguisher.rotation=Quaternion.Euler(85*a,-90,-90);
            yield return null;
        }
        yield return new WaitForSeconds(.72f);
        for(float t=0;t<1.4f;t+=Time.deltaTime)
        {cabinetDoor.rotation=Quaternion.Euler(0,Mathf.SmoothStep(102,0,t/1.4f),0);yield return null;}
        cabinetDoor.rotation=Quaternion.identity;
    }

    IEnumerator BurstTube()
    {
        yield return new WaitForSeconds(.18f);
        var flash=new GameObject("Failed fluorescent tube flash").AddComponent<Light>();
        flash.transform.SetParent(transform,false);flash.transform.position=tubeSite-Vector3.up*.18f;
        flash.color=new Color(.85f,.92f,1);flash.range=4;flash.intensity=3.8f;
        yield return new WaitForSeconds(.065f);
        Destroy(flash.gameObject);
        Mark("n2.tube.broken");
        DisableTube();
        Cue(Resources.Load<AudioClip>("Audio/Light Breaking"),tubeSite,.80f,15,2.4f);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Fluorescent);
        story.CloseScare(CloseRangeScares.Shot.Dark,tubeSite-Vector3.up*.30f,impactAlreadyPlaying:true);
        story.PlayDialogue("n2.tube");
        story.SetMaintenance("N2-TUBE","Open");
        story.AddRecord("Broken 5F tube","One ceiling tube shattered on 5F. The other corridor lights still work.");
        var glass=NightMaterial("Shattered frosted glass",new Color(.54f,.59f,.60f),.39f,.13f);
        for(int i=0;i<15;i++)
        {
            var shard=Piece("Fallen tube shard",transform,tubeSite+new Vector3(UnityEngine.Random.Range(-.26f,.26f),-.08f,UnityEngine.Random.Range(-.39f,.39f)),
                new Vector3(.008f,.008f,UnityEngine.Random.Range(.015f,.05f)),glass);
            var body=shard.gameObject.AddComponent<Rigidbody>();
            body.mass=.003f;shard.GetComponent<Collider>().enabled=true;
            shard.gameObject.layer=Physics.IgnoreRaycastLayer;
            body.linearVelocity=new Vector3(UnityEngine.Random.Range(-.4f,.4f),-.4f,UnityEngine.Random.Range(-.4f,.4f));
            body.angularVelocity=UnityEngine.Random.insideUnitSphere*6;
        }
        yield return new WaitForSeconds(.5f);
    }

    void DisableTube()
    {
        if(fixture==null)return;
        foreach(var source in fixtureLights) if(source!=null&&source.enabled)source.enabled=false;
        foreach(var emitter in brokenEmitters) if(emitter!=null&&emitter.gameObject.activeSelf)emitter.gameObject.SetActive(false);
    }

    IEnumerator WindowHit()
    {
        Mark("n2.window.done");
        Cue(Resources.Load<AudioClip>("Audio/Entity/Window Pressure"),reception+Vector3.right*.12f,.92f,14);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Window);
        story.CloseScare(CloseRangeScares.Shot.Glass,officeGlass!=null?officeGlass.position:reception,impactAlreadyPlaying:true);
        story.PlayDialogue("n2.window");
        if(officeGlass==null)yield break;
        var initial=officeGlass.localPosition;
        for(float t=0;t<.47f;t+=Time.deltaTime)
        {
            officeGlass.localPosition=initial+Vector3.forward*(.011f*Mathf.Sin(t*98)*Mathf.Exp(-t*10));
            yield return null;
        }
        officeGlass.localPosition=initial;
    }

    IEnumerator DistantCall()
    {
        Mark("n2.po.done");
        var clip=story.definition.horror.distantVocalization;
        if(clip!=null)
        {
            Cue(clip,new Vector3(-.73f,1.70f,9.15f),.51f,20);
            yield return new WaitForSeconds(clip.length+.35f);
            if(story.IsInArea("office.zone"))story.PlayDialogue("n2.po");
        }
    }

    void RestoreSceneProps()
    {
        if(hasRestored)return;
        hasRestored=true;
        if(motor!=null)motor.Stop();
        foreach(var action in restore)action();
        foreach(var material in generatedMaterials)if(material!=null)Destroy(material);
        foreach(var sound in sounds.Values)if(sound!=null)Destroy(sound);
        if(motor!=null&&motor.clip!=null)Destroy(motor.clip);
    }
}
