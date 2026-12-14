using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class NightFiveScene : MonoBehaviour
{
    // B1's main corridor is x=0, between its electrical and pump rooms.
    static readonly Vector3 BasementBend=new(0,-2.88f,9.54f);
    static readonly Vector3 BasementStair=new(-2.16f,-2.88f,9.54f);
    Vector3 Doorway=new(-1.96f,11.60f,6.19f);
    Vector3 doorwayInto=Vector3.left;
    Transform doorwayCorridor;
    readonly List<(Collider collider,Renderer renderer,bool visible)> roomZeroWallSections=new();
    StoryDirector story;
    InteractionScanner player;
    ElevatorController lift;
    StairAccessDoor basementDoor,stormDoor;
    RoomAccessLock satoDoor,yuriDoor;
    Transform sato;
    HorrorScore score;
    HallwayEntity threat;
    Coroutine routine;
    bool alley,stormDoorHeld,cabinRouteArmed;
    float quietUntil;
    string activeId;
    int lastStop,inspectionDestination;
    GameObject impossibleDoor,ordinaryLandingSign,basementPassenger;
    GameObject lowerLanding;
    Material doorMaterial,roomZeroDark,stormNoteMaterial;
    ApartmentMirror anomalousMirror;
    Func<Action> ordinaryReflection;
    GameObject reflectionOccupant;
    GameObject ordinaryPlate,duplicatedPlate;
    internal string Stage {get;private set;}
    internal bool SequenceActive=>routine!=null;
    Vector3 Feet=>player.transform.position;
    Transform Eyes=>player.eyes.transform;
    bool Has(string id)=>story.Has("n5."+id);
    void Mark(string id)=>story.Emit("n5."+id);

    internal static NightFiveScene Install(StoryDirector story,Scene scene)
    {
        var root=new GameObject("Night V · The Floors Below");
        SceneManager.MoveGameObjectToScene(root,scene);
        var runtime=root.AddComponent<NightFiveScene>();
        runtime.story=story;
        runtime.alley=scene.name=="Alley";
        runtime.score=root.AddComponent<HorrorScore>();
        if(runtime.alley)runtime.score.BindAlley(FindFirstObjectByType<AlleySoundscape>());
        else runtime.BindApartment();
        return runtime;
    }

    void BindApartment()
    {
        lift=FindFirstObjectByType<ElevatorController>();
        var stairs=FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None);
        basementDoor=stairs.FirstOrDefault(door=>door.basementAccess!=null);
        stormDoor=stairs.FirstOrDefault(door=>door.name=="Stairwell Door"&&door.basementAccess==null&&
            Mathf.Abs(door.transform.position.y-5.8f)<.30f);
        var rooms=FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None);
        yuriDoor=rooms.FirstOrDefault(door=>door.roomNumber=="503");
        FindRoomZeroWall();
        ClearDoorwayFurniture();
        satoDoor=rooms.FirstOrDefault(door=>door.roomNumber=="201");
        if(yuriDoor!=null)
        {
            var yuriTarget=Target("Listen at Yuri's door",InsideHall(yuriDoor.transform.position)+Vector3.up*1.08f,
                ()=>story.WorkInteractionsAvailable&&!Has("welfare.done"),WelfareReport);
            yuriDoor.BindKnock(yuriTarget);
        }
        if(satoDoor!=null)
        {
            var model=NightTwoScene.ResidentAsset("Sato");
            if(model!=null)
            {
                var resident=Instantiate(model,transform);
                resident.name="Mrs. Sato · Night V";
                resident.transform.position=satoDoor.transform.position;
                SatoAppearance.Fit(resident,resident.transform);
                foreach(var collider in resident.GetComponentsInChildren<Collider>())collider.enabled=false;
                resident.SetActive(false);
                sato=resident.transform;
            }
            var satoTarget=Target("Knock for Mrs. Sato",InsideHall(satoDoor.transform.position)+Vector3.up*1.08f,
                ()=>story.WorkInteractionsAvailable&&Has("welfare.done")&&!Has("sato.done")&&routine==null,
                ()=>BeginEncounter("sato",sato==null?SpeakToSato():ResidentDoorway.Answer(satoDoor,sato,SpeakToSato)));
            satoDoor.BindKnock(satoTarget);
        }
        var office=story.Binding("office.door")?.transform;
        if(office!=null)
        {
            var site=ProtectiveSalt.OutsideOffice(office);
            Physics.Raycast(site+Vector3.up*.31f,Vector3.down,out var floor,.72f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(floor.collider!=null)site.y=floor.point.y;
            var saltMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.79f,.76f,.70f)};
            saltMaterial.name="Office protective salt";
            officeSalt=ProtectiveSalt.Place(transform,site,.52f,saltMaterial,505);
            officeSalt.name=ProtectiveSalt.OfficeLineName;
            var officeCharm=ProtectivePaper.OfficeEntrance(transform,office).gameObject;
            officeSalt.SetActive(Has("salt.placed")||Has("office.protected"));
            officeCharm.SetActive(Has("charm.placed")||Has("office.protected"));
            Target("Lay Mrs. Sato's salt outside the office",site+Vector3.up*.11f,
                ()=>story.WorkInteractionsAvailable&&Has("sato.done")&&!officeSalt.activeSelf,
                ()=>{officeSalt.SetActive(true);Mark("salt.placed");FinishProtection();});
            Target("Attach Mrs. Sato's paper charm",officeCharm.transform.position,
                ()=>story.WorkInteractionsAvailable&&Has("sato.done")&&!officeCharm.activeSelf,
                ()=>{officeCharm.SetActive(true);Mark("charm.placed");FinishProtection();});
        }
        BindAdditionalWork();
        PlaceStormDamageNote();
        var breaker=GameObject.Find("Main Breaker");
        if(breaker!=null)
        {
            var panel=breaker.GetComponentInChildren<Collider>();
            var point=panel!=null?panel.bounds.center:breaker.transform.position;
            var check=Target("Inspect the basement equipment",point,
                ()=>story.Working&&!Has("basement.checked"),()=>{
                    story.AddRecord("B1 equipment check","The main breaker is holding after the outage. No further electrical work was authorized.");
                    Mark("basement.checked");
                    story.PlayLegacyDialogue("Aki","The main breaker's holding. I'll put that in the report.",3.2f);
                });
            var volume=check.GetComponent<BoxCollider>();
            volume.size=new Vector3(.60f,.68f,.55f);
        }
        if(lift!=null)
        {
            lift.CabinFloorRequested=OnFloorRequested;
            ElevatorController.Arrived+=OnLiftArrived;
        }
        for(int floor=2;floor<=6;floor++)if(Has("lift.stop."+floor))lastStop=floor;
    }

    void PlaceStormDamageNote()
    {
        var desk=GameObject.Find("Management Desk");
        var register=FindFirstObjectByType<VisitorRegisterBook>();
        var print=Resources.Load<Texture2D>("Narrative/Storm Damage Note");
        if(desk==null||register==null||print==null)return;
        var surfaces=desk.GetComponentsInChildren<Renderer>();
        if(surfaces.Length==0)return;
        var desktop=surfaces[0].bounds;
        foreach(var surface in surfaces)desktop.Encapsulate(surface.bounds);
        var at=register.transform.position+new Vector3(-.22f,0,.32f);
        at.x=Mathf.Clamp(at.x,desktop.min.x+.13f,desktop.max.x-.13f);
        at.z=Mathf.Clamp(at.z,desktop.min.z+.13f,desktop.max.z-.13f);
        at.y=desktop.max.y+.001f;

        var paper=GameObject.CreatePrimitive(PrimitiveType.Quad);
        paper.name="Storm damage note";
        paper.transform.SetParent(transform,false);
        paper.transform.SetPositionAndRotation(at,Quaternion.Euler(90,register.transform.eulerAngles.y+5,0));
        paper.transform.localScale=new Vector3(.16f,.22f,1);
        var collider=paper.GetComponent<Collider>();
        collider.enabled=false;
        Destroy(collider);
        stormNoteMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Storm damage note ink"};
        stormNoteMaterial.SetTexture("_BaseMap",print);
        stormNoteMaterial.SetFloat("_Smoothness",.14f);
        var renderer=paper.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=stormNoteMaterial;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;

        var check=Target("Review the storm damage note",at+Vector3.up*.014f,
            ()=>story.Working&&!NarrativeWork.Finished(story.state,"n5.storm"),()=>
            {
                if(!Has("storm.checked"))
                    story.AddRecord("Storm damage · Alley","The vending machine fell into the roadway during the storm. The day crew photographed the damage. Keep the side of the street clear.");
                Mark("storm.checked");
            });
        check.GetComponent<BoxCollider>().size=new Vector3(.16f,.032f,.22f);
    }

    void FindRoomZeroWall()
    {
        float y=4*ElevatorController.FloorHeight;
        float z=yuriDoor!=null?yuriDoor.transform.position.z:5.05f;
        var neighbours=FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(item=>
            item.name=="Apartment Door"&&item.position.x< -1.4f&&Mathf.Abs(item.position.y-y)<.25f&&item.position.z>z+.6f)
            .OrderBy(item=>item.position.z).ToArray();
        float centreZ=neighbours.Length>0?(z+neighbours[0].position.z)*.5f:z+1.575f;
        Doorway=new Vector3(-1.96f,y,centreZ);
        // Centre the supernatural door in the blank bay, clear of both existing entrances.
        foreach(float offset in new[]{0f,.08f,-.08f,.16f,-.16f})
        {
            Vector3 centre=new(0,y+1.15f,centreZ+offset);
            if(!Wall(centre,out var middle)||!Wall(centre+Vector3.forward*.53f,out var right)||
               !Wall(centre-Vector3.forward*.53f,out var left)||
               Mathf.Abs(right.distance-middle.distance)>.06f||Mathf.Abs(left.distance-middle.distance)>.06f)
                continue;
            if(Mathf.Abs(centre.z-z)<1.28f||neighbours.Any(item=>Mathf.Abs(item.position.z-centre.z)<1.28f))continue;
            Doorway=new Vector3(middle.point.x,y,middle.point.z)+middle.normal*.048f;
            doorwayInto=-middle.normal;
            doorwayCorridor=middle.transform.parent;
            return;
        }

        if(Wall(new Vector3(0,y+1.15f,centreZ),out var fallback))
        {
            Doorway=new Vector3(fallback.point.x,y,centreZ)+fallback.normal*.048f;
            doorwayInto=-fallback.normal;
            doorwayCorridor=fallback.transform.parent;
        }

        bool Wall(Vector3 from,out RaycastHit hit)
        {
            hit=Physics.RaycastAll(from,Vector3.left,2.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Where(item=>item.normal.x>.90f&&(item.collider.name is "Plaster Wall" or "Tiled Wall"))
                .OrderBy(item=>item.distance).FirstOrDefault();
            return hit.collider!=null;
        }
    }

    GameObject officeSalt;
    static Vector3 InsideHall(Vector3 point)=>point-Vector3.right*Mathf.Sign(point.x)*.27f;

    NightTwoInteraction Target(string label,Vector3 point,Func<bool> available,Action performed)
    {
        var obj=new GameObject(label);
        obj.transform.SetParent(transform,false);
        obj.transform.position=point;
        var hit=obj.AddComponent<BoxCollider>();
        hit.size=new Vector3(.23f,.50f,.60f);
        hit.isTrigger=true;
        var interaction=obj.AddComponent<NightTwoInteraction>();
        interaction.Prompt=label;
        interaction.Available=available;
        interaction.Action=performed;
        return interaction;
    }

    void Update()
    {
        player=InteractionScanner.Active;
        if(player==null||player.eyes==null||!story.Running||story.Opening||story.FatalSequenceActive||
            GameTransitions.Busy||GameShell.Paused)return;
        if(alley)
        {
            if(story.CurrentId=="arrival"&&!Has("alley.step")&&Feet.z>25&&Feet.z<33)
            {
                Mark("alley.step");
                Emit("Audio/Entity/Figure Footstep 03",Feet+Vector3.left*3+Vector3.up*.1f,.47f,13);
            }
            return;
        }
        bool closing=story.WorkInteractionsAvailable&&lift!=null&&lift.HasPower&&!lift.EmergencyHold&&!Has("lift.walked")&&
            !lift.StoryInControl&&lift.CanServiceCabin;
        if(stormDoor!=null&&closing!=stormDoorHeld)
        {
            stormDoorHeld=closing;
            stormDoor.MaintenanceClosure=closing;
        }
        if(closing&&stormDoor!=null&&stormDoor.open&&Vector3.Distance(Feet,stormDoor.transform.position)>1.25f)
            stormDoor.open=false;
        ContinueInspectionRide();
        UpdateAdditionalWork();
        if(!story.WorkInteractionsAvailable||routine!=null||story.LateCallbackActive)return;
        if(Has("b2.ended")&&!Has("rotation.ended")&&lift!=null&&lift.CanInterruptOccupiedTrip&&lift.IsInside(player.transform))
        {
            BeginEncounter("rotation",CabinStop());
            return;
        }
        if(Time.time<quietUntil)return;
        // The voice can draw Aki back even if the phone is already in her hand.
        if(Has("502.payoff")&&!Has("doorway.done")&&!player.documentOpen&&!player.cutscenePlaying&&
           !story.Dialogue.HasMandatory&&Mathf.Abs(Feet.y-Doorway.y)<.48f&&
           Mathf.Abs(Feet.x)<1.48f&&Mathf.Abs(Feet.z-Doorway.z)<2.90f)
        {
            BeginEncounter("000",RoomZero());
            return;
        }
        if(player.documentOpen||player.cutscenePlaying||player.phoneOpen||story.Dialogue.HasMandatory)return;

        if(Feet.y< -2.45f&&Mathf.Abs(Feet.x)<1.1f&&Feet.z is >4.55f and <8.45f&&
           !Has("basement.ended")&&(!Has("basement.assigned")||
           Has("basement.checked")&&story.Has("photo.evidence.n5.basement"))&&
           (lift==null||!lift.IsInside(player.transform)))
            BeginEncounter("basement",BasementChase());
        else if(Has("lift.walked")&&!Has("landing.ended")&&Feet.x< -2.4f&&Feet.z>10.1f&&Feet.y is >7.1f and <9.4f)
            BeginEncounter("stairs",RepeatLanding());
        else if(Has("welfare.done")&&!Has("wrong.number")&&Feet.y is >11.3f and <12.1f&&Feet.z is >3.2f and <5.65f)
            BeginEncounter("number",WrongRoomNumber());
    }

    bool OnFloorRequested(int floor)
    {
        if(!story.WorkInteractionsAvailable||player==null||!lift.IsInside(player.transform))return false;
        if(lift.EmergencyHold&&activeId=="b2")return true;
        if(activeId=="entries")return true;
        if(!Has("lift.walked")&&floor>lift.currentFloor&&lift.currentFloor>0)
        {
            int target=NextInspectionStop();
            if(lift.currentFloor!=target-1)
            {
                story.Presentation.Notify($"Return to {target-1}F to continue the lift check.");
                return true;
            }
            inspectionDestination=floor;
            cabinRouteArmed=true;
            lift.RequestFloor(target);
            return true;
        }
        if(floor<lift.currentFloor){inspectionDestination=0;cabinRouteArmed=false;}
        if(Has("lift.walked")&&!Has("b2.ended")&&floor==1&&lift.currentFloor>=3&&!Has("b2.requested"))
            Mark("b2.requested");
        return false;
    }

    void ContinueInspectionRide()
    {
        if(inspectionDestination<=0||!lift.CanServiceCabin)return;
        if(!lift.IsInside(player.transform)){inspectionDestination=0;cabinRouteArmed=false;return;}
        int next=NextInspectionStop();
        if(cabinRouteArmed||next>inspectionDestination||!lift.DoorsReady(next-1))return;
        cabinRouteArmed=true;
        lift.RequestFloor(next);
    }

    int NextInspectionStop()
    {
        for(int floor=Math.Max(2,lastStop+1);floor<=6;floor++)if(!Has("lift.stop."+floor))return floor;
        return 6;
    }

    void OnLiftArrived(int floor)
    {
        if(!story.WorkInteractionsAvailable||player==null||!lift.IsInside(player.transform))return;
        if(cabinRouteArmed&&!Has("lift.walked")&&floor==NextInspectionStop())
        {
            cabinRouteArmed=false;
            lastStop=floor;
            if(floor>=inspectionDestination)inspectionDestination=0;
            Mark("lift.stop."+floor);
            if(floor==6)
            {
                Mark("lift.walked");
                story.PlayDialogue("n5.six");
                if(!Has("guard.done"))BeginEncounter("guard",UnexpectedGuard());
                return;
            }
            Stage=inspectionDestination>floor?$"Checking the next stop · {floor+1}F":$"Lift inspection · {floor}F";
            switch(floor)
            {
                case 3: Emit("Audio/Alley/Passage Metal 1",lift.Landing(floor).position,.43f,9);break;
                case 4:
                    Emit("Audio/Entity/Figure Footstep 02",lift.cabin.position+Vector3.up*2.25f,.62f,9);
                    StartCoroutine(ExtraReflection());
                    break;
                case 5: story.PlayDialogue("n5.lift.yuri");break;
            }
        }
        if(floor==1&&Has("b2.requested")&&!Has("b2.ended")&&routine==null)
            BeginEncounter("b2",ExtraBasement());
    }

    IEnumerator ExtraReflection()
    {
        anomalousMirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
        if(anomalousMirror==null)yield break;
        var spot=lift.cabin.TransformPoint(new Vector3(-.37f,.045f,.98f));
        reflectionOccupant=GuardDouble.Place(lift.cabin,"Passenger only in the mirror",spot,-lift.cabin.forward);
        if(reflectionOccupant==null)yield break;
        var visible=reflectionOccupant.GetComponentsInChildren<Renderer>().Where(renderer=>renderer.enabled).ToArray();
        foreach(var renderer in visible)renderer.forceRenderingOff=true;
        ordinaryReflection=anomalousMirror.StageReflection;
        anomalousMirror.StageReflection=()=>{
            var restore=ordinaryReflection?.Invoke();
            foreach(var renderer in visible)renderer.forceRenderingOff=false;
            return ()=>{foreach(var renderer in visible)renderer.forceRenderingOff=true;restore?.Invoke();};
        };
        if(Vector3.Angle(Eyes.forward,anomalousMirror.transform.position-Eyes.position)<50)
            PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle,PlayerFearAudio.Context.Mirror);
        story.CloseScare(CloseRangeScares.Shot.Mirror,anomalousMirror.mirrorSurface?.bounds.center);
        yield return new WaitForSeconds(4.3f);
        ClearReflection();
        Mark("mirror.done");
    }

    void ClearReflection()
    {
        if(anomalousMirror!=null)anomalousMirror.StageReflection=ordinaryReflection;
        if(reflectionOccupant!=null)Destroy(reflectionOccupant);
        anomalousMirror=null;
        ordinaryReflection=null;
    }

    IEnumerator UnexpectedGuard()
    {
        var at=new Vector3(.37f,14.54f,8.2f);
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the unscheduled guard");
        var body=GuardDouble.Place(transform,"Unscheduled guard",at,Vector3.forward);
        if(body==null)yield break;
        Stage="An unscheduled guard on 6F";
        Emit("Audio/Faint Breathing",at+Vector3.up*1.3f,.41f,7);
        for(float t=0;t<9&&!story.FatalSequenceActive;t+=Time.deltaTime)
        {
            if(Mathf.Abs(Feet.y-at.y)>1.0f)break;
            if(t>1.6f&&Vector3.Distance(Feet,at)<1.08f)
            {
                Destroy(body);
                story.LethalViolation("G05",retry);
                yield break;
            }
            yield return null;
        }
        Destroy(body);
        Mark("guard.done");
    }

    IEnumerator ExtraBasement()
    {
        if(!lift.IsInside(player.transform))yield break;
        Stage="The cabin passes B1";
        story.Presentation.ClearCinematicNotices();
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the lift travelled below B1");
        lift.HoldForPowerFailure();
        lift.ForbiddenCabinControl=()=>story.LethalViolation("E03",retry);
        float original=lift.cabin.position.y;
        lift.SetCinematicDoors(0);
        lowerLanding=BuildLowerLanding(original-2f*ElevatorController.FloorHeight);
        Vector3 seat=lift.cabin.TransformPoint(new Vector3(-.48f,.05f,1.35f));
        if(Vector3.Distance(Feet,seat)>.95f&&!Physics.CheckCapsule(seat+Vector3.up*.30f,seat+Vector3.up*1.38f,.15f,
               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            basementPassenger=GuardDouble.Place(lift.cabin,"Unfamiliar passenger",seat,-lift.cabin.forward);
        story.PlayDialogue("n5.passenger");
        var lowerLights=lowerLanding.GetComponentsInChildren<Light>();
        for(float time=0;time<8.1f&&!story.FatalSequenceActive;time+=Time.deltaTime)
        {
            float down=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,2.65f,time));
            float back=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.75f,8.0f,time));
            lift.SetAuthoredHeight(original-2f*ElevatorController.FloorHeight*down*(1-back));
            float gap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.8f,3.45f,time))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.90f,5.51f,time)));
            lift.SetCinematicDoors(.27f*gap);
            lowerLights[0].intensity=1.18f*gap;
            lowerLights[1].intensity=.78f*gap;
            if(time>2.7f&&time-Time.deltaTime<=2.7f)
            {
                if(basementPassenger!=null)Destroy(basementPassenger);
                Emit("Audio/Entity/Window Pressure",lowerLanding.transform.position+Vector3.up*1.45f,.70f,9);
            }
            if(time>=3.37f&&time-Time.deltaTime<3.37f)
            {
                PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.LowerLanding);
                story.CloseScare(CloseRangeScares.Shot.Elevator,lift.cabin.TransformPoint(new Vector3(0,1.52f,-.08f)));
            }
            yield return null;
        }
        lift.SetAuthoredHeight(original);
        if(basementPassenger!=null)Destroy(basementPassenger);
        if(lowerLanding!=null)Destroy(lowerLanding);
        lowerLanding=null;
        lift.SetCinematicDoors(null);
        lift.ResumeAtNearestLanding();
        if(!story.FatalSequenceActive)Mark("b2.ended");
    }

    GameObject BuildLowerLanding(float level)
    {
        var landing=new GameObject("B2 · Blind service passage").transform;
        landing.SetParent(transform,false);
        var foot=lift.cabin.position;
        foot.y=level;
        landing.SetPositionAndRotation(foot,lift.cabin.rotation);
        var wall=lift.transform.Find("Elevator Shaft/Rear Wall")?.GetComponent<Renderer>()?.sharedMaterial;
        void Part(string label,Vector3 at,Vector3 scale)
        {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name=label;
            piece.transform.SetParent(landing,false);
            piece.transform.localPosition=at;
            piece.transform.localScale=scale;
            piece.GetComponent<Collider>().enabled=false;
            if(wall!=null)piece.GetComponent<Renderer>().sharedMaterial=wall;
        }
        Part("Sunk floor",new Vector3(0,-.105f,-3.2f),new Vector3(2.6f,.21f,6.2f));
        Part("Low service ceiling",new Vector3(0,2.58f,-3.2f),new Vector3(2.6f,.2f,6.2f));
        for(int bay=0;bay<5;bay++)
        {
            float z=-.85f-1.08f*bay;
            float opening=Mathf.Lerp(.95f,.42f,bay/4f);
            Part("Repeating left pier",new Vector3(-opening,1.15f,z),new Vector3(.25f,2.3f,.26f));
            Part("Repeating right pier",new Vector3(opening,1.15f,z),new Vector3(.25f,2.3f,.26f));
            Part("Dropping header",new Vector3(0,2.2f-bay*.14f,z),new Vector3(2.45f,.18f,.23f));
        }
        Part("Narrow service divider",new Vector3(-.63f,.41f,-4.4f),new Vector3(1.13f,.84f,.19f));
        Part("Water-darkened step",new Vector3(0,.12f,-2.82f),new Vector3(2.02f,.24f,1.26f));
        Part("Water-darkened step",new Vector3(0,.26f,-3.63f),new Vector3(1.86f,.26f,1.09f));
        Part("Blind end",new Vector3(0,1.20f,-6.15f),new Vector3(2.6f,2.4f,.12f));
        var light=new GameObject("B2 service glow").AddComponent<Light>();
        light.transform.SetParent(landing,false);
        light.transform.localPosition=new Vector3(0,1.9f,-2.15f);
        light.color=new Color(.48f,.69f,.59f);
        light.range=3.9f;
        light.intensity=0;
        var floorGlow=new GameObject("B2 light around the corner").AddComponent<Light>();
        floorGlow.transform.SetParent(landing,false);
        floorGlow.transform.localPosition=new Vector3(.17f,.45f,-4.3f);
        floorGlow.color=new Color(.62f,.72f,.59f);
        floorGlow.range=4.4f;
        floorGlow.intensity=0;
        return landing.gameObject;
    }

    IEnumerator CabinStop()
    {
        if(lift==null||!lift.CanInterruptOccupiedTrip||!lift.IsInside(player.transform))yield break;
        string retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the elevator stoppage");
        bool selected=false;
        bool still=GameOptions.Current.avoidRequiredSpins;
        var turns=new ElevatorRuleTurns(3,still);
        lift.HoldForPowerFailure();
        lift.EmergencyFloorPressed=_=>selected=true;
        Stage="Stop between floors";
        Emit("Audio/Entity/Window Pressure",lift.cabin.position+Vector3.up*2,.55f,7);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle,PlayerFearAudio.Context.Elevator);
        for(float time=0;time<31&&!turns.Complete&&!story.FatalSequenceActive;)
        {
            bool active=!player.menuOpen&&!player.phoneOpen&&!player.documentOpen;
            turns.Observe(Eyes.forward,Time.deltaTime,selected&&active);
            if(active)time+=Time.deltaTime;
            yield return null;
        }
        if(!turns.Complete)
        {
            story.LethalViolation("E03",retry);
            yield break;
        }
        lift.ResumeAtNearestLanding();
        Mark("rotation.ended");
    }

    IEnumerator BasementChase(bool insidePursuit=false)
    {
        var start=Feet;
        // Both valid approaches escape north. Keep the attacker south of the
        // pump-room exit so the first chase cannot block its only escape route.
        var at=new Vector3(0,-2.87f,1.9f);
        Vector3 source=at+Vector3.up*1.32f;
        Vector3 sight=Eyes.position-source;
        if(Physics.Raycast(source,sight.normalized,Mathf.Max(0,sight.magnitude-.45f),
               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            quietUntil=Time.time+.85f;
            yield break;
        }
        Vector3 entrance=BasementStair+Vector3.left*.55f;
        string checkpoint=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before entering the basement chase",entrance,start);
        var direction=Vector3.ProjectOnPlane(start-at,Vector3.up).normalized;
        Stage="Something in the basement";
        score.Prepare(.18f);
        yield return new WaitForSeconds(insidePursuit?.08f:.19f);
        threat=HallwayEntity.Spawn(transform,at,direction);
        if(threat==null){score.Release();yield break;}
        score.Begin(Cue(.64f,.11f,false));
        story.CloseScare(CloseRangeScares.Shot.Crawl,threat.Floor+Vector3.up*1.31f,impactAlreadyPlaying:true);
        var spill=new GameObject("Basement maintenance spill").AddComponent<Light>();
        spill.transform.SetParent(threat.transform);
        spill.color=new Color(.60f,.70f,.60f);
        spill.range=3.3f;
        if(basementDoor!=null){basementDoor.SetLocked(false);basementDoor.open=true;}
        float started=Time.time;
        float chargeAt=1.10f, captureTime=0;
        bool chasing=false;
        for(float t=0;Feet.y< -1.72f&&!story.FatalSequenceActive;t+=Time.deltaTime)
        {
            if(lift!=null&&lift.IsInside(player.transform))break;
            if(Feet.x< -2.48f&&Mathf.Abs(Feet.z-BasementStair.z)<1.2f)break;
            spill.transform.position=threat.Floor+Vector3.up*1.54f+direction*.56f+
                Vector3.Cross(Vector3.up,direction)*.55f;
            spill.intensity=1.28f*Mathf.SmoothStep(0,1,t/.7f)*(1-.37f*Mathf.Clamp01((t-chargeAt)/1.1f));
            if(t>chargeAt&&!chasing)
            {
                chasing=true;
                Stage="Basement pursuit";
                score.ChangeIntensity(Cue(.67f,.07f,true),true);
                PlayerFearAudio.TrackPursuit(this,Vector3.Distance(Feet,threat.Floor),true,PlayerFearAudio.Context.Basement);
                score.Reveal(.97f);
            }
            score.SetProximity(1-Mathf.InverseLerp(1.4f,8,Vector3.Distance(Feet,threat.Floor)));
            if(chasing)
            {
                float distance=Vector3.Distance(Feet,threat.Floor);
                PlayerFearAudio.TrackPursuit(this,distance,distance>2.15f||threat.CanReachPlayer(player,2.15f),
                    PlayerFearAudio.Context.Basement);
            }
            if(t>.08f)
            {
                var target=Feet;
                if(!threat.CanSee(player,8,100)&&Mathf.Abs(Feet.x)>.70f)
                    target=new Vector3(.02f,threat.Floor.y,Feet.z);
                float speed=Mathf.Lerp(1.15f,3.85f,Mathf.Clamp01((t-chargeAt)/.65f));
                var sprint=threat.CeilingClearance()<2.13f?HasshakuMove.HunchedSprint:HasshakuMove.FrenziedSprint;
                threat.Step(target,speed,Time.deltaTime,move:sprint,anticipation:chasing?-1:t/chargeAt);
            }
            else threat.PlayPose(t>=chargeAt-.49f?"ChaseAnticipation":"ThreatenedPosture",Time.deltaTime);
            bool reaching=chasing&&Vector3.Distance(threat.Floor,Feet)<1.13f&&threat.CanReachPlayer(player,1.18f);
            captureTime=reaching?captureTime+Time.deltaTime:0;
            if(captureTime>=.15f)
            {
                var attacker=threat.Floor;
                Destroy(threat.gameObject);
                score.Release();
                story.LethalViolation("H01",checkpoint,attacker:attacker);
                yield break;
            }
            yield return null;
        }
        if(threat!=null)Destroy(threat.gameObject);
        PlayerFearAudio.EndPursuit(this);
        score.Release();
        Mark("basement.ended");
        story.PlayDialogue(Time.time-started<6?"n5.basement.retreat":"n5.basement.escape");
    }

    static HorrorScore.Cue Cue(float volume,float ambience,bool chase)=>new(){
        drone=Resources.Load<AudioClip>("Audio/Entity/Weight Close"),
        texture=Resources.Load<AudioClip>("Audio/Entity/Texture"),
        pulses=Resources.Load<AudioClip>("Audio/Entity/Pulses"),
        impact=Resources.Load<AudioClip>("Audio/Metal Stinger"),volume=volume,ambientGain=ambience,
        fadeIn=chase?.42f:1.4f,intensity=chase?1:.83f,impactVolume=.44f,hold=.4f,fadeOut=1.6f};

    void WelfareReport()
    {
        story.PlayDialogue("n5.welfare",()=>
        {
            story.AddRecord("Room 503 welfare check","Yuri's gate was closed. Nobody answered. Mrs. Sato may know when Yuri was last seen.");
            Mark("welfare.done");
        });
    }

    IEnumerator SpeakToSato()
    {
        Stage="Mrs. Sato explains the protection";
        if(sato!=null)
        {
            yield return ResidentDoorway.Talk(story,"n5.sato",sato,finished:ReceiveProtection);
            yield break;
        }
        bool finished=false;
        if(!story.PlayDialogue("n5.sato",()=>finished=true))yield break;
        while(story.Dialogue.Has("n5.sato")&&!story.FatalSequenceActive)yield return null;
        if(finished)ReceiveProtection();
    }

    IEnumerator RoomZero(bool physicalPreview=false)
    {
        Stage="Room 000 only in the phone camera";
        var world=new GameObject("Room 000");
        world.transform.SetParent(transform,false);
        world.transform.SetPositionAndRotation(Doorway,Quaternion.LookRotation(doorwayInto));
        impossibleDoor=world;
        var image=new GameObject("Room 000 camera-only doorway");
        image.transform.SetParent(world.transform,false);
        doorMaterial??=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.12f,.085f,.057f)};
        roomZeroDark??=new Material(doorMaterial){color=new Color(.011f,.012f,.012f)};
        var finishes=yuriDoor!=null?yuriDoor.GetComponentsInChildren<MeshRenderer>(true):Array.Empty<MeshRenderer>();
        var timber=finishes.FirstOrDefault(item=>item.name=="Door Leaf")?.sharedMaterial??doorMaterial;
        var frameFinish=finishes.FirstOrDefault(item=>item.name=="Door Jamb")?.sharedMaterial??timber;
        var metal=finishes.FirstOrDefault(item=>item.name=="Door Handle")?.sharedMaterial??frameFinish;
        foreach(float side in new[]{-1f,1f})
        {
            Panel("Jamb",image.transform,new Vector3(side*.51f,1.075f,.068f),new Vector3(.085f,2.15f,.22f),frameFinish);
            Panel("Recess side",image.transform,new Vector3(side*.52f,1.075f,.615f),new Vector3(.04f,2.15f,.95f),roomZeroDark);
        }
        Panel("Lintel",image.transform,new Vector3(0,2.16f,.068f),new Vector3(1.10f,.10f,.22f),frameFinish);
        Panel("Threshold",image.transform,new Vector3(0,.009f,.08f),new Vector3(1.03f,.018f,.21f),metal);
        Panel("Recess floor",image.transform,new Vector3(0,.006f,.62f),new Vector3(1.03f,.012f,.95f),roomZeroDark);
        Panel("Recess ceiling",image.transform,new Vector3(0,2.11f,.62f),new Vector3(1.03f,.03f,.95f),roomZeroDark);
        Panel("Back of the recess",image.transform,new Vector3(0,1.055f,1.08f),new Vector3(1.06f,2.11f,.03f),roomZeroDark);
        var imageHinge=new GameObject("Room 000 hinge").transform;
        imageHinge.SetParent(image.transform,false);
        imageHinge.localPosition=new Vector3(-.467f,0,-.017f);
        var imageLeaf=Panel("Room 000 door",imageHinge,new Vector3(.467f,1.055f,0),new Vector3(.934f,2.068f,.055f),timber);
        Panel("Lock plate",imageHinge,new Vector3(.821f,1.01f,-.035f),new Vector3(.064f,.18f,.018f),metal);
        Panel("Latch handle",imageHinge,new Vector3(.779f,1.04f,-.060f),new Vector3(.115f,.019f,.034f),metal);
        Panel("Kick plate",imageHinge,new Vector3(.467f,.142f,-.031f),new Vector3(.77f,.155f,.009f),metal);
        RoomZeroNumber(image.transform);
        foreach(var number in image.transform.Cast<Transform>().Where(item=>item.name.StartsWith("Painted 000")).ToArray())
            number.SetParent(imageHinge,true);
        var physical=Instantiate(image,world.transform,false);
        physical.name="Room 000 physical doorway";
        physical.SetActive(false);
        var hinge=physical.transform.Find(imageHinge.name);
        var leaf=hinge.Find(imageLeaf.name).GetComponent<BoxCollider>();
        foreach(var collider in physical.GetComponentsInChildren<BoxCollider>(true))
            collider.enabled=collider==leaf||collider.name is "Jamb" or "Lintel" or "Back of the recess";
        var interact=new GameObject("Room 000 door interaction",typeof(BoxCollider));
        interact.transform.SetParent(hinge,false);
        interact.transform.localPosition=new Vector3(.467f,1.06f,-.053f);
        interact.GetComponent<BoxCollider>().size=new Vector3(.90f,1.91f,.040f);
        var control=interact.AddComponent<NightTwoInteraction>();
        bool opened=false;
        bool openingCuePlayed=false;
        control.ContextPrompt=()=>opened?"Close Room 000":"Open Room 000";
        control.Action=()=>
        {
            opened=!opened;
            DoorInteractionAudio.Play(hinge,opened?DoorSound.Open:DoorSound.Closed);
        };
        var subject=image.AddComponent<PhoneCameraSubject>();
        subject.Photographed+=()=>
        {
            if(!Has("doorway.photographed"))Mark("doorway.photographed");
        };
        string retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before finding Room 000",
            new Vector3(0,Doorway.y,Doorway.z+(Feet.z>=Doorway.z?2.05f:-2.05f)),Doorway);
        story.PlayDialogue("n5.room");
        Emit("Audio/Faint Breathing",Doorway+Vector3.up*1.20f+doorwayInto*.25f,.56f,5);
        var previous=Feet;
        var cameraApp=player.GetComponentInChildren<PhoneCameraApp>(true);
        float seenAt=Has("doorway.seen")?-2f:float.PositiveInfinity;
        for(float time=0;Vector3.Distance(Feet,Doorway)<6.2f&&!story.FatalSequenceActive;time+=Time.deltaTime)
        {
            bool usingCamera=cameraApp!=null&&cameraApp.IsLive&&cameraApp.ViewCamera!=null;
            bool sawViewfinder=!float.IsPositiveInfinity(seenAt);
            if(!physical.activeSelf&&usingCamera&&!sawViewfinder)
            {
                var view=cameraApp.ViewCamera;
                var aim=Doorway-doorwayInto*.06f+Vector3.up*1.18f;
                var frame=view.WorldToViewportPoint(aim);
                if(Has("doorway.photographed")||(frame.z>0&&frame.x is >.06f and <.94f&&frame.y is >.06f and <.94f&&
                    !PhoneCameraSubject.TryFindWorldOccluder(view,aim,view.cullingMask&~PhoneCameraSubject.Mask,out _)))
                {
                    seenAt=time;
                    sawViewfinder=true;
                    Mark("doorway.seen");
                }
            }
            // Aki can find the door by following the voice in person. The camera
            // still gets the first view when it is trained on the doorway.
            if(!physical.activeSelf&&(physicalPreview||Has("doorway.physical")||
                !usingCamera&&(sawViewfinder?time-seenAt>.35f:time>2.6f)))
            {
                image.SetActive(false);
                physical.SetActive(true);
                HorrorDoorway.OpenCorridorWall(world.transform,doorwayCorridor,Doorway,.48f,2.12f,roomZeroWallSections);
                var roomBehind=GameObject.Find("Room 503");
                if(roomBehind!=null)
                    HorrorDoorway.OpenCorridorWall(world.transform,roomBehind.transform,Doorway+doorwayInto*.55f,
                        .48f,2.12f,roomZeroWallSections,halfDepth:.64f);
                if(!Has("doorway.physical"))
                {
                    Emit("Audio/Alley/Passage Metal 1",Doorway+Vector3.up*.95f,.43f,5.4f);
                    Mark("doorway.physical");
                }
                Stage="Room 000 is physically present";
            }
            SwingRoomZero(hinge,leaf,opened);
            float swing=Quaternion.Angle(hinge.localRotation,Quaternion.identity);
            if(opened&&!openingCuePlayed&&swing>42f)
            {
                openingCuePlayed=true;
                PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.RoomZero);
                var inside=Doorway+doorwayInto*.61f+Vector3.up*1.33f;
                Emit("Audio/Faint Breathing",inside,.74f,7);
                story.CloseScare(CloseRangeScares.Shot.Door,inside);
            }
            var last=world.transform.InverseTransformPoint(previous+Vector3.up*.80f);
            var point=world.transform.InverseTransformPoint(Feet+Vector3.up*.80f);
            if(physical.activeSelf&&opened&&swing>62f&&
               HorrorDoorway.CrossedThreshold(last,point,new Vector3(0,1.05f,.085f),new Vector3(.86f,2.05f,.15f)))
            {
                ClearRoomZero();
                story.LethalViolation("G06",retry);
                yield break;
            }
            previous=Feet;
            yield return null;
        }
        ClearRoomZero();
        if(Has("doorway.physical")&&story.Has("photo.evidence.n5.anomaly"))Mark("doorway.done");

        GameObject Panel(string title,Transform parent,Vector3 local,Vector3 scale,Material finish)
        {
            var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name=title;
            item.transform.SetParent(parent,false);
            item.transform.localPosition=local;
            item.transform.localScale=scale;
            item.GetComponent<MeshRenderer>().sharedMaterial=finish;
            item.GetComponent<Collider>().enabled=false;
            return item;
        }
    }

    void ClearRoomZero()
    {
        if(impossibleDoor!=null)
        {
            impossibleDoor.SetActive(false);
            Destroy(impossibleDoor);
            impossibleDoor=null;
        }
        HorrorDoorway.RestoreCorridorWall(roomZeroWallSections);
    }

    IEnumerator RepeatLanding()
    {
        Stage="The landing number repeats";
        var signs=FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(item=>item.name=="Floor Sign"&&
            item.position.z>10&&item.position.x< -2.4f).ToArray();
        var original=signs.OrderBy(item=>Mathf.Abs(item.position.y-10.62f)).FirstOrDefault();
        var previous=signs.OrderBy(item=>Mathf.Abs(item.position.y-7.72f)).FirstOrDefault();
        GameObject duplicate=null;
        if(original!=null&&previous!=null&&original!=previous)
        {
            duplicate=Instantiate(previous.gameObject,transform,false);
            duplicate.name="Repeated floor sign";
            duplicate.transform.SetPositionAndRotation(original.position,original.rotation);
            ordinaryLandingSign=original.gameObject;
            ordinaryLandingSign.SetActive(false);
        }
        story.PlayDialogue("n5.stairs");
        for(float t=0;t<22&&Feet.x< -2.24f&&Feet.y>6.25f;t+=Time.deltaTime)yield return null;
        if(duplicate!=null)Destroy(duplicate);
        if(ordinaryLandingSign!=null)ordinaryLandingSign.SetActive(true);
        ordinaryLandingSign=null;
        Mark("landing.ended");
    }

    IEnumerator WrongRoomNumber()
    {
        Stage="Two doors carry the same number";
        if(yuriDoor==null){Mark("wrong.number");yield break;}
        Vector3 sill=yuriDoor.transform.position;
        var plates=FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(item=>item.name=="Painted Number"&&
            item.enabled&&item.transform.position.y-sill.y is >.35f and <2.55f).Select(item=>item.transform).ToArray();
        if(plates.Length<2){Mark("wrong.number");yield break;}
        var yuriPlate=plates.OrderBy(item=>(item.position-(sill+Vector3.up*1.45f)).sqrMagnitude).First();
        var at=plates.Where(item=>item!=yuriPlate&&item.GetComponent<Renderer>().sharedMaterial?.mainTexture?.name!="502")
            .OrderBy(item=>(item.position-yuriPlate.position).sqrMagnitude).FirstOrDefault();
        if(at==null){Mark("wrong.number");yield break;}
        var wrong=Instantiate(yuriPlate.gameObject,at.parent,false);
        duplicatedPlate=wrong;
        wrong.name="Duplicated Room 503 number";
        wrong.transform.SetLocalPositionAndRotation(at.localPosition,at.localRotation);
        wrong.transform.localScale=at.localScale;
        foreach(var collider in wrong.GetComponentsInChildren<Collider>())collider.enabled=false;
        ordinaryPlate=at.gameObject;
        ordinaryPlate.SetActive(false);
        Emit("Audio/Alley/Passage Metal 1",at.position,.51f,9);
        yield return new WaitForSeconds(4.2f);
        RestoreRoomNumber();
        Mark("wrong.number");
    }

    void RestoreRoomNumber()
    {
        if(ordinaryPlate!=null)ordinaryPlate.SetActive(true);
        if(duplicatedPlate!=null)Destroy(duplicatedPlate);
        ordinaryPlate=null;
        duplicatedPlate=null;
    }

    void BeginEncounter(string id,IEnumerator sequence)
    {
        activeId=id;
        routine=StartCoroutine(Execute(sequence));
    }

    IEnumerator Execute(IEnumerator sequence)
    {
        yield return null;
        yield return sequence;
        activeId=null;
        routine=null;
        quietUntil=Time.time+4;
    }

    void Emit(string asset,Vector3 position,float gain,float range)
    {
        var clip=Resources.Load<AudioClip>(asset);
        if(clip==null)return;
        var source=new GameObject(clip.name).AddComponent<AudioSource>();
        source.transform.SetParent(transform,false);
        source.transform.position=position;
        source.spatialBlend=1;
        source.minDistance=1.1f;
        source.maxDistance=range;
        GameOptions.Route(source,"Effects");
        source.PlayOneShot(clip,gain);
        Destroy(source.gameObject,clip.length+.12f);
    }

    void OnDisable()
    {
        if(doorwayHousehold!=null)doorwayHousehold.position=doorwayHouseholdOriginal;
        if(lift!=null)
        {
            lift.CabinFloorRequested=null;
            ElevatorController.Arrived-=OnLiftArrived;
            if(lift.EmergencyHold){lift.SetCinematicDoors(null);lift.ResumeAtNearestLanding();}
        }
        if(stormDoor!=null)stormDoor.MaintenanceClosure=false;
        ClearRoomZero();
        if(basementPassenger!=null)Destroy(basementPassenger);
        if(lowerLanding!=null)Destroy(lowerLanding);
        ClearReflection();
        RestoreRoomNumber();
        if(ordinaryLandingSign!=null)ordinaryLandingSign.SetActive(true);
        if(officeSalt!=null)
        {
            var renderer=officeSalt.GetComponent<MeshRenderer>();
            if(renderer!=null)Destroy(renderer.sharedMaterial);
        }
        if(doorMaterial!=null)Destroy(doorMaterial);
        if(roomZeroDark!=null)Destroy(roomZeroDark);
        if(stormNoteMaterial!=null)Destroy(stormNoteMaterial);
        if(numberPaint!=null)Destroy(numberPaint);
    }

