using System;
using System.Collections;
using System.Linq;
using UnityEngine;

internal sealed partial class NightFourScene
{
    bool cabinetScare;
    float stairCameraUntil;
    GameObject stairCameraPrints;
    readonly Vector3 corridorStart=new(0,5.84f,6.0f);
    readonly Vector3 poStart=new(0,11.64f,7.35f);

    void TickElectricalScares()
    {
        if(!Has("outage")&&!Has("instability.done")&&
            (Done("supply")||InOffice&&Has("leak.done")))
        {
            StartEvent("N4-06",Instability());
            return;
        }
        if(!Has("power.restored")&&Has("outage"))
        {
            if(!Has("prints.done")&&Feet.x< -2.54f&&Feet.z>10.23f&&Feet.y<-.09f&&Feet.y>-.76f)
                StartEvent("N4-09",UpwardFootprints());
            else if(mainPanel!=null&&!Has("cabinet.done")&&Near(mainPanel.position,2.7f))
                StartEvent("N4-08",CabinetImpact());
            else if(Feet.x< -2.54f&&Feet.z>9.0f&&Feet.y>-.12f&&!Has("stair.camera.seen"))
                ArmStairCamera();
        }
        if(!Has("power.restored"))return;
        if(stairCameraPrints!=null&&Time.time>stairCameraUntil)Destroy(stairCameraPrints);
        if(!Has("dark.done")&&InPatrolCorridor(corridorStart.y))StartEvent("N4-10",CorridorBlackout());
        else if(!Has("po.done")&&InPatrolCorridor(poStart.y))StartEvent("N4-11",Vocalization());
        else if(!Has("firedoor.done"))
        {
            var door=SceneComponents<StairAccessDoor>().FirstOrDefault(item=>item.name=="Stairwell Door"&&item.open&&
                item.transform.position.y>1&&item.transform.position.y<10&&Near(item.transform.position,1.65f));
            if(door!=null)StartEvent("N4-12",SlamStairDoor(door));
        }
        if(Has("board.altered")&&!Has("candle.done")&&Near(CandlePoint,2.2f)&&sequence==null)
            StartEvent("N4-17",InfantCry());
    }

    bool InPatrolCorridor(float floorHeight) =>
        Mathf.Abs(Feet.y-floorHeight)<.4f&&Mathf.Abs(Feet.x)<1.4f&&Feet.z is >=5.7f and <=9.75f;

    IEnumerator Instability()
    {
        Stage="Incoming power fluctuates";
        var lamp=SceneComponents<Light>().Where(light=>light.enabled&&light.type!=LightType.Directional)
            .OrderBy(light=>(light.transform.position-Feet).sqrMagnitude).FirstOrDefault();
        var monitor=SceneComponents<CctvMonitor>().FirstOrDefault();
        if(monitor!=null)undo.Add(()=>{if(monitor!=null)monitor.SetTemporaryPowerOff(false);});
        if(lamp!=null)StartCoroutine(Flicker(lamp,.8f,.12f));
        yield return new WaitForSeconds(.40f);
        if(monitor!=null)monitor.SetTemporaryPowerOff(true);
        yield return new WaitForSeconds(.67f);
        if(monitor!=null)monitor.SetTemporaryPowerOff(false);
        Mark("instability.done");
    }

