using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal sealed partial class NightTwoScene
{
    readonly List<Action> restore=new();
    Transform washer,washerDrum,washerDoor,roomDoor,plug,cabinetDoor,extinguisher,officeGlass,fixture;
    Transform utilityGate;
    NarrativeInteractable secondFloorLight;
    AudioSource motor;
    LineRenderer cable;
    Light[] fixtureLights;
    Transform[] brokenEmitters;
    Transform hair;
    Quaternion washerNeutral;
    bool washerOpened,roomOpened,washerRunning,drumScare,hasRestored,stepsRunning,stepsFlash,washerExitPending;
    float stepsStarted,washerStarted,washerExitTime=-1;
    float[] hallExposure=new float[7];
    Vector3 washerFront=new Vector3(-2.72f,6.24f,7.97f);
    Vector3 socket=new Vector3(-2.72f,6.30f,7.52f);
    Vector3 loosePlug=new Vector3(-2.45f,6.10f,7.51f);
    static readonly Vector3 cabinetSite=new Vector3(1.73f,5.80f,9.0f);
    static readonly Vector3 tubeSite=new Vector3(0,14.15f,6.50f);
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
        });
        return pivot;
    }

    void BuildLaundry()
    {
        var all=Objects<Transform>();
        var template=all.FirstOrDefault(t=>t.name=="washing-machine"&&t.parent!=null&&t.parent.name=="Room 306");
        var door=all.Where(t=>t.name=="Apartment Door"&&Mathf.Abs(t.position.x+1.94f)<.12f&&Mathf.Abs(t.position.y-5.8f)<.09f)
            .OrderBy(t=>Mathf.Abs(t.position.z-8.20f)).FirstOrDefault();
        if(template==null||door==null||Mathf.Abs(door.position.z-8.20f)>.17f)return;
        var authoredLeaf=door.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Door Leaf");
        if(authoredLeaf!=null)
        {
            // Move only a runtime copy of the leaf. The scene's meshes are restored on detach.
            var duplicate=Instantiate(authoredLeaf.gameObject,transform,true);
            duplicate.name="Room 305 hinged door leaf";
            roomDoor=Hinge(duplicate.transform,"Room 305 hinge",new Vector3(-1.945f,5.80f,8.57f),false);
            authoredLeaf.gameObject.SetActive(false);
            restore.Add(()=>{if(authoredLeaf!=null)authoredLeaf.gameObject.SetActive(true);});
        }
        utilityGate=door.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Security Gate");
        if(utilityGate!=null)
        {
            bool active=utilityGate.gameObject.activeSelf;
            utilityGate.gameObject.SetActive(false);
            restore.Add(()=>{if(utilityGate!=null)utilityGate.gameObject.SetActive(active);});
        }
        OpenAlcoveInCorridorWall(all);

        Material FloorMaterial(Transform source)=>source.GetComponent<MeshRenderer>()?.sharedMaterial;
        var floorMat=template.parent.GetComponentsInChildren<Transform>().Where(t=>t.name.Contains("Floor")).Select(FloorMaterial).FirstOrDefault(m=>m!=null)
            ??NightMaterial("305 terrazzo",new Color(.20f,.21f,.19f),.87f);
        var wallMat=template.parent.GetComponentsInChildren<Transform>().Where(t=>t.name.Contains("Wall")).Select(FloorMaterial).FirstOrDefault(m=>m!=null)
            ??NightMaterial("305 aged wall",new Color(.39f,.38f,.29f),.88f);
        Piece("305 service alcove · floor",transform,new Vector3(-2.88f,5.75f,7.98f),new Vector3(1.86f,.10f,.96f),floorMat,solid:true);
        Piece("305 service alcove · rear wall",transform,new Vector3(-3.81f,7.07f,7.99f),new Vector3(.10f,2.55f,1.06f),wallMat,solid:true);
        Piece("305 service alcove · sidewall",transform,new Vector3(-2.88f,7.07f,7.49f),new Vector3(1.83f,2.55f,.09f),wallMat,solid:true);
        Piece("305 service alcove · return wall",transform,new Vector3(-2.88f,7.07f,8.43f),new Vector3(1.83f,2.55f,.09f),wallMat,solid:true);
        Piece("305 service alcove · ceiling",transform,new Vector3(-2.9f,8.35f,7.99f),new Vector3(1.86f,.11f,1.04f),wallMat,solid:true);
        var fixtureRoot=new GameObject("305 utility spill").transform;
        fixtureRoot.SetParent(transform,false);fixtureRoot.position=new Vector3(-2.58f,8.18f,7.98f);
        var light=fixtureRoot.gameObject.AddComponent<Light>();
        light.range=3.3f;light.intensity=1.6f;light.type=LightType.Point;light.shadows=LightShadows.Hard;
        light.color=new Color(.86f,.91f,.78f);

        washer=Instantiate(template,transform,true);
        washer.name="Room 305 washing machine";
        washer.position=new Vector3(-3.04f,5.802f,7.97f);
        washer.rotation=Quaternion.Euler(0,90,0);
        washerNeutral=washer.rotation;
        var washerParts=washer.GetComponentsInChildren<Transform>(true);
        var washerLeaf=washerParts.FirstOrDefault(t=>t.name=="door");
        if(washerLeaf!=null)washerDoor=Hinge(washerLeaf,"Washing machine hinge",washerFront+new Vector3(0,0,-.21f),false);
        washerDrum=washerParts.FirstOrDefault(t=>t.name=="drum");
        var plastic=NightMaterial("Dark plug moulding",new Color(.075f,.072f,.06f),.72f);
        Piece("305 wall socket",transform,socket+new Vector3(0,0,-.055f),new Vector3(.14f,.091f,.025f),
            NightMaterial("Old ivory socket plate",new Color(.52f,.45f,.32f),.67f));
        plug=Piece("305 mains plug",transform,socket,new Vector3(.059f,.047f,.081f),plastic);
        var prong=NightMaterial("Plug brass prongs",new Color(.41f,.31f,.12f),.39f,.75f);
        Piece("Left prong",plug,socket+new Vector3(-.013f,0,-.053f),new Vector3(.1f,.28f,.35f),prong);
        Piece("Right prong",plug,socket+new Vector3(.013f,0,-.053f),new Vector3(.1f,.28f,.35f),prong);
        cable=new GameObject("Washer power lead").AddComponent<LineRenderer>();
        cable.transform.SetParent(transform,false);cable.sharedMaterial=plastic;cable.widthMultiplier=.012f;cable.positionCount=19;
        cable.numCornerVertices=3;cable.numCapVertices=2;
        motor=Emitter("305 drum motor",washerFront,8);
        motor.clip=MakeSound(NightSound.Washer);motor.loop=true;motor.volume=.35f;
        Target(transform,"Open Room 305",new Vector3(-1.773f,6.93f,8.14f),new Vector3(.21f,.58f,.53f),
            ()=>story.Working&&!roomOpened,()=>roomOpened=true);
        Target(transform,"Inspect the washing machine",washerFront+new Vector3(.19f,.35f,0),new Vector3(.27f,.36f,.55f),
            ()=>story.Working&&roomOpened&&!Has("n2.washer.checked"),InspectWasher);
        Target(transform,"Unplug the washing machine",socket+new Vector3(.10f,.01f,.04f),new Vector3(.21f,.15f,.18f),
            ()=>story.Working&&roomOpened&&Has("n2.washer.checked")&&!Has("n2.washer.unplugged")&&!drumScare,Unplug);
        Target(transform,"Open the washer door",washerFront+new Vector3(.15f,.03f,0),new Vector3(.12f,.35f,.40f),
            ()=>story.Working&&roomOpened&&Has("n2.washer.restarted")&&LaundryActive&&!washerOpened&&!drumScare,OpenWasher);
    }

    void OpenAlcoveInCorridorWall(Transform[] sceneParts)
    {
        const float start=7.758f, end=8.56f;
        foreach(var part in sceneParts)
        {
            if(part.parent==null||part.parent.name!="Residential Corridor"||
                (part.name!="Plaster Wall"&&part.name!="Tiled Wall"&&part.name!="Skirting")||
                Mathf.Abs(part.position.x+2.09f)>.17f||part.position.y<5.79f||part.position.y>8.35f||
                !part.TryGetComponent<BoxCollider>(out var collider))continue;
            var bounds=collider.bounds;
            if(bounds.min.z>=start||bounds.max.z<=end)continue;
            void KeepSegment(float a,float b)
            {
                var copy=Instantiate(part,transform,true);
                copy.name=part.name+" · beside 305";
                Vector3 scale=copy.localScale;
                scale.z*=(b-a)/bounds.size.z;
                copy.localScale=scale;
                Vector3 position=copy.position;
                position.z+=(a+b)*.5f-bounds.center.z;
                copy.position=position;
            }
            KeepSegment(bounds.min.z,start);
            KeepSegment(end,bounds.max.z);
            part.gameObject.SetActive(false);
            restore.Add(()=>{if(part!=null)part.gameObject.SetActive(true);});
        }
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
        Cue(NightSound.Latch,socket,.52f,6);
        story.PlayDialogue("n2.unplugged");
        Mark("n2.washer.unplugged");
    }

    void OpenWasher()
    {
        if(!LaundryActive||!story.RuleEncounterActive)return;
        story.Publish(StoryEventKind.DoorOpened,"n2.washer.lid");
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
        for(float t=0;t<.72f;t+=Time.deltaTime)
        {
            hair.localScale=new Vector3(Mathf.SmoothStep(.10f,.9f,t/.72f),1,1);
            yield return null;
        }
        yield return new WaitForSeconds(.50f);
        washerOpened=false;
        Cue(NightSound.Metal,washerFront,.78f);
        hair.gameObject.SetActive(false);
        washerRunning=false;
        drumScare=false;
        Mark("n2.laundry.exit");
    }

    void MakeDrumHair()
    {
        hair=new GameObject("Wet strands inside drum").transform;
        hair.SetParent(transform,false);hair.position=washerFront+new Vector3(-.01f,0,0);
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
        bool disconnected=Has("n2.washer.unplugged");
        float dt=Time.deltaTime;
        if(!disconnected&&!washerRunning&&!Has("n2.washer.checked")&&(roomOpened||Near(washerFront-Vector3.up*.85f,2.5f)))washerRunning=true;
        if(disconnected&&Has("n2.laundry.finished")&&!drumScare)washerRunning=false;
        if(roomDoor!=null)roomDoor.rotation=Quaternion.RotateTowards(roomDoor.rotation,Quaternion.Euler(0,roomOpened?78:0,0),dt*135);
        if(washerDoor!=null)washerDoor.rotation=Quaternion.RotateTowards(washerDoor.rotation,Quaternion.Euler(0,washerOpened?67:0,0),dt*(washerOpened?210:410));
        plug.position=Vector3.MoveTowards(plug.position,disconnected?loosePlug:socket,dt*.64f);
        plug.rotation=Quaternion.RotateTowards(plug.rotation,disconnected?Quaternion.Euler(0,55,-17):Quaternion.identity,dt*180);
        DrawCable();
        if(washerRunning&&!motor.isPlaying)motor.Play();
        if(!washerRunning&&motor.isPlaying)motor.Stop();
        if(washerRunning)
        {
            if(washerDrum!=null)washerDrum.Rotate(Vector3.right,dt*(disconnected?880:285),Space.World);
            washer.rotation=washerNeutral*Quaternion.Euler(0,.17f*Mathf.Sin(Time.time*107),.24f*Mathf.Sin(Time.time*76));
        }
        else washer.rotation=washerNeutral;
        if(!LaundryActive)return;
        if(!Has("n2.washer.restarted"))
        {
            bool onThirdFloor=Mathf.Abs(p.y-5.8f)<.55f;
            if(onThirdFloor&&p.x>-2.16f)washerExitPending=true;
            if(washerExitPending&&Free&&!story.RuleEncounterActive&&!ScarePlaying&&onThirdFloor)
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
            if(Near(washerFront-Vector3.up*.65f,3.6f))washerExitTime=-1;
            else if(washerExitTime<0)washerExitTime=Time.time;
            else if(Time.time-washerExitTime>1.2f)Mark("n2.laundry.exit");
        }
    }

    void DrawCable()
    {
        Vector3 start=washer.position+new Vector3(-.17f,.23f,-.18f);
        Vector3 end=plug.position+Vector3.forward*.038f;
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
        fixture=all.FirstOrDefault(t=>t.name=="Fluorescent Light"&&Vector3.Distance(t.position,tubeSite)<.12f);
        if(fixture!=null)
        {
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

    void UpdatePatrol(Vector3 p)
    {
        int floor=1+Mathf.RoundToInt(p.y/2.9f);
        bool corridor=floor>=2&&floor<=6&&Mathf.Abs(p.y-(floor-1)*2.9f)<.45f&&Mathf.Abs(p.x)<1.52f&&p.z>5.8f&&p.z<11.9f;
        if(corridor&&Free&&feetMoving)
        {
            hallExposure[floor]+=Time.deltaTime;
            if(!Has("n2.patrol."+floor)&&hallExposure[floor]>1.1f)Mark("n2.patrol."+floor);
        }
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
        if(!CanScare||!corridor||!feetMoving||movementTime<.24f)return;
        if(extinguisher!=null&&!Has("n2.cabinet.done")&&floor==3&&Mathf.Abs(p.z-9)<1.17f)
        {
            StartScare(FallingExtinguisher());
            return;
        }
        if(Has("horror.complete.n2.steps")&&fixture!=null&&floor==5&&!Has("n2.tube.broken")&&
#if UNITY_EDITOR
            (developmentEvent==null||developmentEvent=="N2-10")&&
#endif
            Mathf.Abs(p.z-6.5f)<1.30f&&Has("n2.yuri.met")&&Done("n2.laundry"))
        {
            StartScare(BurstTube());
            return;
        }
        if(!Has("horror.complete.n2.steps")&&story.FinishedWorkCount>=2&&Time.time>=stepsRetry&&p.z>6.8f&&p.z<9.4f&&
            (yuri==null||!yuri.gameObject.activeInHierarchy||!Near(yuri.transform.position,4.5f))&&
            (sato==null||!sato.gameObject.activeInHierarchy||!Near(sato.transform.position,4.5f)))
        {
            var view=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
            if(Mathf.Abs(view.z)<.65f)return;
            stepsRetry=Time.time+1.25f;
            Mark("n2.steps.begin");
            if(story.RuleEncounterActive)
            {
                stepsDirection=view;stepsStart=p;stepsStarted=Time.time;stepsRunning=true;
            }
        }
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
        Cue(NightSound.Metal,extinguisher.position,.98f);
        story.PlayDialogue("n2.extinguisher");
        var landed=extinguisher.position;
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
        Cue(NightSound.Bang,tubeSite,.64f);
        yield return new WaitForSeconds(.18f);
        var flash=new GameObject("Failed fluorescent tube flash").AddComponent<Light>();
        flash.transform.SetParent(transform,false);flash.transform.position=tubeSite-Vector3.up*.18f;
        flash.color=new Color(.85f,.92f,1);flash.range=4;flash.intensity=3.8f;
        yield return new WaitForSeconds(.065f);
        Destroy(flash.gameObject);
        Mark("n2.tube.broken");
        DisableTube();
        Cue(NightSound.Glass,tubeSite,1);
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
        Cue(NightSound.Window,reception+Vector3.right*.12f,1f,14);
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