#if UNITY_EDITOR
    internal bool PreviewComplete(string id)=>id switch{
        "N5-BASEMENT"=>Has("basement.ended"),"N5-LIFT"=>Has("lift.walked"),"N5-B2"=>Has("b2.ended"),
        "N5-ROTATION"=>Has("rotation.ended"),"N5-GUARD"=>Has("guard.done"),"N5-MIRROR"=>Has("mirror.done"),
        "N5-STAIRS"=>Has("landing.ended"),"N5-000"=>Has("doorway.done"),"N5-WELFARE"=>Has("welfare.done"),
        "N5-SATO"=>Has("sato.done"),"N5-PROTECTION"=>Has("office.protected"),"N5-NUMBER"=>Has("wrong.number"),_=>false};

    internal void PreparePreview(string id,int stage)
    {
        player=InteractionScanner.Active;
        if(player==null||alley||lift==null)return;
        Vector3 point;
        switch(id)
        {
            case "N5-BASEMENT":
                BuildingKeys.Collect("Maintenance");
                point=new Vector3(0,-2.86f,7.66f);
                Aim(point,point+Vector3.back*4+Vector3.up*1.52f);
                if(stage==1)BeginEncounter("basement",BasementChase(insidePursuit:true));
                break;
            case "N5-LIFT":
                lift.RestoreAtFloor(1);
                point=lift.cabin.TransformPoint(new Vector3(0,.055f,.77f));
                Aim(point,lift.cabin.TransformPoint(new Vector3(.55f,1.3f,.2f)));
                break;
            case "N5-B2":
                Mark("lift.walked");Mark("b2.requested");
                lift.RestoreAtFloor(1);
                point=lift.cabin.TransformPoint(new Vector3(0,.055f,.77f));
                Aim(point,lift.cabin.TransformPoint(new Vector3(0,1.32f,-1.5f)));
                BeginEncounter("b2",ExtraBasement());
                break;
            case "N5-STAIRS":
                Mark("lift.walked");
                point=new Vector3(-2.95f,8.75f,10.55f);
                Aim(point,point+Vector3.forward);
                break;
            case "N5-ROTATION":
                Mark("lift.walked");Mark("b2.ended");
                lift.RestoreAtFloor(1);
                point=lift.cabin.TransformPoint(new Vector3(0,.055f,.77f));
                Aim(point,lift.cabin.TransformPoint(new Vector3(.55f,1.3f,.2f)));
                break;
            case "N5-MIRROR":
                lift.RestoreAtFloor(4);
                point=lift.cabin.TransformPoint(new Vector3(.18f,.05f,.66f));
                var mirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
                if(mirror!=null){Aim(point,mirror.transform.position);StartCoroutine(ExtraReflection());}
                break;
            case "N5-000":
                Mark("welfare.done");
                Mark("502.payoff");
                Aim(Doorway-doorwayInto*2.32f,Doorway+Vector3.up*1.18f);
                if(stage==1)BeginEncounter("000",RoomZero(physicalPreview:true));
                break;
            case "N5-WELFARE" when yuriDoor!=null:
                point=yuriDoor.transform.position;
                Aim(new Vector3(0,11.64f,point.z),point+Vector3.up);
                break;
            case "N5-NUMBER" when yuriDoor!=null:
                Mark("welfare.done");
                point=yuriDoor.transform.position;
                Aim(new Vector3(0,11.64f,point.z),point+Vector3.up*1.4f);
                BeginEncounter("number",WrongRoomNumber());
                break;
            case "N5-SATO" when satoDoor!=null:
                Mark("welfare.done");
                point=satoDoor.transform.position;
                Aim(new Vector3(0,2.94f,point.z),point+Vector3.up);
                break;
            case "N5-PROTECTION":
                Mark("welfare.done");Mark("sato.done");
                var office=story.Binding("spawn.office")?.transform;
                if(office!=null)Aim(office.position,story.Binding("office.door")?.transform.position??office.position+Vector3.forward);
                break;
            case "N5-GUARD":
                point=new Vector3(0,14.54f,10.1f);
                Aim(point,new Vector3(.37f,15.84f,8.2f));
                BeginEncounter("guard",UnexpectedGuard());
                break;
        }
    }

    static void Aim(Vector3 feet,Vector3 to)=>NightTwoScene.PreviewAim(feet,to);
#endif
}