    IEnumerator MirrorFailure(int previewStage=0)
    {
        if(lift==null||!lift.Moving||!lift.IsInside(scan.transform)||!Arm("mirror"))yield break;
        Stage="Emergency lighting";
        lift.HoldForPowerFailure();
        bool selectedThirdFloor=false;
        bool avoidSpins=GameOptions.Current.avoidRequiredSpins;
        var turns=new ElevatorRuleTurns(3,avoidSpins);
        lift.EmergencyFloorPressed=_=>selectedThirdFloor=true;
        undo.Add(()=>{if(lift!=null)lift.EmergencyFloorPressed=null;});
        CutMainPower();
        var mirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
        var emergency=MakeLight("Cabin emergency lamp",lift.cabin.TransformPoint(new Vector3(0,2.05f,.82f)),new Color(1,.59f,.33f),.38f,2.55f);
        emergency.transform.SetParent(lift.cabin,true);
        var displayBits=lift.displays.Where(display=>display!=null)
            .SelectMany(display=>display.segments.Concat(new[]{display.upArrow,display.downArrow,display.basementPrefix}))
            .Where(renderer=>renderer!=null&&renderer.enabled).Distinct().ToArray();
        foreach(var renderer in displayBits)renderer.enabled=false;
        undo.Add(()=>{foreach(var renderer in displayBits)if(renderer!=null)renderer.enabled=true;});
        Sound("Mechanical brake",lift.cabin.position+Vector3.up*2.2f,
            Resources.Load<AudioClip>("Audio/Entity/Window Pressure"),.73f,7);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle,PlayerFearAudio.Context.Elevator);
        StartCoroutine(InterfereFlashlight());
        if(previewStage<4)Say("stop");
        yield return new WaitForSeconds(previewStage>=4?.3f:1.5f);
        Stage=avoidSpins?"Press 3, then hold your view steady for six seconds":"Press 3, then turn around three times";
        if(mirror!=null&&previewStage<6)StartCoroutine(MirrorAnomaly(mirror));
        for(float time=0;time<31f&&!story.FatalSequenceActive&&!turns.Complete;)
        {
            bool engaged=!scan.phoneOpen&&!scan.documentOpen&&!scan.menuOpen;
            turns.Observe(Eyes.forward,Time.deltaTime,engaged&&selectedThirdFloor);
            if(engaged)time+=Time.deltaTime;
            yield return null;
        }
        lift.EmergencyFloorPressed=null;
        if(!turns.Complete&&!story.FatalSequenceActive)Breach("mirror");
        if(story.FatalSequenceActive)yield break;
        if(turns.Complete)Mark("mirror.followed");
        Stage="Emergency recovery";
        EndRule("mirror");
        foreach(var renderer in displayBits)if(renderer!=null)renderer.enabled=true;
        lift.ResumeAtNearestLanding();
        while(lift.Moving||lift.DoorAmount<.8f)yield return null;
        Destroy(emergency.gameObject,3);
        AnnouncePowerRestoration();
    }

    void CutMainPower()
    {
        BuildingPower.SetMain(false);
        Mark("outage");
        ReleaseEmergencyStairs();
    }

    void AnnouncePowerRestoration()
    {
        AssignPowerRestoration();
        story.Presentation.Objective("Restore main power","B1 · Electrical room. Take the stairs.");
        Say("outage");
    }

    void AssignPowerRestoration()
    {
        if(!Has("outage")||Has("restore.assigned"))return;
        story.Send("Supervisor","Looks like we've lost power.",messageId:"n4.outage.notice");
        story.Send("Supervisor","Take the stairs to B1 and reset the main breaker. The B1 maintenance key is on the office key board.",
            messageId:"n4.restore.request");
        Mark("restore.assigned");
        story.SetManagementNotice("Power failure","Take the stairs to B1. Reset the main breaker in the electrical room.");
    }

    void ReleaseEmergencyStairs()
    {
        foreach(var door in SceneComponents<StairAccessDoor>().Where(item=>item.name=="Stairwell Door"&&item.basementAccess==null))
        {
            bool locked=door.locked;
            door.locked=false;
            undo.Add(()=>{if(door!=null)door.locked=locked;});
        }
    }

    IEnumerator MirrorAnomaly(ApartmentMirror mirror)
    {
        var animator=scan.GetComponentsInChildren<Animator>(true)
            .FirstOrDefault(item=>item.isHuman&&item.avatar!=null);
        var head=animator!=null?animator.GetBoneTransform(HumanBodyBones.Head):null;
        var chest=animator!=null?animator.GetBoneTransform(HumanBodyBones.Chest):null;
        var reflectionPoint=mirror.transform.position;
        var towardsCabin=Vector3.ProjectOnPlane(lift.cabin.TransformPoint(new Vector3(0,1.2f,.80f))-reflectionPoint,Vector3.up).normalized;
        if(towardsCabin.sqrMagnitude<.1f)towardsCabin=-mirror.transform.forward;
        var right=Vector3.Cross(Vector3.up,towardsCabin);
        float ground=lift.cabin.position.y;
        var whiteAt=new Vector3(reflectionPoint.x,ground,reflectionPoint.z)+towardsCabin*1.13f+right*.30f;
        var facingMirror=Vector3.ProjectOnPlane(reflectionPoint-whiteAt,Vector3.up).normalized;
        var apparition=SpawnPartialFigure(whiteAt,facingMirror,HasshakuPlacement.IndoorHeight,mirror.reflectionCamera,true,bend:true);
        if(apparition!=null)
        {
            var rig=apparition.GetComponentInChildren<Animator>();
            var hat=apparition.GetComponentsInChildren<Renderer>().FirstOrDefault(part=>part.name=="Hat");
            var roof=lift.cabin.GetComponentsInChildren<Renderer>().FirstOrDefault(part=>part.name=="Cabin Ceiling");
            if(rig!=null&&hat!=null&&roof!=null)
                new HasshakuMotion(rig,null).FitStandingBend(hat,roof.bounds.min.y-.07f,facingMirror);
            var reflectionLight=MakeLight("Mirror apparition light",whiteAt+facingMirror*.5f+Vector3.up*1.45f,
                new Color(1,.53f,.40f),.75f,1.85f);
            reflectionLight.cullingMask=PhoneCameraSubject.Mask;
            reflectionLight.transform.SetParent(apparition.transform,true);
            apparition.SetActive(false);
        }
        Quaternion delayedHead=head!=null?head.localRotation:Quaternion.identity;
        Quaternion delayedChest=chest!=null?chest.localRotation:Quaternion.identity;
        float turn=0;
        bool stingerPlayed=false;
        mirror.StageReflection=()=>
        {
            Quaternion liveHead=head!=null?head.localRotation:Quaternion.identity;
            Quaternion liveChest=chest!=null?chest.localRotation:Quaternion.identity;
            if(head!=null)head.localRotation=delayedHead*Quaternion.Euler(6,turn,turn*.23f);
            if(chest!=null)chest.localRotation=delayedChest;
            return ()=>{if(head!=null)head.localRotation=liveHead;if(chest!=null)chest.localRotation=liveChest;};
        };
        undo.Add(()=>{if(mirror!=null)mirror.StageReflection=null;});
        StartCoroutine(Flicker(mirror.GetComponentInChildren<Light>(),.2f,.62f));
        for(float time=0;lift.EmergencyHold&&!story.FatalSequenceActive;)
        {
            bool viewAvailable=!scan.phoneOpen&&!scan.documentOpen&&!scan.menuOpen;
            if(viewAvailable)time+=Time.deltaTime;
            if(time<2.2f)
            {
                if(head!=null)delayedHead=Quaternion.Slerp(delayedHead,head.localRotation,Time.deltaTime*2);
                if(chest!=null)delayedChest=Quaternion.Slerp(delayedChest,chest.localRotation,Time.deltaTime*2);
            }
            turn=Mathf.Lerp(0,28,Mathf.InverseLerp(2,6.4f,time));
            if(apparition!=null)
            {
                bool visible=time>.65f;
                apparition.SetActive(visible);
                if(visible&&viewAvailable&&!stingerPlayed)
                {
                    stingerPlayed=true;
                    var stinger=Sound("Elevator apparition stinger",Eyes.position,
                        Resources.Load<AudioClip>("Audio/Metal Stinger"),.60f,1,spatial:0);
                    if(stinger!=null)stinger.reverbZoneMix=0;
                    PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Mirror);
                    story.CloseScare(CloseRangeScares.Shot.Mirror,mirror.mirrorSurface?.bounds.center,impactAlreadyPlaying:true);
                }
            }
            yield return null;
        }
        mirror.StageReflection=null;
        if(apparition!=null)Destroy(apparition);
    }

    IEnumerator CabinetImpact()
    {
        Stage="Electrical cabinet";
        cabinetScare=true;
        Mark("cabinet.done");
        Vector3 panelFace=breaker.transform.position+new Vector3(.10f,-.15f,-.17f);
        var sound=Sound("Cabinet buzz",panelFace,ElectricalBuzz,NarrativeSfx.Level(.58f),6,true);
        yield return new WaitForSeconds(.56f);
        if(sound!=null)Destroy(sound.gameObject);
        EmitBurst(panelFace,true);
        Sound("Cabinet impact",panelFace,Resources.Load<AudioClip>("Audio/Female Scream"),.60f,13);
        Quaternion stable=mainPanel.localRotation;
        undo.Add(()=>{if(mainPanel!=null)mainPanel.localRotation=stable;});
        for(float t=0;t<.48f;t+=Time.deltaTime)
        {
            mainPanel.localRotation=stable*Quaternion.Euler(0,Mathf.Sin(t*85)*Mathf.Exp(-8*t)*1.2f,0);
            yield return null;
        }
        mainPanel.localRotation=stable;
        cabinetScare=false;
        Say("cabinet");
    }

    IEnumerator UpwardFootprints()
    {
        if(!Arm("prints"))yield break;
        Stage="Footprints point upward";
        var marks=MakeTracks(StairTurn,new Vector3(-3.0f,-.25f,10.45f),false);
        Say("prints");
        Sound("Water on concrete",StairTurn,Drip,.42f,8);
        yield return new WaitForSeconds(1.2f);
        for(float t=0;t<24;t+=Time.deltaTime)
        {
            if(Feet.y>-.08f||Feet.x> -2.29f)break;
            if(Feet.y< -1.30f||Feet.z>12.80f)
            {
                Stage="Footsteps coming down";
                Breach("prints");
                if(story.FatalSequenceActive)yield break;
                for(int step=0;step<4;step++)
                {
                    var at=Vector3.Lerp(StairLanding,StairTurn,step*.22f);
                    Footstep(at+Vector3.up*.6f,step,.86f);
                    MakeTracks(at,at+Vector3.right*.09f,false,marks,1);
                    yield return new WaitForSeconds(.78f);
                }
                break;
            }
            yield return null;
        }
        Destroy(marks);
        EndRule("prints");
    }

    IEnumerator SlamStairDoor(StairAccessDoor door)
    {
        Mark("firedoor.done");
        Stage="Fire door impact";
        yield return new WaitForSeconds(.28f);
        float speed=door.degreesPerSecond;
        var closingSound=door.closingSound;
        undo.Add(()=>{if(door!=null){door.degreesPerSecond=speed;door.closingSound=closingSound;}});
        door.degreesPerSecond=610;
        door.closingSound=DoorSound.HeavyClose;
        door.open=false;
        // The door's animation emits the slam only when its leaf reaches the closed position.
        while(door!=null&&door.leaf!=null&&!door.open&&Quaternion.Angle(door.leaf.localRotation,Quaternion.identity)>0)
            yield return null;
        if(door!=null){door.degreesPerSecond=speed;door.closingSound=closingSound;}
        yield return new WaitForSeconds(.24f);
    }

    IEnumerator RestorePower()
    {
        Stage="Main breaker reset";
        Mark("power.return.presentation");
        var lights=SceneComponents<LightCircuit>().SelectMany(circuit=>circuit.lights??Array.Empty<Light>())
            .Where(light=>light!=null&&light.enabled&&Vector3.Distance(light.transform.position,Feet)<15).Distinct().Take(24).ToArray();
        var intensity=lights.Select(light=>light.intensity).ToArray();
        undo.Add(()=>{for(int i=0;i<lights.Length;i++)if(lights[i]!=null)lights[i].intensity=intensity[i];});
        for(int i=0;i<lights.Length;i++)lights[i].intensity=0;
        OfficeInteractionAudio.Play(this,"Electrical Equipment Check",.6f,
            mainPanel!=null?mainPanel.position:Feet,maxDistance:8);
        for(float t=.0f;t<1.6f;t+=Time.deltaTime)
        {
            for(int i=0;i<lights.Length;i++)lights[i].intensity=intensity[i]*Mathf.Clamp01((t-i*.035f)*2.7f);
            yield return null;
        }
        for(int i=0;i<lights.Length;i++)lights[i].intensity=intensity[i];
        Say("restored");
        story.SetMaintenance("N4-SUPPLY","Main supply restored");
        story.SetManagementNotice("Power restored","Check the isolated circuit in 402, then make the welfare checks.");
        story.Presentation.Objective("Check the building","Inspect Room 402 and finish your residential rounds.");
    }

    void UpdateOutageLighting()
    {
        if(!Has("outage"))return;
        if(emergencyLights==null)
        {
            var colour=new Color(.76f,.83f,.72f);
            emergencyLights=new[]{
                MakeLight("B1 emergency marker",new Vector3(-3.0f,-2.44f,11.1f),colour,.30f,2.6f),
                MakeLight("Stair landing emergency marker",StairLanding+Vector3.up*1.35f,colour,.24f,2.1f),
                breaker!=null?MakeLight("Breaker emergency marker",breaker.transform.position+Vector3.up*.55f,
                    colour,.28f,2.2f):null
            };
        }
        var powered=BuildingPower.MainSupply;
        if(lightingDimmed&&lastCorridorSupply==powered)return;
        foreach(var light in emergencyLights)if(light!=null)light.enabled=!powered;
        if(!lightingDimmed)
        {
            lightingDimmed=true;
            corridorLights=SceneComponents<Light>().Where(light=>light.type!=LightType.Directional&&
                light.transform.position.y>3.3f&&Mathf.Abs(light.transform.position.x)<1.55f&&
                light.transform.position.z>1f&&light.transform.position.z<11.5f)
                .Select(light=>(light,light.intensity)).ToArray();
            undo.Add(()=>
            {
                foreach(var (light,intensity) in corridorLights)if(light!=null)light.intensity=intensity;
            });
        }
        lastCorridorSupply=powered;
        for(int i=0;i<corridorLights.Length;i++)
        {
            var (light,intensity)=corridorLights[i];
            if(light!=null)light.intensity=powered?Mathf.Min(1.15f,intensity*(i%3==0?.38f:.10f)):0;
        }
    }

    IEnumerator CorridorBlackout()
    {
        if(!Arm("dark"))yield break;
        Stage="The darkness is advancing";
        float start=Feet.z;
        var direction=Vector3.Dot(Eyes.forward,Vector3.forward)>=0?1f:-1f;
        if(start>7.3f)direction=-1;
        if(start<4.7f)direction=1;
        var candidates=SceneComponents<Light>().Where(light=>light.enabled&&light.type!=LightType.Directional&&
            Mathf.Abs(light.transform.position.y-8.0f)<.8f&&Mathf.Abs(light.transform.position.x)<1.45f)
            .OrderBy(light=>Mathf.Abs(light.transform.position.z-start)).ToArray();
        var extinguished=candidates.Where(light=>(light.transform.position.z-start)*direction<1.05f).Take(3).ToArray();
        if(extinguished.Length==0)extinguished=candidates.Take(Mathf.Min(2,Mathf.Max(0,candidates.Length-1))).ToArray();
        undo.Add(()=>{foreach(var light in extinguished)if(light!=null)light.enabled=true;});
        for(int i=extinguished.Length-1;i>=0;i--)
        {
            extinguished[i].enabled=false;
            Sound("Corridor light relay",extinguished[i].transform.position,Metal,.37f,8);
            yield return new WaitForSeconds(.52f);
        }
        for(float t=0;t<12;t+=Time.deltaTime)
        {
            float progress=(Feet.z-start)*direction;
            if(progress>2.35f||Mathf.Abs(Feet.y-corridorStart.y)>.8f)break;
            if(t>1.8f&&progress< -1.55f)
            {
                Sound("Something close in the dark",Eyes.position-Eyes.forward*.8f,media?.breathing,.68f,7);
                Breach("dark");
                if(story.FatalSequenceActive)yield break;
                yield return new WaitForSeconds(1.1f);
                break;
            }
            yield return null;
        }
        foreach(var light in extinguished)if(light!=null)light.enabled=true;
        if(!story.FatalSequenceActive)EndRule("dark");
    }

    IEnumerator Vocalization(float startDelay=1.4f)
    {
        if(!TryVocalizationPath(Feet,out var entry,out var exit))yield break;
        if(!Arm("po"))yield break;
        Stage="Distant vocalization";
        Sound("Distant Po",entry+Vector3.up*1.8f,media?.po,.49f,14);
        BeginScore(.68f);
        yield return new WaitForSeconds(startDelay);
        if(story.FatalSequenceActive)yield break;

        Stage="The presence passes";
        var heading=Vector3.ProjectOnPlane(exit-entry,Vector3.up).normalized;
        var figure=HallwayEntity.Spawn(transform,entry,heading);
        if(figure==null)
        {
            score.Release();
            EndRule("po");
            yield break;
        }
        figure.name="Hasshaku-sama · Night IV corridor";
        var joints=figure.GetComponentsInChildren<Transform>();
        var head=joints.FirstOrDefault(joint=>joint.name=="DEF_Head");
        var chest=joints.FirstOrDefault(joint=>joint.name=="DEF_Chest");
        var sightHits=new RaycastHit[12];
        float downTime=0,lookTime=0;
        bool covered=false;
        Vector3 previousFeet=Feet;
        for(float time=0;time<13&&!story.FatalSequenceActive;time+=Time.deltaTime)
        {
            if(Vector3.ProjectOnPlane(exit-figure.Floor,Vector3.up).sqrMagnitude<.025f)break;
            figure.Step(exit,.89f,Time.deltaTime,move:HasshakuMove.Hunched);
            score.SetProximity(1-Mathf.Clamp01(Vector3.Distance(figure.Floor,Feet)/4));
            var stride=Vector3.ProjectOnPlane(Feet-previousFeet,Vector3.up);
            previousFeet=Feet;
            bool still=stride.magnitude<=.003f+Time.deltaTime*.23f;
            bool down=Vector3.Dot(Eyes.forward,Vector3.down)>.51f;
            bool eligible=still&&down&&!scan.phoneOpen&&!scan.documentOpen;
            downTime=eligible?downTime+Time.deltaTime:0;
            bool looking=!down&&(LooksAt(head)||LooksAt(chest));
            lookTime=looking?lookTime+Time.deltaTime:0;
            if(!covered&&downTime>=6){covered=true;Mark("po.followed");}
            if(!covered&&lookTime>=.42f&&!Has("po.violation"))
            {
                Breach("po");
                if(story.FatalSequenceActive)break;
            }
            yield return null;
        }
        Destroy(figure.gameObject);
        score.Release();
        if(!story.FatalSequenceActive){EndRule("po");Say("po");}

        bool LooksAt(Transform joint)
        {
            if(joint==null)return false;
            var offset=joint.position-Eyes.position;
            if(offset.sqrMagnitude>36||Vector3.Angle(Eyes.forward,offset)>24)return false;
            int count=Physics.RaycastNonAlloc(Eyes.position,offset.normalized,sightHits,offset.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==sightHits.Length)return false;
            for(int i=0;i<count;i++)
                if(!sightHits[i].transform.IsChildOf(scan.transform)&&!sightHits[i].transform.IsChildOf(figure.transform))return false;
            return true;
        }
    }

    bool TryVocalizationPath(Vector3 player,out Vector3 entry,out Vector3 exit)
    {
        // Follow the 5F corridor's length. The player's view only decides whether the rule is broken.
        float side=player.x>=0?-1:1;
        foreach(float x in new[]{side*.70f,-side*.70f})
        {
            if(Mathf.Abs(x-player.x)<.56f)continue;
            var south=new Vector3(x,poStart.y,3.10f);
            var north=new Vector3(x,poStart.y,10.62f);
            if(!Ground(south,out var start)||!Ground(north,out var end))continue;
            if(Blocked(start,end,.42f)||Blocked(start,end,1.56f))continue;
            bool fromSouth=(player-start).sqrMagnitude>=(player-end).sqrMagnitude;
            entry=fromSouth?start:end;
            exit=fromSouth?end:start;
            return true;
        }
        entry=exit=default;
        return false;

        static bool Ground(Vector3 marker,out Vector3 position)
        {
            bool found=Physics.Raycast(marker+Vector3.up*.30f,Vector3.down,out var hit,.66f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y>.72f;
            position=hit.point;
            return found;
        }

        bool Blocked(Vector3 start,Vector3 end,float height)
        {
            var offset=end-start;
            return Physics.SphereCastAll(start+Vector3.up*height,.30f,offset.normalized,offset.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Any(hit=>!hit.transform.IsChildOf(scan.transform)&&hit.normal.y<.60f);
        }
    }

    IEnumerator InterfereFlashlight()
    {
        var light=phone!=null?phone.flashlight:null;
        if(light==null)yield break;
        for(int pulse=0;pulse<4;pulse++)
        {
            if(!light.IsOn)break;
            if(light.beam!=null)light.beam.enabled=false;
            if(light.softBeam!=null)light.softBeam.enabled=false;
            yield return new WaitForSeconds(.065f+pulse*.009f);
            light.SetEnabled(light.IsOn);
            yield return new WaitForSeconds(.13f);
        }
        light.SetEnabled(light.IsOn);
        Mark("flashlight.done");
    }
}
