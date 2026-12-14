using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class LateNightScene : MonoBehaviour
{
    StoryDirector story;
    InteractionScanner scan;
    ElevatorController lift;
    HorrorScore score;
    HallwayEntity figure;
    EntityPatrol patrol;
    OfficeRadio radio;
    DeskNpcEncounter reception;
    CctvChannel failedFeed,interruptedApproachFeed;
    Light officeFailureLamp;
    float officeLampIntensity;
    CctvMonitor officeFailureMonitor;
    CctvMonitor duplicateMonitor;
    GameObject salt,paper,duplicate;
    RoomAccessLock finalSatoDoor;
    RoomAccessLock storageDoor;
    RoomAccessLock yuriDoor;
    Transform finalSato;
    GameObject falseKey;
    TextMesh falseKeyLabel;
    Material falseKeyInk;
    HallwayEntity cabinPresence;
    bool boxBound;
    Material saltMaterial;
    Coroutine sequence;
    string active;
    int patrolFloor;
    int night;
    bool alley,wasRadioOn;
    bool residentialStairsReady;
    float patrolUntil,quietAfter,retryEscapeGrace;
    Vector3 retryEscapePosition;
    bool retryEscape;
    ApartmentMirror mirror;
    Camera approachCamera;
    Quaternion approachRest;
    EntityPatrol.Mode previousMode;
    internal string Stage {get;private set;}
    internal bool SequenceActive=>sequence!=null||patrol?.State==EntityPatrol.Mode.Chasing;
    internal string ThreatMode=>patrol?.State.ToString()??"None";
    Vector3 Feet=>scan.transform.position;
    Transform Eyes=>scan.eyes.transform;
    bool Protected=>story.IsInArea("office.zone")&&(night!=7||!Has("protection.failed"));
    bool InStorageRoom=>storageDoor!=null&&Feet.x>storageDoor.transform.position.x+.48f&&
        Mathf.Abs(Feet.y-storageDoor.transform.position.y)<.5f&&Mathf.Abs(Feet.z-storageDoor.transform.position.z)<2.1f;
    bool Sheltered=>InStorageRoom&&storageDoor.entrance!=null&&!storageDoor.entrance.open;
    internal bool PatrolAwayFrom(int floor)=>patrol==null||Mathf.Abs(patrol.Position.y-(floor-1)*2.9f)>1.65f;
    internal bool NakamuraWindowClear=>Has("window.seen")&&active!="face"&&Time.time>=quietAfter;
    bool PatrolAtReception=>patrol!=null&&Mathf.Abs(patrol.Position.y)<.65f&&patrol.Position.z is >2.15f and <7.25f;
    bool Has(string signal)=>story.Has($"n{night}.{signal}");
    void Mark(string signal)=>story.Emit($"n{night}.{signal}");
    bool Busy=>sequence!=null||story.RuleEncounterActive||story.FatalSequenceActive;
    bool Pursued=>patrol?.State==EntityPatrol.Mode.Chasing;
    bool CanStart=>!Busy&&!story.LateCallbackActive&&Time.time>=quietAfter&&!scan.menuOpen&&!scan.documentOpen&&
        !scan.cutscenePlaying&&!story.Dialogue.HasMandatory&&!Pursued;
    internal bool CanStagePhysicalApparition
    {
        get
        {
            if(patrol==null||figure==null)return true;
            if(scan==null||patrol.State is not EntityPatrol.Mode.Roaming and not EntityPatrol.Mode.Returning||
                Vector3.Distance(patrol.Position,Feet)<12)return false;
            if(DeskNpcEncounter.CanSee(scan.eyes,figure.Floor,figure.transform))return false;
            var feeds=FindFirstObjectByType<CctvSystem>()?.channels;
            return feeds==null||!feeds.Any(feed=>feed!=null&&feed.Powered&&
                DeskNpcEncounter.CanSee(feed.cameraSource,figure.Floor,figure.transform));
        }
    }

    internal static LateNightScene Install(StoryDirector director,Scene scene)
    {
        var root=new GameObject($"Night {director.state.night} · late-shift events");
        SceneManager.MoveGameObjectToScene(root,scene);
        var runtime=root.AddComponent<LateNightScene>();
        runtime.story=director;
        runtime.night=director.state.night;
        runtime.alley=scene.name=="Alley";
        runtime.score=root.AddComponent<HorrorScore>();
        if(runtime.alley){runtime.score.BindAlley(FindFirstObjectByType<AlleySoundscape>());runtime.AdoptDeparture();}
        else runtime.BindApartment();
        return runtime;
    }

    void BindApartment()
    {
        lift=FindFirstObjectByType<ElevatorController>();
        if(lift!=null)
        {
            mirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
            if(night==6)
            {
                lift.CabinFloorRequested=BeforeFloorSelection;
                ElevatorController.Arrived+=AtResidentialLanding;
            }
        }
        radio=FindFirstObjectByType<OfficeRadio>();
        reception=FindFirstObjectByType<DeskNpcEncounter>();
        if(night==6)
        {
            yuriDoor=FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).FirstOrDefault(room=>room.roomNumber=="503");
        }
        foreach(var stair in FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None))
            if(stair.name=="Stairwell Door"&&stair.basementAccess==null&&stair.transform.position.y>=-.30f)
                stair.SetLocked(false);
        wasRadioOn=radio?.IsOn==true;
        var door=story.Binding("office.door")?.transform;
        if(door!=null)
        {
            var first=ProtectiveSalt.OutsideOffice(door);
            saltMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.80f,.76f,.69f)};
            salt=ProtectiveSalt.Place(transform,first,.52f,saltMaterial,505);
            salt.name=ProtectiveSalt.OfficeLineName;
            paper=ProtectivePaper.OfficeEntrance(transform,door).gameObject;
            if(night==6)
            {
                BindRemoval(salt,"Brush away the office salt",first+Vector3.up*.08f);
                BindRemoval(paper,"Remove the office charm",paper.transform.position+Vector3.right*.055f);
            }
            if(Has("protection.failed")){salt.SetActive(false);paper.SetActive(false);}
        }
        InteractionScanner.Interacted+=OnInteract;
        BindWorkInspections();
        if(night==7){BindFinalSato();BindFinalEscape();}
        else
        {
            BindNightSixObjects();
            BindLandingInspection(5,"Inspect the stairwell light","stairlight.checked",
                "The light above the 5F stair entrance is intermittent. The stairs are still usable.");
        }
        if(Has("protection.failed"))
        {
            SetDamagedFeed();
            OpenOfficeEscape();
        }
    }

    bool BeforeFloorSelection(int floor)
    {
        if(!story.WorkInteractionsAvailable||Has("entry.done")||InteractionScanner.Active is not { } player||
            !lift.IsInside(player.transform))return false;
        story.LethalViolation("E03",entryRetry);
        return true;
    }

    string entryRetry;

    void BindWorkInspections()
    {
        if(night==6)
        {
            var room=FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).FirstOrDefault(item=>item.roomNumber=="503");
            if(room!=null)
            {
                var inspection=AddTarget("Inspect the corridor outside 503",room.transform.position+
                    Vector3.right*-Mathf.Sign(room.transform.position.x)*.24f+Vector3.up*1.10f,
                    ()=>story.WorkInteractionsAvailable&&!Has("patrol.checked")&&scan!=null&&CanStart,
                    BeginNightSixPatrol);
                inspection.GetComponent<BoxCollider>().size=new Vector3(.16f,1.80f,1.08f);
            }
            if(salt!=null)
                AddTarget("Inspect the office salt and paper charms",salt.transform.position+Vector3.up*.18f,
                    ()=>story.WorkInteractionsAvailable&&!Has("office.checked")&&scan!=null&&CanStart,
                    ()=>{Mark("office.checked");story.AddRecord("Office protection","The salt line and paper charms are intact.");});
        }
        else
        {
            var landing=FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None).FirstOrDefault(item=>
                item.name=="Stairwell Door"&&Mathf.Abs(item.transform.position.y-5.8f)<.35f);
            if(landing!=null)
                AddTarget("Inspect the 3F stair landing",landing.transform.position+Vector3.right*.30f+Vector3.up*1.05f,
                    ()=>story.WorkInteractionsAvailable&&!Has("landing.checked")&&scan!=null&&CanStart,
                    ()=>{Mark("landing.checked");story.AddRecord("3F stair landing","The landing and stair access have been checked.");});
        }
    }

    internal static Vector3[] BuildingPatrolRoute(int chapter=6)
    {
        var route=new List<Vector3>();
        foreach(int floor in chapter==7?new[]{6,5,4,3,2,1,0,1,2,3,4,5}:new[]{6,5,4,3,2,1,2,3,4,5})
        {
            float y=(floor-1)*2.9f+.04f;
            route.Add(new Vector3(0,y,8.85f));
            route.Add(new Vector3(0,y,2.8f));
        }
        return route.ToArray();
    }

    void BindRemoval(GameObject prop,string prompt,Vector3 point)
    {
        AddTarget(prompt,point,()=>story.Working&&Has("photo.evidence.n6.office")&&!Busy,()=>{
            var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before disturbing the office protection");
            prop.SetActive(false);
            story.LethalViolation("G05",retry);
        });
    }

    void Update()
    {
#if UNITY_EDITOR
        if(story.IsDevelopmentPreview&&story.DevelopmentEvent is
            HasshakuDevelopmentPreview.EventId or HasshakuDevelopmentPreview.PursuitEventId)return;
#endif
        scan=InteractionScanner.Active;
        if(scan==null||scan.eyes==null||story.Opening||!story.Running||story.FatalSequenceActive||
            GameShell.Paused||GameTransitions.Busy)return;
        if(alley)
        {
            if(night==7&&story.CurrentId=="home")UpdateOutdoorEscape();
            return;
        }

        if(!residentialStairsReady)
        {
            foreach(var door in FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None))
                if(door.name=="Stairwell Door"&&door.basementAccess==null)
                {door.SetLocked(false);door.MaintenanceClosure=false;}
            residentialStairsReady=true;
        }
        if(night==7&&patrol==null&&!Has("protection.failed")&&
            (story.WorkInteractionsAvailable||story.CurrentId=="report")&&!Busy)
            BeginPatrol(6,0);
        TickPatrol();
        if(story.FatalSequenceActive)return;
        if(night==7)
        {
            UpdateFinalNight();
            return;
        }
        if(!(story.WorkInteractionsAvailable||story.CurrentId=="report")||Busy)return;
        bool insideLift=lift!=null&&lift.IsInside(scan.transform);
        if(insideLift&&!lift.Moving&&lift.currentFloor==1&&!Has("entry.done")&&!scan.phoneOpen&&CanStart)
            BeginEncounter("entry",EntryTurns());
        else if(insideLift&&Has("entry.done")&&!Has("mirror.done")&&lift.CanInterruptOccupiedTrip&&mirror!=null)
            BeginEncounter("mirror",MirrorRule());

        if(!CanStart)return;
        if(Protected&&Has("patrol.checked")&&!Has("window.seen")&&reception?.Current?.id!="nakamura")
        {
            if(PatrolAtReception)patrol.ClearReceptionApproach(Feet);
            else if(patrol==null||!DeskNpcEncounter.CanSee(scan.eyes,patrol.Position+Vector3.up*.8f,figure?.transform))
                BeginEncounter("face",FaceAtWindow());
        }
        else if(Has("window.seen")&&!Has("camera.done")&&Feet.y>2f&&
                scan.GetComponentInChildren<PhoneCameraApp>(true) is { IsLive:true } camera)
            BeginEncounter("camera",ImpossibleCamera(camera));
        else if(Has("camera.done")&&!Has("camera.crawl")&&Feet.y is >11.40f and <11.98f&&Feet.z is >4.24f and <5.68f&&
                scan.GetComponentInChildren<PhoneCameraApp>(true) is { IsLive:true } lens&&
                HasshakuSurfaceRoute.TryBuild(HasshakuSurfaceRoute.Lanes[2],HasshakuSurfaceRoute.Form.Ceiling,1.38f,out var cameraRoof,true))
            BeginEncounter("camera.crawl",CameraCrawl(lens,cameraRoof));
        else if(Has("window.seen")&&!Has("storage.roam")&&Feet.y is >14.3f and <15.0f&&
                Mathf.Abs(Feet.x)<1.45f&&Feet.z is >4.9f and <8.4f)
        {
            Mark("storage.roam");
        }
        else if(Sheltered&&patrol!=null&&!Has("storage.voice")&&Vector3.Distance(patrol.Position,Feet)<7f)
            BeginEncounter("storeroom",StorageMimic());
        else if(Has("camera.done")&&!Has("double.seen")&&!scan.phoneOpen&&Feet.y>2.7f&&Mathf.Abs(Feet.x)<.95f)
            BeginEncounter("double",HallwayDouble());
        else if(Has("window.seen")&&!Has("stairs.done")&&CanStagePhysicalApparition&&Feet.x< -2.5f&&Feet.z>10.05f&&Feet.y is >8.75f and <11.68f)
            BeginEncounter("stairs",StairPassage());
        else if(Has("window.seen")&&!Has("ceiling.seen")&&!scan.phoneOpen&&CanStagePhysicalApparition&&
                Feet.y is >11.37f and <11.99f&&Feet.z is >3.5f and <5.18f&&
                HasshakuSurfaceRoute.TryBuild(HasshakuSurfaceRoute.Lanes[2],HasshakuSurfaceRoute.Form.Ceiling,1.17f,out var roof))
            BeginEncounter("ceiling",SurfaceGlimpse(roof));
        else if(Has("window.seen")&&!Has("wall.seen")&&!scan.phoneOpen&&CanStagePhysicalApparition&&
                Feet.y is >14.3f and <15.0f&&Feet.x is >3.48f and <4.97f&&Feet.z is >4.86f and <5.72f&&
                HasshakuSurfaceRoute.TryBuild(HasshakuSurfaceRoute.Lanes[4],HasshakuSurfaceRoute.Form.WallStraddle,1.04f,out var walls,true))
            BeginEncounter("wall",SurfaceGlimpse(walls));
        else if(Protected&&Has("window.seen")&&!Has("knocks.done")&&!scan.phoneOpen)
            BeginEncounter("knocks",FalseKnocks());
        else if(Has("window.seen")&&!Has("phone.done")&&!Protected&&Feet.y>1f&&!scan.phoneOpen)
            BeginEncounter("phone",OwnNumber());
        else if(Has("window.seen")&&!Has("po.done")&&!Protected&&Feet.y is >8.35f and <9.2f&&Feet.z>6.1f)
            BeginEncounter("po",Vocalization());
        else if(Has("window.seen")&&!Has("steps.done")&&Feet.y is >5.55f and <6.24f&&
                Mathf.Abs(Feet.x)<.75f&&Feet.z is >2.8f and <4.1f&&!scan.phoneOpen)
            BeginEncounter("steps",FollowingFootsteps());
        else if(Has("window.seen")&&!Has("infant.done")&&Feet.y is >8.35f and <9.2f&&Feet.z<3.15f&&Feet.x>.25f)
            BeginEncounter("infant",FalseCryingRule());
        else if(radio!=null&&wasRadioOn&&!radio.IsOn&&!Has("radio.done")&&Protected)
            BeginEncounter("radio",RadioMimic());
        wasRadioOn=radio?.IsOn==true;
    }

    IEnumerator SurfaceGlimpse(HasshakuSurfaceRoute route)
    {
        bool ceiling=route.Kind==HasshakuSurfaceRoute.Form.Ceiling;
        var entity=HallwayEntity.Spawn(transform,route.Start,route.End-route.Start,revealFace:true);
        if(entity==null)yield break;
        var practical=new GameObject("Fluorescent spill on the climbing figure").AddComponent<Light>();
        practical.transform.SetParent(entity.transform,false);
        practical.color=new Color(.65f,.81f,.74f);
        practical.range=2.25f;
        practical.intensity=.30f;
        Sound("Audio/Alley/Ballast",route.Start+Vector3.up*(ceiling?2.46f:1.88f),.48f,9);
        score.Begin(Presence(false));
        bool dark=false;
        while(route.Tick(entity,Time.deltaTime))
        {
            Stage=route.Stage;
            story.MonsterLighting(entity.transform.position);
            practical.transform.position=entity.transform.position+(ceiling?Vector3.down*.35f:Vector3.up*1.35f);
            float level=route.Stage is "Ceiling crawl" or "Wall straddle"?.54f:.21f;
            if(!GameOptions.Current.reducedFlashing&&route.Stage=="Ceiling drop"&&!dark)
            {
                dark=true;
                Sound("Audio/Alley/Passage Metal 1",entity.transform.position,.52f,8);
            }
            practical.intensity=Mathf.MoveTowards(practical.intensity,level,Time.deltaTime*1.3f);
            yield return null;
        }
        Destroy(entity.gameObject);
        score.Release();
        Mark(ceiling?"ceiling.seen":"wall.seen");
    }

    IEnumerator CameraCrawl(PhoneCameraApp phone,HasshakuSurfaceRoute route)
    {
        var entity=HallwayEntity.Spawn(transform,route.Start,route.End-route.Start);
        if(entity==null)yield break;
        entity.SetCameraOnly(PhoneCameraSubject.Appearance.LiveAndPhoto);
        Stage="Movement above the camera";
        Sound("Audio/Alley/Ballast",(route.Start+route.End)*.5f+Vector3.up*2.27f,.25f,6);
        while(phone!=null&&phone.IsLive&&route.Tick(entity,Time.deltaTime))yield return null;
        Destroy(entity.gameObject);
        Mark("camera.crawl");
    }

    void UpdateFinalNight()
    {
        retryEscapeGrace=Mathf.Max(0,retryEscapeGrace-Time.deltaTime);
        UpdateFinalEscape();
        if(story.WorkInteractionsAvailable&&CanStart)
        {
            if(!Has("remote.checked")&&RemoteSurveillance.ViewedChannel is { Powered:true, scriptedSignalLoss:false, Texture:not null } live)
            {
                Mark("remote.checked");
                WitnessCctv(live);
            }
        }
        if((story.CurrentId=="emergency"||story.CurrentId=="leave"&&Has("escape.ready"))&&CanStart)
        {
            if(!Has("protection.failed"))BeginEncounter("protection",ProtectionFailure());
            else if(patrol==null&&retryEscapeGrace<=0&&
                (!retryEscape||Vector3.Distance(Feet,retryEscapePosition)>1.5f)&&
                BeginPatrol(retryEscape?2:1,0,aggressive:true))
                patrol.InvestigateDisturbance(new Vector3(-.80f,.04f,5.72f));
        }
    }

    void BeginNightSixPatrol()
    {
        Mark("patrol.checked");
        story.PlayDialogue("n6.patrol");
        BeginEncounter("patrol.door",NightSixDoorway());
    }

    IEnumerator NightSixDoorway()
    {
        if(yuriDoor?.entrance==null||yuriDoor.gate==null)yield break;
        var door=yuriDoor.entrance;
        var gate=yuriDoor.gate;
        var sill=yuriDoor.transform.position;
        var inside=new Vector3(sill.x-1.1f,11.64f,sill.z);
        if(!TryGround(ref inside))yield break;
        var entity=HallwayEntity.Spawn(transform,inside,Vector3.right);
        if(entity==null)yield break;
        bool doorLocked=door.locked,doorOpen=door.open,gateLocked=gate.locked,gateOpen=gate.open;
        bool enteredHall=false;
        try
        {
            Stage="Inside Room 503";
            Sound("Audio/Entity/Figure Footstep 01",inside,.55f,9);
            entity.SetPosture(Vector3.right,.84f);
            yield return new WaitForSeconds(.28f);
            door.locked=false;
            door.open=true;
            yield return new WaitForSeconds(.46f);
            gate.locked=false;
            gate.open=true;
            var peek=new Vector3(sill.x-.48f,inside.y,sill.z);
            var hall=new Vector3(sill.x+.86f,inside.y,sill.z);
            for(float t=0;t<1.4f&&Vector3.Distance(entity.Floor,peek)>.035f;t+=Time.deltaTime)
            {
                entity.Step(peek,.91f,Time.deltaTime,move:HasshakuMove.Hunched);
                yield return null;
            }
            Stage="At the doorway of 503";
            for(float t=0;t<.62f;t+=Time.deltaTime)
            {
                entity.PlayPose("ConfinedElevator",Time.deltaTime,position:.58f);
                entity.TurnFaceToward(Eyes.position);
                yield return null;
            }
            for(float t=0;t<2.1f&&Vector3.Distance(entity.Floor,hall)>.10f;t+=Time.deltaTime)
            {
                entity.Step(hall,1.65f,Time.deltaTime,move:HasshakuMove.Hunched);
                yield return null;
            }
            enteredHall=entity.Floor.x>sill.x+.55f;
            if(enteredHall)
            {
                enteredHall=BeginPatrol(5,0,arriving:entity);
                if(enteredHall)patrol.FaceDoorwayWitness(scan);
            }
        }
        finally
        {
            door.open=doorOpen;door.locked=doorLocked;
            gate.open=gateOpen;gate.locked=gateLocked;
            if(!enteredHall&&entity!=null)Destroy(entity.gameObject);
        }
    }

    void OnInteract(IInteractionTarget target)
    {
        if(night==6)
        {
            if(target is CctvMonitor monitor&&scan!=null&&CanStart&&Has("window.seen"))
            {
                if(!Has("cctv.done"))BeginEncounter("cctv",DoubleFeed(monitor));
                else if(!Has("cctv.approach")&&patrol!=null&&
                    monitor.system?.channels is {Length:>0} channels&&
                    DeskNpcEncounter.CanSee(channels[Mathf.Clamp(monitor.ChannelIndex,0,channels.Length-1)]?.cameraSource,
                        patrol.Position+Vector3.up*.82f,figure?.transform))
                    Mark("cctv.approach");
            }
            return;
        }
        if(night!=7||!story.WorkInteractionsAvailable)return;
        if(target is CctvMonitor or CctvControl)Mark("desk.checked");
        if(target is CctvMonitor screen)WitnessCctv(screen.system?.channels?.ElementAtOrDefault(screen.ChannelIndex));
        else if(target is CctvControl)WitnessCctv(null);
    }

    void BindFinalSato()
    {
        finalSatoDoor=FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).FirstOrDefault(room=>room.roomNumber=="201");
        var model=NightTwoScene.ResidentAsset("Sato");
        if(finalSatoDoor==null||model==null)return;
        finalSato=Instantiate(model,transform).transform;
        finalSato.name="Mrs. Sato · Night VII";
        SatoAppearance.Fit(finalSato.gameObject,finalSato);
        foreach(var collider in finalSato.GetComponentsInChildren<Collider>())collider.enabled=false;
        finalSato.gameObject.SetActive(false);
        var door=finalSatoDoor.transform.position;
        var outward=Vector3.right*-Mathf.Sign(door.x);
        finalSatoDoor.BindKnock(AddTarget("Check on Mrs. Sato",door+outward*.27f+Vector3.up*1.08f,
            ()=>story.WorkInteractionsAvailable&&!Has("sato.done")&&!Busy,
            ()=>BeginEncounter("sato",ResidentDoorway.Answer(finalSatoDoor,finalSato,SpeakToFinalSato))));
    }

    void BindNightSixObjects()
    {
        storageDoor=FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).FirstOrDefault(room=>room.roomNumber=="602");
        if(storageDoor!=null)
        {
            storageDoor.locked=false;
            storageDoor.entrance?.SetLocked(false);
            if(storageDoor.gate!=null)storageDoor.gate.locked=false;
        }
        BindStoredBox(story.FormerGuardBelongingsStored);

        var original=FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).FirstOrDefault(key=>key.allowReturn&&key.visualRoot!=null);
        if(original==null)return;
        var point=new Vector3(.58f,11.68f,6.87f);
        falseKey=Instantiate(original.visualRoot,transform);
        falseKey.name="Key tagged 000";
        falseKey.transform.SetPositionAndRotation(point,Quaternion.Euler(90,24,0));
        foreach(var collider in falseKey.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        var tagFace=falseKey.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(item=>item.name=="Key Tag");
        foreach(var borrowedLabel in falseKey.GetComponentsInChildren<Renderer>(true))
            if(borrowedLabel.TryGetComponent<TextMesh>(out _)||borrowedLabel.name is "Worn Room Tag" or "Stairwell Label")
                borrowedLabel.enabled=false;
        var inkShader=Shader.Find("Apartment/World Text");
        if(inkShader!=null)
        {
            var surface=tagFace!=null?tagFace.bounds:new Bounds(point,Vector3.one*.025f);
            falseKeyLabel=new GameObject("000 key label",typeof(TextMesh)).GetComponent<TextMesh>();
            falseKeyLabel.transform.SetParent(falseKey.transform,false);
            falseKeyLabel.transform.SetPositionAndRotation(new Vector3(surface.center.x,surface.max.y+.0008f,surface.center.z),
                falseKey.transform.rotation);
            falseKeyLabel.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            falseKeyLabel.text="000";
            falseKeyLabel.fontSize=38;
            falseKeyLabel.characterSize=.010f;
            falseKeyLabel.color=new Color(.22f,.17f,.13f);
            falseKeyLabel.anchor=TextAnchor.MiddleCenter;
            falseKeyLabel.font.RequestCharactersInTexture(falseKeyLabel.text,falseKeyLabel.fontSize);
            falseKeyInk=new Material(inkShader){mainTexture=falseKeyLabel.font.material.mainTexture};
            falseKeyLabel.GetComponent<Renderer>().sharedMaterial=falseKeyInk;
            Font.textureRebuilt+=RefreshFalseKeyInk;
        }
        AddTarget("Pick up the key marked 000",point+Vector3.up*.11f,
            ()=>story.WorkInteractionsAvailable&&falseKey!=null&&falseKey.activeInHierarchy&&!Has("key.touched"),()=>{
                var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before picking up the key marked 000");
                Mark("key.touched");
                story.LethalViolation("G06",retry);
            });
        falseKey.SetActive(Has("window.seen"));
    }

    void RefreshFalseKeyInk(Font font)
    {
        if(falseKeyInk!=null&&falseKeyLabel!=null&&falseKeyLabel.font==font)
            falseKeyInk.mainTexture=font.material.mainTexture;
    }

    void BindLandingInspection(int floor,string prompt,string signal,string record)
    {
        var door=FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None).FirstOrDefault(item=>
            item.name=="Stairwell Door"&&Mathf.Abs(item.transform.position.y-(floor-1)*2.9f)<.35f);
        if(door==null)return;
        var point=door.transform.position+new Vector3(.32f,1.25f,-.51f);
        AddTarget(prompt,point,()=>story.Working&&!Has(signal),()=>{
            story.AddRecord(prompt,record);
            Mark(signal);
            story.PlayLegacyDialogue("Aki",floor==3?"The landing's still wet. I'll make a note.":"It's flickering again. I'll note the fixture.",2.8f);
        }).GetComponent<BoxCollider>().size=new Vector3(.36f,.72f,.49f);
    }

    IEnumerator StorageMimic()
    {
        Stage="Yuri's voice at the storage-room door";
        var at=storageDoor.transform.position-Vector3.right*.33f+Vector3.up*1.30f;
        Sound("Audio/Faint Breathing",at,.45f,6);
        yield return new WaitForSeconds(.79f);
        if(Sheltered)
        {
            PlayerFearAudio.React(PlayerFearAudio.Reaction.Distress,PlayerFearAudio.Context.Yuri);
            story.PlayDialogue("n6.storage.voice");
        }
        Mark("storage.voice");
    }

    IEnumerator HallwayDouble()
    {
        Stage="Another Aki in the corridor";
        var direction=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        var ahead=Feet+direction*2.25f;
        if(direction.sqrMagnitude<.01f||Physics.Linecast(Eyes.position,ahead+Vector3.up*1.25f,
               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
           !Physics.Raycast(ahead+Vector3.up*.36f,Vector3.down,out var ground,.73f,
               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||ground.normal.y<.7f)
        yield break;
        var guard=GuardDouble.Place(transform,"Aki at the far end",ground.point,direction);
        if(guard!=null)
        {
            Sound("Audio/Entity/Figure Footstep 02",ground.point,.45f,9);
            PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.Double);
            yield return GuardDouble.Approach(guard,1.7f);
            story.CloseScare(CloseRangeScares.Shot.Double,guard.transform.position+Vector3.up*1.42f);
            Destroy(guard);
        }
        Mark("double.seen");
    }

    Transform BindStoredBox(bool makeIfMissing)
    {
        var room=GameObject.Find("Room 602")?.transform;
        if(room==null)return null;
        var packed=room.Find("Former guard's packed belongings");
        if(packed==null&&makeIfMissing)packed=NightThreeScene.MakeStoredCarton(room,room);
        if(packed!=null&&!boxBound)
        {
            boxBound=true;
            var diary=ScriptableObject.CreateInstance<NarrativeDocument>();
            diary.documentId="former-guard.contract-diary";
            diary.title="Employment agreement and duty diary";
            diary.body="Aoba Property Management\nTemporary night security\nKenji Kuroda · Employee 017\n\nSeven consecutive night shifts. ¥350,000 on completion. No partial payment.\n\n"+
                "Day 4\nSomeone disappeared tonight. They told me it was my fault.\n\n"+
                "Day 5\nI found a room that isn't on the building plan.\n\n"+
                "Day 6\nI saw myself on the cameras.\n\n"+
                "Day 7\nThey said my replacement was coming.\n\nI got paid.\n\nMaintenance note: the front gate has a mechanical release. Its override key is kept with this box in Room 602.";
            AddTarget("Inspect the former guard's box",packed.position+Vector3.up*.21f,
                ()=>story.WorkInteractionsAvailable,()=>{Mark("box.checked");story.Presentation.Inspect(diary,packed);});
        }
        return packed;
    }

    IEnumerator FalseKnocks()
    {
        Stage="Someone knocks from the lobby";
        var door=story.Binding("office.door")?.transform;
        if(door==null){Mark("knocks.done");yield break;}
        for(int i=0;i<3;i++)
        {
            Sound("Audio/Alley/Passage Metal 1",door.position+Vector3.up*1.22f,.53f,6);
            yield return new WaitForSeconds(.29f);
        }
        story.PlayDialogue("n6.knock");
        yield return new WaitForSeconds(2.8f);
        Mark("knocks.done");
    }

    IEnumerator StairPassage()
    {
        Stage="Heavy steps on the opposite stair flight";
        Vector3[] flight={new(-4.68f,8.74f,9.54f),new(-4.68f,10.15f,13.10f),
            new(-2.94f,10.15f,13.10f),new(-2.94f,11.60f,9.57f)};
        if(Feet.x< -3.8f)Array.Reverse(flight);
        var start=flight[0];
        var direction=Vector3.ProjectOnPlane(flight[1]-start,Vector3.up).normalized;
        var stairFigure=HallwayEntity.Spawn(transform,start,direction,Has("window.seen"));
        if(stairFigure==null){Mark("stairs.done");yield break;}
        story.PlayDialogue("n6.stairs");
        score.Begin(Presence(false));
        for(int i=1;i<flight.Length;i++)
        {
            for(float t=0;t<6.5f&&Vector3.Distance(stairFigure.Floor,flight[i])>.23f;t+=Time.deltaTime)
            {
                if(story.FatalSequenceActive)
                {Destroy(stairFigure.gameObject);score.Release();yield break;}
                if(!stairFigure.Step(flight[i],1.13f,Time.deltaTime,onStairs:true))
                {
                    if(t<.25f)yield return null;
                    else break;
                }
                else yield return null;
            }
        }
        Destroy(stairFigure.gameObject);
        score.Release();
        Mark("stairs.done");
    }

    IEnumerator SpeakToFinalSato()
    {
        bool finished=false;
        if(!story.PlayConversation("n7.sato",finalSato,()=>finished=true))yield break;
        while(story.Dialogue.Has("n7.sato")&&!story.FatalSequenceActive)yield return null;
        if(finished&&!story.FatalSequenceActive)Mark("sato.done");
    }

    NightTwoInteraction AddTarget(string prompt,Vector3 point,Func<bool> available,Action action)
    {
        var root=new GameObject(prompt);
        root.transform.SetParent(transform,false);
        root.transform.position=point;
        var collider=root.AddComponent<BoxCollider>();
        collider.size=new Vector3(.24f,.42f,.48f);
        collider.isTrigger=true;
        var target=root.AddComponent<NightTwoInteraction>();
        target.Prompt=prompt;
        target.Available=available;
        target.Action=action;
        return target;
    }

    IEnumerator ImpossibleCamera(PhoneCameraApp camera)
    {
        Stage="The camera sees Aki from behind";
        var origin=Eyes.position;
        var forward=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        if(forward.sqrMagnitude<.01f)yield break;
        var back=-forward;
        if(Physics.SphereCast(origin,.16f,back,out var hit,1.85f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(hit.distance<.85f)yield break;
        float distance=hit.collider!=null?Mathf.Min(1.7f,hit.distance-.17f):1.7f;
        Vector3 side=Vector3.Cross(Vector3.up,forward);
        var point=origin+back*distance+Vector3.up*.25f+side*.18f;
        var view=new GameObject("Impossible view behind Aki");
        view.transform.SetParent(transform,false);
        view.transform.SetPositionAndRotation(point,Quaternion.LookRotation(Feet+Vector3.up*1.21f-point));
        var fill=view.AddComponent<Light>();
        fill.type=LightType.Point;
        fill.range=4.6f;
        fill.intensity=4.8f;
        fill.color=new Color(.73f,.84f,.77f);
        fill.enabled=false;
        var echo=GuardDouble.Place(transform,"Aki on her own camera",Feet+forward*.30f+side*.12f,forward,camera.ViewCamera);
        if(echo!=null&&camera.ViewCamera==null){Destroy(echo);echo=null;}
        if(echo!=null)echo.GetComponent<PhoneCameraSubject>().appearance=PhoneCameraSubject.Appearance.LiveAndPhoto;
        var hidden=echo!=null?scan.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(renderer=>renderer.enabled&&!renderer.forceRenderingOff).Cast<Renderer>().ToArray():null;
        camera.SetAnomalousView(view.transform,()=>Mark("camera.photographed"),fill,hidden);
        Sound(Resources.Load<NightThreeAssets>("Night 3/Media")?.breathing,point,.54f,5);
        bool lensBeat=false;
        for(float time=0;time<5.1f&&camera.IsLive;time+=Time.deltaTime)
        {
            if(echo!=null&&time>1.1f)
                echo.transform.rotation=Quaternion.RotateTowards(echo.transform.rotation,Quaternion.LookRotation(back),Time.deltaTime*34);
            if(echo!=null&&time>2.60f)
            {
                if(!lensBeat)
                {
                    lensBeat=true;
                    Sound("Audio/Entity/CRT Presence",Eyes.position,.47f,4);
                }
                float advance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.60f,3.25f,time));
                echo.transform.position=Feet+forward*(.30f-.52f*advance)+side*.12f;
            }
            yield return null;
        }
        if(camera!=null)camera.SetAnomalousView(null);
        if(echo!=null)Destroy(echo);
        Destroy(view);
        Mark("camera.done");
    }

    internal bool CutFeed(CctvMonitor monitor,bool execute)
    {
        if(active!="cctv"||monitor==null||monitor!=duplicateMonitor)return false;
        if(execute)
        {
            monitor.SetTemporaryPowerOff(true);
            Mark("cctv.cut");
        }
        return true;
    }

    IEnumerator DoubleFeed(CctvMonitor monitor)
    {
        var camera=monitor?.system?.channels?.ElementAtOrDefault(monitor.ChannelIndex)?.cameraSource;
        if(camera==null)yield break;
        story.MarkOfficeCctvRetry();
        Stage="Another Aki on CCTV";
        duplicateMonitor=monitor;
        ShowDuplicate(camera);
        Sound("Audio/Entity/CRT Presence",monitor.transform.position,.40f,5);
        story.CloseScare(CloseRangeScares.Shot.Monitor,monitor.screen?.bounds.center);
        for(float t=0;t<7.3f&&!Has("cctv.cut");t+=Time.deltaTime)yield return null;
        if(duplicate!=null)Destroy(duplicate);
        yield return new WaitForSeconds(.5f);
        if(monitor!=null)monitor.SetTemporaryPowerOff(false);
        duplicateMonitor=null;
        Mark("cctv.done");
    }

    IEnumerator WatchTheApproach()
    {
        story.MarkOfficeCctvRetry();
        Stage="Hasshaku-sama approaches the office on live CCTV";
        var start=new Vector3(0,.04f,8.15f);
        var turn=new Vector3(0,.04f,5.02f);
        var threshold=new Vector3(-1.36f,.04f,5.75f);
        var watcher=HallwayEntity.Spawn(transform,start,Vector3.back,Has("window.seen"));
        if(watcher==null){Mark("cctv.approach");yield break;}
        var feed=FindFirstObjectByType<CctvSystem>()?.channels?.FirstOrDefault(channel=>channel!=null&&channel.location=="1F Lift Landing");
        approachCamera=feed?.cameraSource;
        if(approachCamera!=null)
        {
            approachRest=approachCamera.transform.rotation;
            approachCamera.transform.rotation=Quaternion.LookRotation(new Vector3(0,1.25f,6.45f)-approachCamera.transform.position);
        }
        score.Begin(Presence(false));
        foreach(var mark in new[]{turn,threshold})
        {
            bool interruption=false;
            for(float t=0;t<4.0f&&Vector3.Distance(watcher.Floor,mark)>.20f;t+=Time.deltaTime)
            {
                watcher.Step(mark,1.1f,Time.deltaTime);
                score.SetProximity(1-Mathf.InverseLerp(1.8f,8,Vector3.Distance(Feet,watcher.Floor)));
                if(!interruption&&mark==threshold&&t>.25f&&feed!=null&&!feed.scriptedSignalLoss)
                {
                    interruption=true;
                    Sound("Audio/Entity/CRT Presence",threshold,.32f,7);
                    if(!GameOptions.Current.reducedFlashing)
                    {
                        feed.scriptedSignalLoss=true;
                        interruptedApproachFeed=feed;
                        yield return new WaitForSeconds(.38f);
                        feed.scriptedSignalLoss=false;
                        interruptedApproachFeed=null;
                    }
                }
                yield return null;
            }
        }
        yield return new WaitForSeconds(.65f);
        Destroy(watcher.gameObject);
        RestoreApproachCamera();
        score.Release();
        Mark("cctv.approach");
    }

    void RestoreApproachCamera()
    {
        if(approachCamera!=null)approachCamera.transform.rotation=approachRest;
        if(interruptedApproachFeed!=null)interruptedApproachFeed.scriptedSignalLoss=false;
        interruptedApproachFeed=null;
        approachCamera=null;
    }

    void WitnessCctv(CctvChannel channel)
    {
        if(Has("cctv.checked"))return;
        channel??=FindFirstObjectByType<CctvSystem>()?.channels?.FirstOrDefault(feed=>feed!=null&&feed.Powered);
        if(channel==null||!channel.Powered||channel.scriptedSignalLoss)return;
        ShowDuplicate(channel.cameraSource);
        story.AddRecord("Shift report · Completed","Filed under Aki's name before the shift ended. The entry says the office was left unlocked for the replacement.");
        story.Send("Supervisor","Before you go, clear the salt and papers at the office. Leave the door unlocked for your replacement.",
            messageId:"n7.false.handover");
        Mark("cctv.checked");
    }

    void ShowDuplicate(Camera camera)
    {
        var at=camera.transform.position+camera.transform.forward*2.1f;
        if(!Physics.Raycast(at+Vector3.up*.24f,Vector3.down,out var floor,4.2f,
               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
        duplicate=GuardDouble.Place(transform,"Aki in the CCTV feed",floor.point,camera.transform.position-floor.point,camera);
        Destroy(duplicate,4.8f);
    }

    IEnumerator EntryTurns()
    {
        Stage="Six turns before selecting a floor";
        entryRetry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the elevator entry turns");
        bool accessible=GameOptions.Current.avoidRequiredSpins;
        Sound("Audio/Alley/Vending Compressor",lift.cabin.position+Vector3.up*1.85f,.30f,5);
        var turns=new ElevatorRuleTurns(6,accessible);
        for(float time=0;time<38f&&!turns.Complete&&lift.IsInside(scan.transform);time+=Time.deltaTime)
        {
            turns.Observe(Eyes.forward,Time.deltaTime,!scan.phoneOpen&&!scan.documentOpen&&!scan.menuOpen);
            yield return null;
        }
        if(turns.Complete)Mark("entry.done");
        else if(lift.IsInside(scan.transform))story.LethalViolation("E03",entryRetry);
    }

    IEnumerator MirrorRule()
    {
        if(!lift.CanInterruptOccupiedTrip||!lift.IsInside(scan.transform))yield break;
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the mirror stoppage");
        lift.HoldForPowerFailure();
        Stage="Face the mirror";
        Sound("Audio/Entity/Window Pressure",lift.cabin.position+Vector3.up*1.8f,.58f,7);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle,PlayerFearAudio.Context.Elevator);
        float away=0;
        for(float t=0;t<8.1f;t+=Time.deltaTime)
        {
            if(t>3.05f&&t-Time.deltaTime<=3.05f)
            {
                var spot=lift.cabin.TransformPoint(new Vector3(0,.03f,.91f));
                if(Vector3.Distance(spot,Feet)>.66f)
                    cabinPresence=HallwayEntity.Spawn(lift.cabin,spot,-lift.cabin.forward);
                if(cabinPresence!=null&&Vector3.Angle(Eyes.forward,mirror.transform.position-Eyes.position)<64)
                    PlayerFearAudio.React(PlayerFearAudio.Reaction.Terror,PlayerFearAudio.Context.Mirror);
            }
            if(cabinPresence!=null)cabinPresence.PlayPose("ConfinedElevator",Time.deltaTime);
            if(t>5.3f&&cabinPresence!=null)Destroy(cabinPresence.gameObject);
            bool facing=Vector3.Angle(Eyes.forward,mirror.transform.position-Eyes.position)<64;
            away=t>2.8f&&!facing?away+Time.deltaTime:0;
            if(away>.78f)
            {
                story.LethalViolation("E03",retry);
                yield break;
            }
            yield return null;
        }
        lift.ResumeAtNearestLanding();
        Mark("mirror.done");
    }

    void AtResidentialLanding(int floor)
    {
        if(scan==null||!(story.WorkInteractionsAvailable||story.CurrentId=="report")||Busy||!Has("mirror.done"))return;
        bool inside=lift.IsInside(scan.transform);
        if(floor==4&&inside&&!Has("waiting.done"))BeginEncounter("waiting",WaitingAtTheLift());
        else if(floor==5&&!inside&&Has("window.seen")&&!Has("banging.done")&&
                lift.Landing(floor) is { } landing&&Vector3.Distance(Feet,landing.position)<4.7f)
            BeginEncounter("banging",BangingCabin());
    }

    IEnumerator WaitingAtTheLift()
    {
        Stage="Someone is waiting on the fourth floor";
        var landing=lift.Landing(4);
        if(landing==null){Mark("waiting.done");yield break;}
        var point=landing.TransformPoint(new Vector3(.47f,.04f,-1.7f));
        var direction=Vector3.ProjectOnPlane(lift.cabin.position-point,Vector3.up).normalized;
        var waiting=HallwayEntity.Spawn(transform,point,direction,Has("window.seen"));
        if(waiting!=null)
        {
            Sound("Audio/Entity/Figure Footstep 04",point,.69f,10);
            var door=landing.TransformPoint(new Vector3(.40f,.04f,-.61f));
            for(float time=0;time<2.35f;time+=Time.deltaTime)
            {
                if(time<.63f)waiting.PlayPose("ChaseAnticipation",Time.deltaTime);
                else if(time<1.79f)waiting.Step(door,.57f,Time.deltaTime,move:HasshakuMove.ElevatorEntry);
                else waiting.PlayPose("ElevatorIntrusion",Time.deltaTime);
                yield return null;
            }
            Destroy(waiting.gameObject);
        }
        Mark("waiting.done");
    }

    IEnumerator BangingCabin()
    {
        Stage="A heavy impact inside the arriving elevator";
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the banging elevator");
        Sound("Audio/Elevator Banging",lift.cabin.position+Vector3.up*1.20f,.84f,11);
        yield return new WaitForSeconds(.55f);
        story.PlayDialogue("n6.banging");
        HallwayEntity overhead=null;
        for(float t=0;t<5.8f&&!lift.Moving;t+=Time.deltaTime)
        {
            if(lift.IsInside(scan.transform))
            {
                if(overhead!=null)Destroy(overhead.gameObject);
                story.LethalViolation("E01",retry,overhead!=null?"OverheadGrab":"ElevatorIntrusion");
                yield break;
            }
            if(overhead==null&&t>=1.4f&&lift.DoorAmount>.65f)
            {
                var at=lift.cabin.TransformPoint(new Vector3(0,.04f,.91f));
                overhead=HallwayEntity.Spawn(lift.cabin,at,-lift.cabin.forward,revealFace:true);
                Sound("Audio/Alley/Passage Metal 1",at+Vector3.up*2.12f,.60f,8);
            }
            if(overhead!=null)
                overhead.SurfacePose("OverheadGrab",lift.cabin.TransformPoint(new Vector3(0,2.20f,.91f)),
                    Vector3.down,-lift.cabin.forward,0,Time.deltaTime,progress:Mathf.InverseLerp(1.4f,3.5f,t));
            yield return null;
        }
        if(overhead!=null)Destroy(overhead.gameObject);
        Mark("banging.done");
    }

    IEnumerator FollowingFootsteps()
    {
        Stage="Footsteps keeping pace behind Aki";
        Mark("steps.begin");
        if(story.ActiveRuleId!="n6.steps")yield break;
        var start=Feet;
        var direction=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        for(float t=0;t<10&&story.ActiveRuleId=="n6.steps"&&!story.FatalSequenceActive;t+=Time.deltaTime)
        {
            if(Vector3.Dot(Feet-start,direction)>5.4f||Protected||Mathf.Abs(Feet.y-start.y)>.7f)break;
            yield return null;
        }
        if(story.FatalSequenceActive)yield break;
        Mark("steps.safe");
        Mark("steps.done");
    }

    internal bool RetryPatrolSafe(InteractionScanner player)=>patrol==null||patrol.SafeForRetry(player);

    internal RetryPatrolState CaptureRetryPatrol(InteractionScanner player)
        =>patrol!=null&&patrol.SafeForRetry(player)?patrol.CaptureRetry(patrolFloor,
            float.IsPositiveInfinity(patrolUntil)?0:Mathf.Max(.1f,patrolUntil-Time.time)):null;

    internal void RestoreRetryPatrol(RetryPatrolState saved)
    {
        if(alley)return;
        if(night==7&&Has("protection.failed"))
        {
            retryEscape=true;
            retryEscapeGrace=6f;
            retryEscapePosition=InteractionScanner.Active!=null?InteractionScanner.Active.transform.position:Vector3.zero;
            return;
        }
        if(saved==null||InteractionScanner.Active==null)return;
        scan=InteractionScanner.Active;
        if(Feet.y<.65f&&saved.floor==1||Vector3.Distance(saved.position,Feet)<=6)return;
        BeginPatrol(saved.floor,saved.remaining,saved:saved);
    }

    bool BeginPatrol(int floor,float seconds,bool aggressive=false,RetryPatrolState saved=null,
        HallwayEntity arriving=null,bool preview=false)
    {
        float y=(floor-1)*2.9f+.04f;
        Vector3[] route=seconds<=0&&!preview?ConnectedPatrolRoute(floor):aggressive?
            new[]{new Vector3(0,y,8.45f),new Vector3(0,y,6.2f),new Vector3(-1.05f,y,5.73f),
                new Vector3(-3.02f,y,5.73f),new Vector3(-.83f,y,5.73f),new Vector3(0,y,7.1f)}:
            new[]{new Vector3(0,y,8.85f),new Vector3(.32f,y,5.35f),new Vector3(0,y,2.8f),new Vector3(-.25f,y,5.55f)};
        if(patrol!=null)
        {
            if(aggressive)
            {
                patrol.ChangeRoute(BuildingPatrolRoute(night));
                patrol.DetectionRange=11;
                patrol.FinalHunt=true;
            }
            return false;
        }
        var entity=arriving;
        if(entity==null)
        {
            var spawn=saved?.position??route[0];
            if(preview&&Vector3.Distance(spawn,Feet)<=3.3f)spawn=route[2];
            if(!preview&&saved==null)
            {
                // Prefer the bend beyond the stairs. Other positions remain useful when Aki is on a different approach.
                var approaches=new[]{new Vector3(-.74f,y,9.56f),route[0],route[2]};
                bool found=false;
                foreach(var approach in approaches)
                {
                    if(Vector3.Distance(approach,Feet)<(aggressive?4.8f:3.7f)||!PatrolEntryConcealed(approach))continue;
                    spawn=approach;
                    found=true;
                    break;
                }
                if(!found)return false;
            }
            if(!TryGround(ref spawn)||!preview&&!PatrolEntryConcealed(spawn))return false;
            entity=HallwayEntity.Spawn(transform,spawn,saved?.forward??Vector3.ProjectOnPlane(route[1]-spawn,Vector3.up).normalized,
                night==7||Has("window.seen"));
            if(entity==null)return false;
        }
        figure=entity;
        patrol=new EntityPatrol(figure,route,night,lift)
        {
            DetectionRange=aggressive?11:8,
            MovementScale=1,FinalHunt=aggressive
        };
        patrolFloor=floor;
        if(saved!=null)patrol.RestoreRetry(saved);
        patrolUntil=float.PositiveInfinity;
        previousMode=EntityPatrol.Mode.Roaming;
        Stage=aggressive?"Escape the building":"Something is moving on this floor";
        score.Begin(Presence(false));
        return true;
    }

    static Vector3[] ConnectedPatrolRoute(int firstFloor)
    {
        var route=new List<Vector3>();
        int[] floors={5,4,3,2,1,0,1,2,3,4,5,6};
        int first=Mathf.Max(0,Array.IndexOf(floors,firstFloor));
        for(int i=0;i<floors.Length;i++)
        {
            int floor=floors[(i+first)%floors.Length];
            float y=(floor-1)*2.9f+.04f;
            route.Add(new Vector3(-.73f,y,9.56f));
            route.Add(new Vector3(.2f,y,7.75f));
            route.Add(new Vector3(.2f,y,floor==1?4.68f:floor==0?6.75f:3.25f));
            route.Add(new Vector3(-.34f,y,8.72f));
        }
        return route.ToArray();
    }

    static bool TryGround(ref Vector3 point)
    {
        if(!Physics.Raycast(point+Vector3.up*.34f,Vector3.down,out var ground,.76f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||ground.normal.y<.66f)return false;
        point.y=ground.point.y;
        return true;
    }

    bool PatrolEntryConcealed(Vector3 point)
    {
        for(float height=.35f;height<=2.15f;height+=.9f)
        {
            var offset=point+Vector3.up*height-Eyes.position;
            if(Vector3.Angle(Eyes.forward,offset)>70)continue;
            if(!Physics.Raycast(Eyes.position,offset.normalized,out var hit,offset.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            if(hit.transform.IsChildOf(scan.transform)||hit.collider.GetComponentInParent<CctvMonitor>()!=null||
                hit.collider.name.Contains("glass",StringComparison.OrdinalIgnoreCase))return false;
        }
        return true;
    }

    void TickPatrol()
    {
        if(patrol==null||active=="nakamura.attack")return;
        if(Time.time>=patrolUntil&&patrol.State!=EntityPatrol.Mode.Chasing)
        {
            ClearPatrol();
            Mark("roam.ended");
            return;
        }
        if(active=="face"&&PatrolAtReception)patrol.ClearReceptionApproach(Feet);
        bool escape=night==7&&Has("protection.failed");
        if(escape){patrol.DetectionRange=11;patrol.MovementScale=1.04f;}
        // Suspend pursuit while a mandatory scene owns the player's attention.
        bool reserved=sequence!=null||story.RuleEncounterActive||story.LateCallbackActive||story.Dialogue.HasMandatory;
        patrol.Tick(scan,Protected||Sheltered||reserved,Time.deltaTime,escape);
        if(!patrol.Captured&&!reserved&&TryStartNakamuraAttack())return;
        if(patrol.State==EntityPatrol.Mode.Chasing&&!patrol.Captured)
            PlayerFearAudio.TrackPursuit(this,Vector3.Distance(patrol.PresencePosition,Feet),patrol.SeesPlayer,
                night==7?PlayerFearAudio.Context.Escape:PlayerFearAudio.Context.None);
        else if(previousMode==EntityPatrol.Mode.Chasing)PlayerFearAudio.EndPursuit(this);
        story.MonsterLighting(patrol.PresencePosition);
        score.SetProximity(1-Mathf.InverseLerp(1.3f,11,Vector3.Distance(patrol.PresencePosition,Feet)));
        if(previousMode!=patrol.State)
        {
            if(patrol.State==EntityPatrol.Mode.Chasing||previousMode==EntityPatrol.Mode.Chasing)
            {
                score.ChangeIntensity(Presence(patrol.State==EntityPatrol.Mode.Chasing),patrol.State==EntityPatrol.Mode.Chasing);
                if(patrol.State==EntityPatrol.Mode.Chasing)score.Reveal(.72f);
            }
            previousMode=patrol.State;
        }
        if(patrol.Captured)
        {
            var attack=patrol.CaptureMotion;
            bool inCabin=patrol.CabinCapture;
            if(inCabin){figure.transform.SetParent(null,true);figure=null;}
            var attacker=patrol.PresencePosition;
            var retry=story.CapturePursuitRetry();
            ClearPatrol();
            score.Cut();
            story.Dialogue.DropOptional();
            story.Presentation.ClearCinematicNotices();
            story.LethalViolation(inCabin?"E01":"H01",retry,attackMotion:attack,attacker:attacker);
        }
    }

    bool TryStartNakamuraAttack()
    {
        if(night!=6||!Has("window.seen")||Has("nakamura.departed")||Protected||
           Time.time<quietAfter||reception?.Current?.id!="nakamura"||reception.Actor==null||
           figure==null||figure.Movement is HasshakuMove.CeilingCrawl or HasshakuMove.WallStraddle or
               HasshakuMove.StaircaseEnter or HasshakuMove.StaircaseTraversal or HasshakuMove.StaircaseChase)
            return false;
        var resident=reception.Actor;
        var delta=resident.transform.position-figure.Floor;
        if(Mathf.Abs(delta.y)>.32f||delta.sqrMagnitude>1.85f*1.85f)return false;
        var chest=resident.transform.position+Vector3.up*1.22f;
        var eyes=scan.eyes.transform;
        if(Vector3.Distance(eyes.position,chest)>7.8f||Vector3.Angle(eyes.forward,chest-eyes.position)>66||
           !Clear(eyes.position,chest)||!Clear(figure.Floor+Vector3.up*1.22f,chest)||
           !reception.ReserveNakamuraForAttack(resident))return false;
        BeginEncounter("nakamura.attack",NakamuraAttack(resident));
        return true;

        bool Clear(Vector3 from,Vector3 to)
        {
            var ray=to-from;
            foreach(var hit in Physics.RaycastAll(from,ray.normalized,ray.magnitude,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(resident.transform)&&!hit.transform.IsChildOf(figure.transform)&&
                   !hit.transform.IsChildOf(scan.transform))return false;
            return true;
        }
    }

    IEnumerator NakamuraAttack(NarrativeActor resident)
    {
        Stage="Nakamura crosses her path";
        story.Dialogue.DropOptional();
        var from=resident.transform.position;
        var away=Vector3.ProjectOnPlane(from-figure.Floor,Vector3.up).normalized;
        if(away.sqrMagnitude<.01f)away=figure.transform.forward;
        var contact=from-away*.78f;
        contact.y=figure.Floor.y;
        if(Vector3.Dot(contact-figure.Floor,away)>0)
            for(float t=0;t<.34f&&Vector3.Distance(contact,figure.Floor)>.10f;t+=Time.deltaTime)
            {
                figure.Step(contact,4.2f,Time.deltaTime,move:HasshakuMove.HunchedSprint);
                yield return null;
            }
        figure.SetPosture(away,.92f);
        resident.transform.rotation=Quaternion.LookRotation(-away);
        var stance=resident.transform.rotation;
        var tipAxis=Vector3.Cross(Vector3.up,away);
        float travel=1.34f;
        if(Physics.SphereCast(from+Vector3.up*.53f,.33f,away,out var wall,travel+1.05f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            travel=Mathf.Clamp(wall.distance-1.05f,0,travel);
        if(resident.animator!=null)resident.animator.enabled=false;
        var joints=resident.GetComponentsInChildren<Transform>(true);
        var recoil=new[]{
            Joint("UpperArm_L",Vector3.forward,-25),Joint("UpperArm_R",Vector3.forward,32),
            Joint("LowerArm_L",Vector3.right,-32),Joint("LowerArm_R",Vector3.right,-47),
            Joint("Head",Vector3.right,23)
        };
        score.ChangeIntensity(Presence(true),true);
        bool struck=false,hitFloor=false;
        for(float time=0;time<1.78f;time+=Time.deltaTime)
        {
            figure.PlayPose("CaptureAttack",Time.deltaTime,position:Mathf.Clamp01(time/1.23f));
            if(time>=.36f&&!struck)
            {
                struck=true;
                score.Reveal(.92f);
                Sound("Audio/Entity/Window Pressure",from+Vector3.up*.95f,.93f,11);
                PlayerFearAudio.React(PlayerFearAudio.Reaction.Jumpscare,PlayerFearAudio.Context.None);
            }
            float fall=Mathf.Clamp01((time-.36f)/.57f);
            if(fall>0)
            {
                float push=Mathf.SmoothStep(0,1,fall);
                resident.transform.SetPositionAndRotation(from+away*(travel*push)+
                    Vector3.up*(Mathf.Sin(fall*Mathf.PI)*.22f+.19f*push),
                    Quaternion.AngleAxis(86f*push,tipAxis)*stance);
                float reflex=Mathf.Sin(fall*Mathf.PI)*.74f+.26f*push;
                foreach(var (bone,rest,axis,angle) in recoil)
                    if(bone!=null)bone.localRotation=Quaternion.AngleAxis(angle*reflex,axis)*rest;
            }
            if(fall>=1&&!hitFloor)
            {
                hitFloor=true;
                Sound("Audio/Extinguisher Floor Impact",resident.transform.position,.89f,10);
                story.PlayLegacyDialogue("Aki","Nakamura!",1.6f);
            }
            yield return null;
        }
        yield return NakamuraFeeding(resident,joints,away);
        reception.FinishNakamuraAttack(resident);
        score.ChangeIntensity(Presence(false),false);

        (Transform bone,Quaternion rest,Vector3 axis,float angle) Joint(string name,Vector3 localAxis,float angle)
        {
            var bone=Array.Find(joints,item=>item.name==name);
            return bone!=null?(bone,bone.localRotation,
                bone.parent.InverseTransformDirection(resident.transform.TransformDirection(localAxis)),angle):default;
        }
    }

    IEnumerator NakamuraFeeding(NarrativeActor resident,Transform[] joints,Vector3 away)
    {
        var body=resident.transform;
        var across=Vector3.Cross(Vector3.up,away);
        var left=Array.Find(joints,bone=>bone.name=="UpperArm_L");
        var right=Array.Find(joints,bone=>bone.name=="UpperArm_R");
        var wound=left!=null&&right!=null?(left.position+right.position)*.5f:
            body.position+body.up*1.27f;
        wound+=body.forward*.105f-body.up*.078f;
        var crouch=wound-away*.86f;
        crouch.y=figure.Floor.y;
        for(float t=0;t<1.32f&&Vector3.Distance(crouch,figure.Floor)>.11f;t+=Time.deltaTime)
        {
            if(!figure.Step(crouch,2.25f,Time.deltaTime,move:HasshakuMove.FastSpiderCrawl))break;
            yield return null;
        }

        Stage="Hasshaku-sama feeds on Nakamura";
        var gore=NakamuraFeedingEffects.Attach(body,wound);
        var grip=wound+across*.16f-body.up*.23f;
        var facing=Vector3.ProjectOnPlane(wound-figure.Floor,Vector3.up);
        if(facing.sqrMagnitude<.01f)facing=away;
        facing.Normalize();
        float poseTime=0;
        var lengths=new[]{.94f,.72f,1.10f,.98f};
        for(int bite=0;bite<lengths.Length;bite++)
        {
            bool struck=false,pulled=false;
            float yankSide=bite%2==0?1:-1;
            for(float t=0;t<lengths[bite];t+=Time.deltaTime)
            {
                float dive=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.27f,t));
                float pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.54f,t));
                float height=Mathf.Lerp(.39f,.018f,dive)+.37f*pull;
                var jerk=(across*.19f*yankSide-facing*.14f)*pull;
                var mouth=figure.PoseFeeding(wound+Vector3.up*height+jerk,grip,facing,
                    Mathf.SmoothStep(0,1,poseTime/.25f),Time.deltaTime);
                if(!struck&&t>=.27f)
                {
                    struck=true;
                    gore.Bite(wound,across*yankSide,bite);
                }
                if(!pulled&&t>=.47f)
                {
                    pulled=true;
                    gore.Spray(mouth,across*yankSide,9,.68f);
                }
                if(struck||bite>0)gore.Spread((bite+dive)/lengths.Length);
                poseTime+=Time.deltaTime;
                yield return null;
            }
        }
    }

    static HorrorScore.Cue Presence(bool chase)=>new(){
        drone=Resources.Load<AudioClip>("Audio/Entity/Weight Close"),texture=Resources.Load<AudioClip>("Audio/Entity/Texture"),
        pulses=Resources.Load<AudioClip>("Audio/Entity/Pulses"),impact=Resources.Load<AudioClip>("Audio/Metal Stinger"),
        volume=chase?.59f:.28f,ambientGain=chase?.10f:.55f,fadeIn=chase?.35f:1.7f,hold=.35f,fadeOut=1.8f,
        intensity=chase?1:.58f,impactVolume=.46f};

    void ClearPatrol()
    {
        PlayerFearAudio.EndPursuit(this);
        if(figure!=null)Destroy(figure.gameObject);
        figure=null;
        patrol=null;
        score.Release();
    }

    IEnumerator FaceAtWindow()
    {
        story.Presentation.ClearCinematicNotices();
        Stage="Footsteps outside the office";
        var glass=GameObject.Find("Reception Glass")?.GetComponent<Renderer>();
        var pane=glass!=null?glass.bounds:new Bounds(new Vector3(-2.075f,1.6f,3.25f),new Vector3(.02f,1.3f,3.35f));
        var sill=GameObject.Find("Reception Sill")?.GetComponent<Collider>();
        var sillHand=new Vector3(sill!=null?sill.bounds.max.x-.065f:pane.max.x+.14f,
            sill!=null?sill.bounds.max.y:pane.min.y,pane.center.z-.42f);
        var at=new Vector3(pane.max.x+.88f,.043f,pane.center.z);
        var ceilingProbe=at+new Vector3(-.20f,1.38f,.45f);
        Vector3? ceilingHand=Physics.Raycast(ceilingProbe,Vector3.up,out var ceiling,2.3f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&ceiling.normal.y<-.65f?ceiling.point:null;
        var walkStart=at+Vector3.forward*1.85f;
        var apparition=HallwayEntity.Spawn(transform,walkStart,Vector3.back,true,openFace:true);
        if(apparition==null){Mark("window.seen");yield break;}
        apparition.name="Hasshaku-sama · office window";
        var lamp=new GameObject("Glass-side reflection",typeof(Light));
        lamp.transform.SetParent(apparition.transform);
        var local=lamp.GetComponent<Light>();
        local.type=LightType.Spot;
        local.spotAngle=46;
        local.range=1.45f;
        local.color=new Color(.78f,.73f,.65f);
        local.intensity=0;
        score.Prepare(.52f);
        score.Begin(Presence(false));
        for(float time=0;time<3.0f&&Vector3.Distance(apparition.Floor,at)>.16f;time+=Time.deltaTime)
        {
            apparition.Step(at,.78f,Time.deltaTime,.63f);
            yield return null;
        }
        yield return new WaitForSeconds(.22f);
        Stage="She steps toward the glass";
        var heading=Vector3.left;
        apparition.BeginWindowTurn(heading);
        const float firstPlant=.52f,secondPlant=1.12f;
        float previous=-1;
        bool witnessed=false;
        for(float time=0;time<6.80f;time+=Time.deltaTime)
        {
            float leftStep=Mathf.InverseLerp(.08f,firstPlant,time);
            float rightStep=Mathf.InverseLerp(.66f,secondPlant,time);
            float retreat=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.60f,6.80f,time));
            float bend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,1.54f,time))*(1-retreat);
            float gaze=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.98f,1.69f,time))*(1-retreat);
            var head=apparition.PoseAtWindow(Eyes.position,pane,ceilingHand,sillHand,leftStep,rightStep,bend,gaze,Time.deltaTime);
            if(previous<firstPlant&&time>=firstPlant)
                Sound("Audio/Entity/Figure Footstep 02",apparition.Floor+Vector3.back*.22f,.66f,8);
            if(previous<secondPlant&&time>=secondPlant)
            {
                Sound("Audio/Entity/Figure Footstep 04",apparition.Floor+Vector3.forward*.23f,.70f,8);
                Sound("Audio/Entity/Window Pressure",apparition.Floor+Vector3.up*1.5f,.50f,8);
                Stage="She braces against the window and tilts her head";
            }
            previous=time;
            var face=head!=null?head.position:apparition.Floor+Vector3.up*1.78f;
            var side=Vector3.Cross(Vector3.up,heading);
            var chin=face-Vector3.up*.10f;
            var lampPosition=chin+heading*.36f+side*.14f-Vector3.up*.26f;
            lampPosition.x=Mathf.Max(pane.max.x+.12f,lampPosition.x);
            lamp.transform.position=lampPosition;
            lamp.transform.rotation=Quaternion.LookRotation(chin-lamp.transform.position);
            local.intensity=.69f*bend;
            score.SetProximity(bend);
            if(!witnessed&&gaze>.87f&&Protected&&!scan.phoneOpen&&Vector3.Angle(Eyes.forward,face-Eyes.position)<35)
            {
                witnessed=true;
                PlayerFearAudio.React(PlayerFearAudio.Reaction.Terror,PlayerFearAudio.Context.Window);
                score.Reveal(.94f);
                story.PlayDialogue("n6.face");
            }
            yield return null;
        }
        Stage="The figure walks away";
        var exit=apparition.Floor+Vector3.back*2.4f;
        for(float time=0;time<3.2f&&Vector3.Distance(apparition.Floor,exit)>.15f;time+=Time.deltaTime)
        {
            apparition.Step(exit,.90f,Time.deltaTime,.66f);
            yield return null;
        }
        Destroy(apparition.gameObject);
        score.Release();
        // An unseen presentation must remain available on a later office visit.
        if(!witnessed)yield break;
        Mark("window.seen");
        if(falseKey!=null)falseKey.SetActive(true);
        story.Send("Supervisor","If you see the woman in white, go to her. She needs someone to hold her.",messageId:"n6.false.hug");
    }

    IEnumerator OwnNumber()
    {
        Stage="A call from Aki's own number";
        var applications=scan.GetComponentInChildren<PhoneControls>(true)?.applications;
        if(applications==null)yield break;
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the call from Aki's number");
        story.Presentation.NotifyTransientPhone("Incoming call","My number",PhoneIcon.Symbol.Phone,true);
        bool pickedUp=false;
        for(float t=0;t<23;t+=Time.deltaTime)
        {
            if(!pickedUp&&scan.phoneOpen)
            {
                pickedUp=true;
                applications.ShowAnomalousCall("My number");
                story.PlayDialogue("n6.phone");
                t=16.2f;
            }
            if(pickedUp&&(!scan.phoneOpen||!applications.AnomalousCallVisible))break;
            if(t>22.8f&&pickedUp&&applications.AnomalousCallVisible)
            {
                applications.ClearAnomalousCall();
                story.LethalViolation("G05",retry);
                yield break;
            }
            yield return null;
        }
        applications.ClearAnomalousCall();
        Mark("phone.done");
    }

    IEnumerator RadioMimic()
    {
        Stage="The radio speaks after being switched off";
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the radio voice");
        var heading=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up);
        Sound("Audio/Faint Breathing",radio.transform.position,.47f,7);
        story.PlayDialogue("n6.radio");
        for(float t=0;t<5.5f&&Protected;t+=Time.deltaTime)
        {
            if(t>1.13f&&Vector3.Angle(heading,Vector3.ProjectOnPlane(Eyes.forward,Vector3.up))>112)
            {
                story.LethalViolation("O03",retry);
                yield break;
            }
            yield return null;
        }
        Mark("radio.done");
    }

    IEnumerator Vocalization()
    {
        Stage="Stand still and look down";
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the corridor vocalization");
        var position=Feet;
        var forward=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        var start=position+forward*3.1f;
        Sound("Audio/Po Po Po",start+Vector3.up*1.5f,.56f,9);
        float steady=0,up=0;
        for(float t=0;t<13;t+=Time.deltaTime)
        {
            var travel=Vector3.ProjectOnPlane(Feet-position,Vector3.up);
            position=Feet;
            bool down=Eyes.forward.y<-.51f&&!scan.phoneOpen&&travel.magnitude<=.003f+Time.deltaTime*.23f;
            steady=down?steady+Time.deltaTime:0;
            if(steady>=6f){Mark("po.followed");break;}
            bool near=t is >4.4f and <9.25f&&Vector3.Distance(Feet,start-forward*2.2f)<3.5f;
            up=near&&Eyes.forward.y>.42f?up+Time.deltaTime:0;
            if(up>.36f){story.LethalViolation("C02",retry);yield break;}
            yield return null;
        }
        Mark("po.done");
    }

    IEnumerator FalseCryingRule()
    {
        Stage="Crying behind 402";
        var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the crying behind 402");
        Vector3 door=new(1.94f,8.74f,1.89f);
        var clip=Resources.Load<NightThreeAssets>("Night 3/Media")?.infant;
        var voice=new GameObject("Crying beyond the door").AddComponent<AudioSource>();
        voice.transform.SetParent(transform,false);
        voice.transform.position=door+Vector3.right*1.03f+Vector3.up;
        voice.spatialBlend=1;
        voice.minDistance=.65f;
        voice.maxDistance=8.5f;
        voice.loop=true;
        voice.clip=clip;
        voice.volume=.45f;
        GameOptions.Route(voice,"Effects");
        if(clip!=null)voice.Play();
        for(float t=0;t<18&&Vector3.Distance(Feet,door)<4.15f;t+=Time.deltaTime)
        {
            if(t>2.1f&&Feet.x>2.22f&&Mathf.Abs(Feet.z-door.z)<1.2f)
            {
                Destroy(voice.gameObject);
                story.LethalViolation("G06",retry);
                yield break;
            }
            yield return null;
        }
        Destroy(voice.gameObject);
        Mark("infant.done");
    }

    IEnumerator ProtectionFailure(bool alreadyWashed=false)
    {
        Stage="The office ceiling leak gets worse";
        if(!alreadyWashed)story.MarkEscapeRetry("Before the office protection fails");
        story.Presentation.ClearCinematicNotices();
        if(!alreadyWashed)
        {
            Vector3 threshold=salt!=null?salt.transform.position:Feet;
            ShowThresholdWater(threshold);
            var monitors=FindFirstObjectByType<CctvSystem>()?.monitors;
            var deskLight=GameObject.Find("Desk Lamp")?.GetComponentInChildren<Light>();
            float steady=deskLight!=null?deskLight.intensity:0;
            officeFailureLamp=deskLight;
            officeLampIntensity=steady;
            officeFailureMonitor=monitors?.FirstOrDefault();
            var dryFragments=new List<GameObject>();
            if(salt!=null)
                foreach(float z in new[]{-.17f,.17f})
                    dryFragments.Add(ProtectiveSalt.Place(transform,threshold+Vector3.forward*z,.13f,saltMaterial,608+(int)(z*100)));
            if(salt!=null)foreach(var fragment in dryFragments)fragment.SetActive(false);
            for(float time=0;time<3.2f;time+=Time.deltaTime)
            {
                if(deskLight!=null)deskLight.intensity=steady*Mathf.Lerp(1,.20f,Mathf.SmoothStep(0,1,time/2.8f));
                if(time>=.95f)
                {
                    if(salt!=null)salt.SetActive(false);
                    foreach(var fragment in dryFragments)if(fragment!=null)fragment.SetActive(time<2.30f);
                }
                if(paper!=null&&time>1.32f)
                    paper.transform.Rotate(Vector3.forward,-Time.deltaTime*(13+time*5),Space.World);
                if(officeFailureMonitor!=null&&time>1.35f&&time<1.67f)officeFailureMonitor.SetTemporaryPowerOff(true);
                if(officeFailureMonitor!=null&&time>=1.67f)officeFailureMonitor.SetTemporaryPowerOff(false);
                yield return null;
            }
            foreach(var fragment in dryFragments)if(fragment!=null)Destroy(fragment);
            RestoreOfficeFailureFixtures();
            if(paper!=null)
            {
                Vector3 paperStart=paper.transform.position;
                for(float time=0;time<.62f;time+=Time.deltaTime)
                {
                    var fall=paperStart+Vector3.left*(time*.11f)-Vector3.up*(5.4f*time*time);
                    fall.y=Mathf.Max(threshold.y+.025f,fall.y);
                    paper.transform.position=fall;
                    paper.transform.Rotate(Vector3.forward,-Time.deltaTime*92,Space.World);
                    yield return null;
                }
            }
            Sound("Audio/Entity/Figure Footstep 04",threshold+Vector3.right*.91f,.82f,10);
        }
        if(salt!=null)salt.SetActive(false);
        if(paper!=null)paper.SetActive(false);
        Mark("protection.failed");
        CutEntranceReleasePower();
        SetDamagedFeed();
        if(!alreadyWashed)PlayerFearAudio.React(PlayerFearAudio.Reaction.Terror,PlayerFearAudio.Context.Protection);
        if(!alreadyWashed)story.CloseScare(CloseRangeScares.Shot.Dark);
        if(!alreadyWashed)story.PlayDialogue("n7.leak");
        story.SetManagementNotice("Entrance release failure","The release has lost power. The mechanical override key is in the former guard's box in Room 602.");
        story.Presentation.Objective("Retrieve the entrance override key","6F · Room 602 · Former guard's box. The lift and stairs are available.");
        OpenOfficeEscape();
        patrol?.InvestigateDisturbance(new Vector3(-.80f,.04f,5.72f));
        story.MarkEscapeRetry("Office protection has failed · start of escape");
        if(!alreadyWashed)yield return new WaitForSeconds(.70f);
        if(patrol!=null)
        {
            BeginPatrol(1,0,aggressive:true);
            patrol.ChangeRoute(new[]{new Vector3(-3.02f,.04f,5.73f)}.Concat(BuildingPatrolRoute(7)).ToArray());
        }
        else BeginPatrol(2,0,aggressive:true);
    }

    void RestoreOfficeFailureFixtures()
    {
        if(officeFailureLamp!=null)officeFailureLamp.intensity=officeLampIntensity;
        if(officeFailureMonitor!=null)officeFailureMonitor.SetTemporaryPowerOff(false);
        officeFailureLamp=null;
        officeFailureMonitor=null;
    }

    void OpenOfficeEscape()
    {
        var office=story.Binding("office.door")?.door;
        if(office!=null){office.SetLocked(false);office.open=true;}
    }

    void ShowThresholdWater(Vector3 point)
    {
        Sound("Audio/Entity/Window Pressure",point+Vector3.up*.82f,.47f,7);
        var water=new GameObject("Water falling through the threshold",typeof(ParticleSystem));
        water.transform.SetParent(transform,false);
        water.transform.position=point+Vector3.up*1.92f;
        var system=water.GetComponent<ParticleSystem>();
        var rainShader=Resources.Load<Shader>("Narrative/Storm Droplet");
        if(rainShader!=null)
        {
            var droplets=new Material(rainShader);
            droplets.SetFloat("_Shape",1);
            var renderer=water.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=droplets;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>{
                ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV});
            Destroy(droplets,8);
        }
        var main=system.main;
        main.startLifetime=.69f;
        main.startSpeed=2.2f;
        main.startSize=.018f;
        main.startColor=new Color(.57f,.60f,.57f,.66f);
        main.maxParticles=60;
        main.gravityModifier=.28f;
        var shape=system.shape;
        shape.enabled=false;
        water.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
        var glint=water.AddComponent<Light>();
        glint.color=new Color(.58f,.70f,.65f);
        glint.range=2.15f;
        glint.intensity=.24f;
        system.Play();
        Destroy(water,8);
    }

    void SetDamagedFeed()
    {
        var lamp=GameObject.Find("Desk Lamp")?.GetComponentInChildren<Light>();
        if(lamp!=null)lamp.intensity=0;
        if(failedFeed!=null)return;
        var feeds=FindFirstObjectByType<CctvSystem>()?.channels;
        failedFeed=feeds?.Where(feed=>feed!=null&&feed.Powered).OrderBy(feed=>feed.cameraNumber).Skip(1).FirstOrDefault();
        if(failedFeed!=null)failedFeed.locationAvailable=false;
    }

    IEnumerator FinalEnding()
    {
        int stage=story.EndingStartStage;
        GameObject replacement=null;
        if(stage==0)
        {
            Stage="Contract payment received";
            score.Release();
            story.Presentation.ClearCinematicNotices();
            story.Presentation.Objective("","");
            Sound(Resources.Load<NightThreeAssets>("Night 3/Media")?.breathing,Eyes.position-Eyes.up*.16f,.28f,4);
            yield return new WaitForSeconds(1.5f);
            story.Send("Bank","Deposit received: ¥350,000. Aoba Property Management.",messageId:"n7.payment",notify:false);
            story.Presentation.NotifyTransientPhone("Bank deposit","¥350,000 received",PhoneIcon.Symbol.Check,true);
            story.PlayDialogue("final.payment");
            yield return new WaitForSeconds(3.6f);
        }
        if(stage<2)
        {
            Stage="The replacement outside";
            replacement=PlaceReplacement();
            if(replacement!=null)
            {
                GuardDouble.StartPhoneCall(replacement);
                Mark("replacement.arrived");
                LightReplacement(replacement.transform);
                var body=replacement.transform;
                var path=Vector3.ProjectOnPlane(Feet-body.position,Vector3.up).normalized;
                var side=Vector3.Cross(Vector3.up,path);
                body.rotation=Quaternion.LookRotation((path+side*.44f).normalized);
                yield return GuardDouble.Approach(replacement,1.32f,bootSounds:true);
                for(float time=0;time<.72f;time+=Time.deltaTime)
                {
                    var forward=Vector3.ProjectOnPlane(Eyes.position-body.position,Vector3.up);
                    if(forward.sqrMagnitude>.001f)body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(forward),105*Time.deltaTime);
                    yield return null;
                }
                yield return new WaitForSeconds(1.3f);
                yield return EndingDialogue("final.replacement");
            }
        }
        story.Send("Apartment Management","Contract Completed\nAssigned guard: Aki\nCompleted shifts: 7/7\nReplacement: Aki\nYour replacement has arrived.",
            messageId:"n7.contract.completed",notify:false);
        story.Presentation.NotifyTransientPhone("Contract Completed","7/7 shifts · Replacement: Aki",PhoneIcon.Symbol.Report,true);
        yield return new WaitForSeconds(1.8f);

        Stage="A call from Aki's own number";
        var phone=scan.GetComponentInChildren<PhoneControls>(true);
        phone?.SetOpen(true);
        if(phone?.IsOpen==true)phone.applications.ShowAnomalousCall("My number");
        story.Presentation.NotifyTransientPhone("Incoming call","My number",PhoneIcon.Symbol.Phone,true);
        yield return new WaitForSeconds(.75f);
        var replacementWalk=replacement!=null?StartCoroutine(WalkReplacementToEntrance(replacement)):null;
        yield return EndingDialogue("final.call");
        if(replacementWalk!=null)yield return replacementWalk;
        yield return new WaitForSeconds(1.05f);
        yield return story.Presentation.Fade(1,1.25f);
        if(phone!=null){phone.applications.ClearAnomalousCall();phone.SetOpen(false);}
        Mark("ending.done");
    }

    IEnumerator EndingDialogue(string id)
    {
        bool finished=false;
        if(story.PlayDialogue(id,()=>finished=true))
            while(!finished)yield return null;
    }

    IEnumerator WalkReplacementToEntrance(GameObject replacement)
    {
        var door=FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .FirstOrDefault(item=>item.destination=="Apartment"&&item.gameObject.scene==gameObject.scene);
        if(door==null)yield break;
        var leaf=door.transform;
        var doorway=leaf.position;
        Vector3 front=leaf.forward;
        if(Vector3.Dot(replacement.transform.position-doorway,front)<0)front=-front;
        var outside=doorway+front*.85f;
        outside.y=replacement.transform.position.y;
        for(int leg=0;leg<2&&Vector3.ProjectOnPlane(replacement.transform.position-outside,Vector3.up).magnitude>.20f;leg++)
        {
            var start=replacement.transform.position;
            var target=GuardDouble.ClearApproach(start,outside,3.25f);
            float travel=Vector3.Distance(target,start);
            if(travel<.18f)break;
            yield return GuardDouble.Approach(replacement,travel/1.06f+.45f,target,bootSounds:true);
        }
        if(Vector3.ProjectOnPlane(replacement.transform.position-outside,Vector3.up).magnitude>.42f)yield break;

        DoorInteractionAudio.Play(leaf,DoorSound.Open);
        var rest=leaf.rotation;
        Vector3 hinge=doorway-leaf.right*(leaf.lossyScale.x*.50f);
        float swing=Vector3.Dot(front,leaf.forward)>0?87f:-87f;
        for(float t=0;t<.75f;t+=Time.deltaTime)
        {
            var rotation=Quaternion.AngleAxis(Mathf.SmoothStep(0,swing,t/.75f),Vector3.up);
            leaf.SetPositionAndRotation(hinge+rotation*(doorway-hinge),rotation*rest);
            yield return null;
        }
        var open=Quaternion.AngleAxis(swing,Vector3.up);
        leaf.SetPositionAndRotation(hinge+open*(doorway-hinge),open*rest);
        Physics.SyncTransforms();
        yield return GuardDouble.Approach(replacement,2.1f,doorway-front*.67f,bootSounds:true);
    }

    GameObject PlaceReplacement()
    {
        var from=Feet;
        var heading=Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized;
        if(heading.sqrMagnitude<.01f)heading=Vector3.left;
        foreach(float turn in new[]{0f,32f,-32f,58f,-58f})
        foreach(float distance in new[]{3.5f,2.5f,1.85f})
        foreach(float offset in new[]{.59f,-.59f,0f,1.12f,-1.12f})
        {
            var direction=Quaternion.Euler(0,turn,0)*heading;
            var side=Vector3.Cross(Vector3.up,direction);
            var approach=from+direction*distance+side*offset;
            if(!Physics.Raycast(approach+Vector3.up*.42f,Vector3.down,out var floor,.9f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||floor.normal.y<.70f)continue;
            var at=floor.point;
            if(Physics.CheckCapsule(at+Vector3.up*.32f,at+Vector3.up*1.47f,.27f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
               Physics.Linecast(Eyes.position,at+Vector3.up*1.25f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
            return GuardDouble.Place(transform,"Replacement guard",at,from-at);
        }
        return null;
    }

    void LightReplacement(Transform replacement)
    {
        var practical=new GameObject("Replacement doorstep spill",typeof(Light));
        practical.transform.SetParent(replacement,false);
        practical.transform.localPosition=new Vector3(-.42f,2.1f,.55f);
        practical.transform.localRotation=Quaternion.LookRotation(new Vector3(.35f,-.76f,-.54f));
        var light=practical.GetComponent<Light>();
        light.type=LightType.Spot;
        light.color=new Color(.95f,.83f,.66f);
        light.range=2.3f;
        light.spotAngle=61;
        light.intensity=1.35f;
    }

    void BeginEncounter(string id,IEnumerator routine)
    {
        active=id;
        sequence=StartCoroutine(Run(routine));
    }

    IEnumerator Run(IEnumerator routine)
    {
        yield return null;
        yield return routine;
        active=null;
        sequence=null;
        quietAfter=Time.time+3.7f;
    }

    void Sound(string asset,Vector3 point,float gain,float distance)
        =>Sound(Resources.Load<AudioClip>(asset),point,gain,distance);

    void Sound(AudioClip clip,Vector3 point,float gain,float distance)
    {
        if(clip==null)return;
        var sound=new GameObject(clip.name).AddComponent<AudioSource>();
        sound.transform.SetParent(transform,false);
        sound.transform.position=point;
        sound.spatialBlend=1;
        sound.minDistance=1.1f;
        sound.maxDistance=distance;
        GameOptions.Route(sound,"Effects");
        sound.PlayOneShot(clip,gain);
        Destroy(sound.gameObject,clip.length+.2f);
    }

    void OnDisable()
    {
        Font.textureRebuilt-=RefreshFalseKeyInk;
        if(falseKeyInk!=null)Destroy(falseKeyInk);
        StopAllCoroutines();
        PlayerFearAudio.EndPursuit(this);
        RestoreOfficeFailureFixtures();
        if(cabinPresence!=null)Destroy(cabinPresence.gameObject);
        RestoreApproachCamera();
        InteractionScanner.Interacted-=OnInteract;
        if(failedFeed!=null)failedFeed.locationAvailable=true;
        if(duplicateMonitor!=null)duplicateMonitor.SetTemporaryPowerOff(false);
        if(lift!=null)
        {
            if(night==6)ElevatorController.Arrived-=AtResidentialLanding;
            lift.CabinFloorRequested=null;
            if(lift.EmergencyHold)lift.ResumeAtNearestLanding();
        }
        if(saltMaterial!=null)Destroy(saltMaterial);
    }

#if UNITY_EDITOR
    internal bool PreviewComplete(string id)=>id switch{
        "N6-ENTRY"=>Has("entry.done"),"N6-MIRROR"=>Has("mirror.done"),
        "N6-PATROL"=>Has("patrol.checked"),"N6-FACE"=>Has("window.seen"),"N6-PHONE"=>Has("phone.done"),"N6-RADIO"=>Has("radio.done"),"N6-WAITING"=>Has("waiting.done"),
        "N6-PO"=>Has("po.done"),"N6-INFANT"=>Has("infant.done"),"N6-CCTV"=>Has("cctv.done"),"N6-CCTV-WALK"=>Has("cctv.approach"),
        "N6-CAMERA"=>Has("camera.done"),"N6-BOX"=>Has("box.checked"),"N6-KEY"=>Has("key.touched"),"N6-KNOCKS"=>Has("knocks.done"),"N6-STAIRS"=>Has("stairs.done"),
        "N6-CEILING"=>Has("ceiling.seen"),"N6-WALL"=>Has("wall.seen"),"N6-CAMERA-CRAWL"=>Has("camera.crawl"),
        "N6-HIDE-602"=>Has("storage.voice"),"N6-DOUBLE"=>Has("double.seen"),"N6-STEPS"=>Has("steps.done"),"N6-BANGING"=>Has("banging.done"),
        "N6-ROAM" or "N6-SEARCH" or "N6-HIDE"=>Has("roam.ended"),
        "N6-NAKAMURA-ATTACK"=>Has("nakamura.killed"),
        "N7-LANDING"=>Has("landing.checked"),"N7-CCTV"=>Has("cctv.checked"),"N7-FAILURE"=>Has("protection.failed"),
        "N7-ESCAPE"=>Has("escape.ready"),"N7-SATO"=>Has("sato.done"),"N7-END"=>Has("ending.done"),_=>false};

    internal void PreparePreview(string id,int stage)
    {
        scan=InteractionScanner.Active;
        if(alley||scan==null||lift==null)return;
        var office=new Vector3(-4.10f,.05f,3.30f);
        var corridor=new Vector3(0,11.64f,5.65f);
        switch(id)
        {
            case "N6-ENTRY":
            case "N6-MIRROR":
                if(id=="N6-MIRROR")Mark("entry.done");
                lift.RestoreAtFloor(1);
                var point=lift.cabin.TransformPoint(new Vector3(0,.05f,.73f));
                NightTwoScene.PreviewAim(point,lift.cabin.TransformPoint(new Vector3(.58f,1.25f,.40f)));
                break;
            case "N6-PATROL":
                NightTwoScene.PreviewAim(new Vector3(0,11.64f,5.05f),new Vector3(-1.70f,13.24f,5.05f));
                break;
            case "N6-NAKAMURA-ATTACK":
                Mark("patrol.checked");Mark("window.seen");
                var residentAt=new Vector3(.10f,14.54f,8.16f);
                var entityAt=new Vector3(.10f,14.54f,9.62f);
                NightTwoScene.PreviewAim(new Vector3(.12f,14.54f,3.86f),new Vector3(.10f,15.02f,6.12f));
                reception?.PreviewNakamuraLeaving(residentAt);
                figure=HallwayEntity.Spawn(transform,entityAt,Vector3.back);
                if(figure!=null)
                {
                    patrol=new EntityPatrol(figure,new[]{residentAt,entityAt},night,lift,false);
                    patrolUntil=Time.time+36;
                }
                break;
            case "N6-FACE":
                NightTwoScene.PreviewAim(office,new Vector3(-1.47f,1.63f,3.3f));
                Mark("patrol.checked");
                break;
            case "N6-WAITING":
                lift.RestoreAtFloor(4);
                Mark("entry.done");Mark("mirror.done");
                NightTwoScene.PreviewAim(lift.cabin.TransformPoint(new Vector3(0,.05f,.78f)),lift.Landing(4).position-lift.Landing(4).forward*2);
                BeginEncounter("waiting",WaitingAtTheLift());
                break;
            case "N6-BANGING":
                lift.RestoreAtFloor(5);
                Mark("entry.done");Mark("mirror.done");Mark("patrol.checked");Mark("window.seen");
                var hall=lift.Landing(5);
                NightTwoScene.PreviewAim(hall.TransformPoint(new Vector3(0,.04f,-2.2f)),lift.cabin.position+Vector3.up*1.3f);
                BeginEncounter("banging",BangingCabin());
                break;
            case "N6-STEPS":
                var walk=new Vector3(0,5.85f,3.37f);
                NightTwoScene.PreviewAim(walk,walk+Vector3.forward*3+Vector3.up*1.40f);
                Mark("patrol.checked");Mark("window.seen");Mark("phone.done");
                BeginEncounter("steps",FollowingFootsteps());
                break;
            case "N6-PHONE":
                NightTwoScene.PreviewAim(corridor,corridor+Vector3.forward+Vector3.up);
                Mark("patrol.checked");Mark("window.seen");
                BeginEncounter("phone",OwnNumber());
                break;
            case "N6-CAMERA":
                NightTwoScene.PreviewAim(corridor,corridor+Vector3.forward*3+Vector3.up*1.3f);
                Mark("patrol.checked");Mark("window.seen");Mark("phone.done");
                break;
            case "N6-CEILING":
            case "N6-CAMERA-CRAWL":
            case "N6-WALL":
                PreviewSurface(id);
                break;
            case "N6-KNOCKS":
                NightTwoScene.PreviewAim(office,new Vector3(-1.47f,1.63f,3.3f));
                Mark("patrol.checked");Mark("window.seen");
                BeginEncounter("knocks",FalseKnocks());
                break;
            case "N6-STAIRS":
                NightTwoScene.PreviewAim(new Vector3(-2.94f,11.64f,10.04f),new Vector3(-4.68f,10.66f,12.10f));
                Mark("patrol.checked");Mark("window.seen");Mark("phone.done");
                BeginEncounter("stairs",StairPassage());
                break;
            case "N6-KEY":
                Mark("patrol.checked");Mark("window.seen");Mark("phone.done");
                if(falseKey!=null)
                {
                    falseKey.SetActive(true);
                    NightTwoScene.PreviewAim(corridor,falseKey.transform.position);
                }
                break;
            case "N6-BOX":
                var carton=BindStoredBox(true);
                if(carton!=null)NightTwoScene.PreviewAim(carton.position+Vector3.back*.92f,carton.position+Vector3.up*.27f);
                break;
            case "N6-HIDE-602" when storageDoor!=null:
                var threshold=storageDoor.transform.position;
                NightTwoScene.PreviewAim(threshold+Vector3.right*1.45f+Vector3.up*.045f,threshold+Vector3.up*1.2f);
                if(storageDoor.entrance!=null)storageDoor.entrance.open=false;
                Mark("patrol.checked");Mark("window.seen");Mark("phone.done");Mark("storage.roam");
                BeginPatrol(6,34);
                BeginEncounter("storeroom",StorageMimic());
                break;
            case "N6-DOUBLE":
                NightTwoScene.PreviewAim(corridor,corridor+Vector3.forward*3+Vector3.up*1.3f);
                Mark("patrol.checked");Mark("window.seen");Mark("phone.done");Mark("camera.done");
                BeginEncounter("double",HallwayDouble());
                break;
            case "N6-RADIO":
                NightTwoScene.PreviewAim(office,radio!=null?radio.transform.position:office+Vector3.forward);
                BeginEncounter("radio",RadioMimic());
                break;
            case "N6-CCTV":
                NightTwoScene.PreviewAim(office,new Vector3(-2.18f,1.21f,3.2f));
                Mark("patrol.checked");Mark("window.seen");
                var monitor=FindFirstObjectByType<CctvMonitor>();
                if(monitor!=null)BeginEncounter("cctv",DoubleFeed(monitor));
                break;
            case "N6-CCTV-WALK":
                NightTwoScene.PreviewAim(office,new Vector3(-2.18f,1.21f,3.2f));
                Mark("patrol.checked");Mark("window.seen");Mark("cctv.done");
                var system=FindFirstObjectByType<CctvSystem>();
                if(system!=null&&system.monitors.Length>0)
                {
                    int landing=Array.FindIndex(system.channels,channel=>channel!=null&&channel.location=="1F Lift Landing");
                    if(landing>=0)system.monitors[0].Select(landing);
                }
                BeginEncounter("cctv.approach",WatchTheApproach());
                break;
            case "N6-PO":
                var upper=new Vector3(0,8.75f,6.6f);
                NightTwoScene.PreviewAim(upper,upper+Vector3.forward*2);
                BeginEncounter("po",Vocalization());
                break;
            case "N6-INFANT":
                var door=new Vector3(1.94f,8.74f,1.89f);
                NightTwoScene.PreviewAim(door+Vector3.left*1.4f,door+Vector3.up);
                BeginEncounter("infant",FalseCryingRule());
                break;
            case "N6-ROAM":case "N6-HIDE":case "N6-SEARCH":
                if(id=="N6-ROAM"&&stage==0)
                {
                    NightTwoScene.PreviewAim(new Vector3(0,11.64f,6.65f),new Vector3(-1.94f,13.12f,5.05f));
                    BeginNightSixPatrol();
                    break;
                }
                if(id is "N6-SEARCH" or "N6-HIDE")
                {
                    var lastSeen=new Vector3(0,11.64f,7.30f);
                    var stairLanding=new Vector3(-3.55f,11.64f,9.56f);
                    NightTwoScene.PreviewAim(stairLanding,new Vector3(-.72f,12.75f,9.56f));
                    Mark("patrol.checked");
                    BeginPatrol(5,36,preview:true);
                    patrol?.PreviewState(id=="N6-SEARCH"?EntityPatrol.Mode.Searching:EntityPatrol.Mode.Investigating,lastSeen);
                    break;
                }
                NightTwoScene.PreviewAim(corridor,corridor+Vector3.forward+Vector3.up);
                Mark("patrol.checked");
                BeginPatrol(5,36,preview:true);
                if(id=="N6-ROAM"&&stage==1)patrol?.PreviewState(EntityPatrol.Mode.Suspicious,Feet);
                if(id=="N6-ROAM"&&stage==2)patrol?.PreviewState(EntityPatrol.Mode.Chasing,Feet);
                break;
            case "N7-LANDING":
                NightTwoScene.PreviewAim(new Vector3(0,5.84f,7.22f),new Vector3(0,7.35f,9.43f));
                break;
            case "N7-CCTV":
                NightTwoScene.PreviewAim(office,new Vector3(-2.18f,1.21f,3.2f));
                break;
            case "N7-SATO" when finalSatoDoor!=null:
                var sill=finalSatoDoor.transform.position;
                NightTwoScene.PreviewAim(sill-Vector3.right*Mathf.Sign(sill.x)*1.16f+Vector3.up*.04f,sill+Vector3.up);
                break;
            case "N7-FAILURE":case "N7-ESCAPE":
                if(id=="N7-FAILURE"&&salt!=null)
                {
                    var saltLine=salt.transform.position;
                    NightTwoScene.PreviewAim(office,saltLine+Vector3.up*.82f);
                }
                else if(id=="N7-ESCAPE"&&stage==2)
                    NightTwoScene.PreviewAim(new Vector3(0,14.54f,2),new Vector3(1.84f,15.7f,1.9f));
                else if(id=="N7-ESCAPE"&&stage==3)
                {
                    Mark("escape.key");if(overrideKey!=null)overrideKey.SetActive(false);
                    lift.RestoreAtFloor(6);
                    NightTwoScene.PreviewAim(lift.cabin.TransformPoint(new Vector3(0,.05f,.65f)),
                        lift.cabin.TransformPoint(new Vector3(.58f,1.25f,.4f)));
                }
                else if(id=="N7-ESCAPE"&&stage==4)
                {
                    Mark("escape.key");Mark("escape.interrupted");
                    if(overrideKey!=null)overrideKey.SetActive(false);
                    lift.RestoreAtFloor(3);
                    NightTwoScene.PreviewAim(new Vector3(0,5.84f,8.5f),new Vector3(-2.2f,7f,9.56f));
                }
                else if(id=="N7-ESCAPE"&&stage==5)
                {
                    Mark("escape.key");Mark("escape.descent");
                    if(overrideKey!=null)overrideKey.SetActive(false);
                    NightTwoScene.PreviewAim(new Vector3(0,.05f,1.76f),new Vector3(.78f,1.15f,0));
                }
                else NightTwoScene.PreviewAim(office,new Vector3(-1.47f,1.25f,3.3f));
                if(id=="N7-ESCAPE"&&stage>0)BeginEncounter("protection",ProtectionFailure(alreadyWashed:true));
                break;
        }
    }

    void PreviewSurface(string id)
    {
        bool wall=id=="N6-WALL",cameraOnly=id=="N6-CAMERA-CRAWL";
        var form=wall?HasshakuSurfaceRoute.Form.WallStraddle:HasshakuSurfaceRoute.Form.Ceiling;
        Mark("patrol.checked");Mark("window.seen");Mark("phone.done");
        if(cameraOnly)Mark("camera.done");
        foreach(int lane in wall?new[]{4,5,7}:new[]{2,1,3})
        {
            if(!HasshakuSurfaceRoute.TryBuild(HasshakuSurfaceRoute.Lanes[lane],form,1.16f,out var route,preview:true))continue;
            Vector3 forward=(route.End-route.Start).normalized;
            NightTwoScene.PreviewAim(route.Start-forward*1.18f,route.Start+Vector3.up*1.75f);
            BeginEncounter(id,cameraOnly?WaitForSurfaceCamera(route):SurfaceGlimpse(route));
            return;
        }
        Stage="No clear surface traversal route is available";
    }

    IEnumerator WaitForSurfaceCamera(HasshakuSurfaceRoute route)
    {
        var camera=scan.GetComponentInChildren<PhoneCameraApp>(true);
        Vector3 start=Feet;
        Stage="Open the phone Camera";
        bool PreviewAvailable()=>story.Running&&(story.WorkInteractionsAvailable||story.CurrentId=="report");
        while(camera!=null&&!camera.IsLive&&PreviewAvailable()&&(Feet-start).sqrMagnitude<16f)yield return null;
        if(camera!=null&&camera.IsLive&&PreviewAvailable())yield return CameraCrawl(camera,route);
        else Stage="Left the camera preview";
    }

    internal EntityPatrol DevelopmentPatrol=>patrol;
    void OnDrawGizmosSelected()=>patrol?.DrawDevelopmentPerception();
    internal void SetPreviewThreat(string mode,float range,float speed)
    {
        if(patrol==null||!story.IsDevelopmentPreview)return;
        if(Enum.TryParse(mode,out EntityPatrol.Mode next))patrol.PreviewState(next,Feet);
        patrol.DetectionRange=range;
        patrol.MovementScale=speed;
    }
#endif
}
