using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using System.IO;
using UnityEditor.SceneManagement;

// Editor-only acceptance driver. Positions the player between locations; it does not emit completion signals.
public static partial class NightOnePlaytest
{
    static readonly Stack<IEnumerator> routines=new Stack<IEnumerator>();
    static double waitUntil;
    public static string Result {get;private set;}="Not run";
    static bool oldBackground;
    static readonly List<string> passed=new List<string>();
    const string BatchKey="Elevator.NightOneAcceptanceBatch";
    static readonly Vector3 ReceptionIntercomApproach = new Vector3(-3.08f,.05f,5.10f);

    public static void StartBatch()
    {
        if(!Application.isBatchMode || string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY")))
            throw new InvalidOperationException("Use batch mode and an isolated ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY.");
        if(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_AUDIT")=="full"&&
            !int.TryParse(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START"),out _)&&
            !GameProgress.NewGame())
            throw new IOException("Could not start New Game in the isolated chapter test save.");
        if(int.TryParse(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START"),out int chapter)&&
            chapter>=2&&chapter<=7&&!GameProgress.TryRead(out _))
        {
            if(!GameProgress.NewGame())throw new IOException("Could not create the isolated chapter test save.");
            for(int completed=1;completed<chapter;completed++)
                if(!GameProgress.Finish(completed,Array.Empty<string>()))
                    throw new IOException("Could not seed isolated Night "+chapter+" chapter access.");
        }
        SessionState.SetBool(BatchKey,true);
        EditorSceneManager.OpenScene(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ELEVATOR_PRESENTATION_TEST"))?
            GamePresentationSetup.MenuPath:Environment.GetEnvironmentVariable("ELEVATOR_DESK_ONLY")=="1"||
                (Environment.GetEnvironmentVariable("ELEVATOR_OFFICE_CLOSEOUT_ONLY") is "1" or "reception")?
                "Assets/Scenes/Apartment.unity":"Assets/Scenes/Alley.unity");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void RegisterBatch()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(BatchKey,false))
                EditorApplication.delayCall+=Start;
        };
    }
    [MenuItem("Horror Game/Narrative/Run Night 1 Acceptance Test")]
    public static void Start()
    {
        string presentation=Environment.GetEnvironmentVariable("ELEVATOR_PRESENTATION_TEST");
        StartRoutine(Environment.GetEnvironmentVariable("ELEVATOR_REPAIR_TEST") switch
        {
            "records"=>RunRecordChecks(),
            "electrical"=>RunRoom402Checks(),
            "residents"=>RunResidentConversationChecks(),
            "yuri-return"=>RunYuriReturnChecks(),
            "night4-stability"=>RunNightFourStabilityChecks(),
            "night4-routes"=>RunNightFourRepairRoutes(),
            "night4-power"=>RunNightFourPowerChecks(),
            "room404"=>RunRoom404Checks(),
            "night2-tube"=>RunNightTwoTubeCheck(),
            "night3-cctv"=>RunNightThreeCctvAfterRecord(),
            "late-production"=>RunLateProduction(),
            _=>Environment.GetEnvironmentVariable("ELEVATOR_ROOM_TASKS_TEST")=="1"?RunRoomTaskChecks():
            Environment.GetEnvironmentVariable("ELEVATOR_NIGHT4_WELFARE_TEST")=="1"?RunWelfareChecks():
            Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START")=="4"?RunNightFourOnly():
            Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START")=="3"?RunNightThreeOnly():
            Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START")=="2"?RunNightTwoOnly():
            !string.IsNullOrEmpty(presentation)?RunPresentation(presentation):
            (Environment.GetEnvironmentVariable("ELEVATOR_OFFICE_CLOSEOUT_ONLY") is "1" or "reception")?RunOfficeCloseoutOnly():
            Environment.GetEnvironmentVariable("ELEVATOR_DESK_ONLY")=="1"?RunDeskOnly():Run()
        });
    }
    static void StartRoutine(IEnumerator routine)
    {
        if(!Application.isPlaying){Result="Enter Play Mode first.";return;}
        EditorApplication.isPaused=false;
        routines.Clear();
        passed.Clear();
        routines.Push(routine);
        waitUntil=0;Result="Running";oldBackground=Application.runInBackground;Application.runInBackground=true;EditorApplication.update-=Update;EditorApplication.update+=Update;
    }
    static void Update()
    {
        EditorApplication.QueuePlayerLoopUpdate();if(EditorApplication.timeSinceStartup<waitUntil)return;
        try{if(routines.Count==0){Finish("PASS: "+string.Join("; ",passed));return;}var routine=routines.Peek();if(!routine.MoveNext()){routines.Pop();return;}var nested=routine.Current as IEnumerator;if(nested!=null)routines.Push(nested);else if(routine.Current is float)waitUntil=EditorApplication.timeSinceStartup+(float)routine.Current;}
        catch(Exception error){Finish("FAIL: "+error+Environment.NewLine+"Passed: "+string.Join("; ",passed));Debug.LogError(Result);}
    }
    static void Finish(string result)
    {
        Result=result;
        EditorApplication.update-=Update;
        Application.runInBackground=oldBackground;
        if(!Application.isBatchMode&&result.StartsWith("PASS:"))Debug.Log(result);
        if(Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY")==null)return;
        string directory=Path.GetDirectoryName(StoryDirector.CheckpointPath);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"Night1Acceptance.txt"),result);
        if(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START")!=null||
            Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_AUDIT")!=null)
            File.WriteAllText(Path.Combine(directory,"ChapterProgression.txt"),
                result+Environment.NewLine+"Reached: "+string.Join("; ",passed));
        if(SessionState.GetBool(BatchKey,false))
        {
            SessionState.EraseBool(BatchKey);
            EditorApplication.delayCall+=()=>EditorApplication.Exit(result.StartsWith("PASS:")?0:1);
        }
    }
    static StoryDirector Director=>StoryDirector.Active;
    static PhoneControls Phone=>UnityEngine.Object.FindFirstObjectByType<PhoneControls>();
    static void Check(bool condition,string description){if(!condition)throw new Exception(description+" (step "+(Director?.CurrentId??"menu")+")");passed.Add(description);}
    static IEnumerator WaitStep(string id,float timeout=15)
    {double end=EditorApplication.timeSinceStartup+timeout;while(Director==null||Director.CurrentId!=id){if(EditorApplication.timeSinceStartup>end)throw new Exception("Expected "+id+", got "+(Director==null?"no director":Director.CurrentId)+"; "+Director?.ShiftCloseoutBlocker());yield return null;}}
    static IEnumerator Until(Func<bool> condition,string description,float timeout=15)
    {
        double end=EditorApplication.timeSinceStartup+timeout;
        while(!condition())
        {
            if(EditorApplication.timeSinceStartup>end)throw new Exception(description+" timed out");
            yield return null;
        }
    }
    static PhoneManagementData.TaskStatus Status(string id)=>Phone.GetComponentInChildren<PhoneManagement>(true).GetTaskStatus(id);
    static void CheckLegacyWorkMigration()
    {
        var resolve=typeof(StoryDirector).GetMethod("ResolveCheckpointStep",
            System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        var partial=new NightState{version=2,stepId="patrol2",stepSignals=new List<string>{"condition.0","condition.1"}};
        Check((bool)resolve.Invoke(null,new object[]{partial,Director.definition})&&partial.stepId=="work"&&
            StoryDirector.Value(partial.tasks,"cctv","")=="Completed"&&StoryDirector.Value(partial.tasks,"door.203","")=="Completed"&&
            StoryDirector.Value(partial.tasks,"light.2","Pending")=="Pending","Legacy patrol checkpoints keep the checks already performed");
        var departure=new NightState{version=2,stepId="slam"};
        Check((bool)resolve.Invoke(null,new object[]{departure,Director.definition})&&
            StoryDirector.Value(departure.tasks,"light.4","")=="Reported"&&departure.pendingWorkEncounters.Contains("fourth-floor-slam"),
            "Legacy departure checkpoints preserve the 4F inspection and resume the unfinished slam");
    }
    static IEnumerator ReloadWorkCheckpoint()
    {
        var before=Director.state;
        Check(Director.LoadCheckpoint(),"A saved work checkpoint can be loaded");
        yield return Until(()=>Director.state!=before&&!GameTransitions.Busy&&InteractionScanner.Active!=null&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isLoaded,"Reload work checkpoint",60);
        yield return .35f;
        Check(Director.CurrentId=="work","The checkpoint resumes the open work phase");
    }

    static IEnumerator CameraWork(bool reload)
    {
        var cameraPower=UnityEngine.Object.FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None)
            .First(s=>s.circuit!=null&&s.circuit.id=="CCTV Cameras"&&s.transform.position.y>0);
        var panel=new Vector3(-4.4f,.05f,7.1f);
        Use(cameraPower,panel);
        Use(cameraPower,panel);
        Check(Status("cctv")==PhoneManagementData.TaskStatus.Pending,"A power cycle before checking the monitors does not complete CCTV work");
        var monitor=UnityEngine.Object.FindFirstObjectByType<CctvSystem>().monitors[0];
        Use(monitor,new Vector3(-4.15f,.05f,3.7f));
        yield return .7f;
        Check(Status("cctv")==PhoneManagementData.TaskStatus.InProgress&&
            !Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,"Checking the monitor starts the job before the delayed fault");
        yield return Until(()=>Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,"Delayed camera fault");
        Use(cameraPower,panel);
        Check(Status("cctv")==PhoneManagementData.TaskStatus.InProgress,"Switching off is partial CCTV progress");
        if(reload&&Environment.GetEnvironmentVariable("ELEVATOR_TASK_AUDIT_ONLY")!="1")
        {
            yield return ReloadWorkCheckpoint();
            cameraPower=UnityEngine.Object.FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None)
                .First(s=>s.circuit!=null&&s.circuit.id=="CCTV Cameras"&&s.transform.position.y>0);
            Check(Status("cctv")==PhoneManagementData.TaskStatus.InProgress&&!BuildingPower.IsPowered(cameraPower.circuit)&&
                Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,"Reload restores the tripped feed, breaker and partial CCTV work");
        }
        Use(cameraPower,panel);
        Check(Status("cctv")==PhoneManagementData.TaskStatus.Completed&&!Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,
            "Restoring camera power resolves the original CCTV fault");
    }

    static IEnumerator SecondFloorWork(bool lightFirst)
    {
        yield return Ride(2);
        var door=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).Single(i=>i.signal=="inspect.door.203");
        var light=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).Single(i=>i.signal=="inspect.light.2");
        Check(door.GetComponentsInChildren<TextMesh>(true).Any(label=>label.text.Trim()=="203"),"The actual Room 203 door receives the lock check");
        if(lightFirst)
        {
            Use(light,new Vector3(0,2.94f,5.5f));
            Check(Status("light.2")==PhoneManagementData.TaskStatus.Completed&&Status("door.203")==PhoneManagementData.TaskStatus.Pending,
                "The 2F light can be checked before Room 203");
            Use(door,door.transform.position+new Vector3(.99f,.04f,0));
        }
        else
        {
            Use(door,door.transform.position+new Vector3(.99f,.04f,0));
            Check(Status("door.203")==PhoneManagementData.TaskStatus.Completed&&Status("light.2")==PhoneManagementData.TaskStatus.Pending,
                "Room 203 can be checked before the 2F light");
            Use(light,new Vector3(0,2.94f,5.5f));
        }
        Check(StoryDirector.Value(Director.state.requests,"N1-203","")=="Checked"&&
            StoryDirector.Value(Director.state.requests,"N1-LIGHT-2","")=="Checked","Both 2F checks update their daytime maintenance records");
    }

    static IEnumerator FourthFloorWork(bool reload)
    {
        yield return Ride(4);
        Position(new Vector3(2.2f,8.74f,10.8f));
        var slam=Director.Binding("door.slam").sound;
        Check(!slam.isPlaying&&Director.state.pendingWorkEncounters.Count==0,"The 4F exit cannot trigger the slam before inspecting the light");
        Position(new Vector3(0,8.74f,7.6f));
        var fault=UnityEngine.Object.FindFirstObjectByType<NarrativeLightFault>();
        fault.Tick(.01f,InteractionScanner.Active.eyes.transform.position);
        Check(fault.Active&&Status("light.4")==PhoneManagementData.TaskStatus.Pending,"Approaching the 4F fixture does not count as inspection");
        var light=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).Single(i=>i.signal=="inspect.light.4");
        var scanner=InteractionScanner.Active;
        Position(new Vector3(0,8.74f,5.5f));
        var eye=scanner.eyes.transform;
        var levelView=new Ray(eye.position,Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized);
        fault.Tick(.01f,eye.position);
        Check(scanner.Probe(levelView)!=light&&fault.NearbyInspection(scanner)==light,
            "The player can target the 4F fixture while looking straight down the hall");
        Check(Application.isBatchMode?scanner.TryInteractInBatchTest(levelView):scanner.TryInteract(levelView),
            "Using the physical fixture performs the inspection");
        Check(Status("light.4")==PhoneManagementData.TaskStatus.Reported&&
            StoryDirector.Value(Director.state.requests,"N1-LIGHT","")=="Inspected"&&fault.Active,
            "Recording a fault completes the 4F assignment without repairing the tube");
        yield return .6f;
        Check(!slam.isPlaying&&Director.state.pendingWorkEncounters.Count==0,"No slam plays beside the inspected fixture");
        if(reload&&Environment.GetEnvironmentVariable("ELEVATOR_TASK_AUDIT_ONLY")!="1")
        {
            yield return ReloadWorkCheckpoint();
            slam=Director.Binding("door.slam").sound;
            Check(Status("light.4")==PhoneManagementData.TaskStatus.Reported,
                "The completed 4F inspection stays reported after reloading");
        }
        var exits=UnityEngine.Object.FindObjectsByType<NarrativeSignalZone>(FindObjectsSortMode.None)
            .Where(zone=>zone.signal=="floor.4.leave").ToArray();
        Check(exits.Length==2,"Both 4F exits can trigger the scripted slam");
        var departure=reload?new Vector3(-1.7f,8.74f,9.56f):new Vector3(2.2f,8.74f,10.8f);
        Position(departure);
        Phone.SetOpen(true);
        yield return .6f;
        Check(!slam.isPlaying&&Director.state.pendingWorkEncounters.Contains("fourth-floor-slam"),
            "An open phone defers the latched door slam");
        Phone.SetOpen(false);
        yield return Until(()=>slam.isPlaying,"Spatial door slam after closing the phone");
        yield return WaitSubtitle("Oh shit!");
        yield return WaitSubtitle("Is someone there?");
        yield return WaitSubtitle("going back downstairs");
        yield return Until(()=>Director.state.completedWorkEncounters.Contains("fourth-floor-slam"),"Finish the 4F encounter");
        Position(departure);
        yield return .2f;
        Check(!slam.isPlaying&&Director.state.completedWorkEncounters.Count(id=>id=="fourth-floor-slam")==1,
            "Crossing the 4F departure area again does not repeat the slam");
    }
    static IEnumerator WaitSubtitle(string fragment,float timeout=12)
    {
        double end=EditorApplication.timeSinceStartup+timeout;
        while(!Director.Presentation.subtitle.text.Contains(fragment))
        {
            if(EditorApplication.timeSinceStartup>end)
                throw new Exception("Expected subtitle "+fragment+", got "+Director.Presentation.subtitle.text);
            yield return null;
        }
    }
    static IEnumerator WaitPhonePreview(string body)
    {
        string prefix=body.Substring(0,Math.Min(22,body.Length));
        double until=EditorApplication.timeSinceStartup+12;
        while(true)
        {
            var card=GameObject.Find("Incoming Message");
            if(card!=null&&card.transform.Find("Preview").GetComponent<TMPro.TMP_Text>().text.StartsWith(prefix))
            {
                Check(card.transform.Find("Title").GetComponent<TMPro.TMP_Text>().text=="New message",
                    "Message appears in order with the generic title: "+prefix);
                yield break;
            }
            if(EditorApplication.timeSinceStartup>=until)throw new Exception("Missing message card: "+prefix);
            yield return null;
        }
    }
    static void CheckRenderedPreview(RenderTexture target,string item)
    {
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
        var before=RenderTexture.active;
        var sample=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
        try
        {
            RenderTexture.active=target;
            sample.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            var pixels=sample.GetPixels32();
            int visible=0,lit=0;
            foreach(var pixel in pixels)
            {
                if(pixel.a<32)continue;
                visible++;
                if(Mathf.Max(pixel.r,Mathf.Max(pixel.g,pixel.b))>=24)lit++;
            }
            Check(visible>pixels.Length*.006f&&lit>visible*.4f,item+" renders and is lit");
            for(int i=0;i<target.width;i++)
                if(pixels[i].a>32||pixels[(target.height-1)*target.width+i].a>32)
                    throw new Exception(item+" touches a vertical preview border");
            for(int i=0;i<target.height;i++)
                if(pixels[i*target.width].a>32||pixels[(i+1)*target.width-1].a>32)
                    throw new Exception(item+" touches a horizontal preview border");
        }
        finally{RenderTexture.active=before;UnityEngine.Object.Destroy(sample);}
    }
    static IEnumerator InspectProp(Transform source,string title,Action open)
    {
        var original=source.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!r.forceRenderingOff).ToArray();
        Check(original.Length>0&&original.All(r=>!r.isPartOfStaticBatch),title+" keeps its source meshes separate");
        open();
        yield return .25f;
        var inspection=Director.Presentation.Inspection;
        var cameraObject=GameObject.Find("Inspection Camera");
        Check(inspection.IsOpen&&cameraObject!=null&&!Director.Presentation.objectiveGroup.gameObject.activeSelf,
            title+" opens its 3D preview and hides the objective HUD");
        Check(original.Any(r=>r.forceRenderingOff),title+" hides the original renderers");
        var pivot=GameObject.Find("Turntable").transform;
        var camera=cameraObject.GetComponent<Camera>();
        var meshes=pivot.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh).ToArray();
        Check(meshes.Length>0&&meshes.All(m=>m!=null)&&
            source.GetComponentsInChildren<MeshFilter>().Any(f=>meshes.Contains(f.sharedMesh)),
            title+" uses the original model");
        CheckRenderedPreview(camera.targetTexture,title+" front");
        var drag=GameObject.Find("3D Object Preview").GetComponent<InspectionDragSurface>();
        var mouse=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) {
            button=UnityEngine.EventSystems.PointerEventData.InputButton.Left,
            delta=new Vector2(178*Mathf.Max(.4f,drag.GetComponentInParent<Canvas>().scaleFactor)/.55f,0)
        };
        var start=pivot.localRotation;
        drag.OnDrag(mouse);
        double timeout=EditorApplication.timeSinceStartup+3;
        while(Quaternion.Angle(start,pivot.localRotation)<=170&&EditorApplication.timeSinceStartup<timeout)
            yield return null;
        yield return .15f;
        Check(Quaternion.Angle(start,pivot.localRotation)>170,title+" turns to its reverse");
        CheckRenderedPreview(camera.targetTexture,title+" reverse");
        drag.OnDrag(mouse);
        timeout=EditorApplication.timeSinceStartup+3;
        while(Quaternion.Angle(start,pivot.localRotation)>=10&&EditorApplication.timeSinceStartup<timeout)
            yield return null;
        Check(Quaternion.Angle(start,pivot.localRotation)<10,title+" completes a full turn");
        Director.Presentation.Close();
        Check(original.All(r=>!r.forceRenderingOff)&&Director.Presentation.objectiveGroup.gameObject.activeSelf,
            title+" restores the model and objective HUD");
    }
    static void Position(Vector3 at)
    {
        if(Phone!=null)Phone.SetOpen(false);StoryDirector.Warp(at,Vector3.zero,Vector3.zero);Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;Physics.SyncTransforms();var player=InteractionScanner.Active.transform;foreach(var zone in UnityEngine.Object.FindObjectsByType<NarrativeSignalZone>(FindObjectsSortMode.None))zone.Check(player);
    }
    static void Use(MonoBehaviour target,Vector3 at)
    {
        Position(at);
        UseFromHere(target);
    }
    static void UseFromHere(MonoBehaviour target)
    {
        var scan=InteractionScanner.Active;var colliders=target.GetComponentsInChildren<Collider>(true).Where(c=>c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger).ToArray();if(colliders.Length==0)throw new Exception("No physical collider for "+target.name);
        foreach(var collider in colliders)foreach(var offset in new[]{Vector3.zero,Vector3.up*.35f,Vector3.down*.35f,Vector3.right*.35f,Vector3.left*.35f})
        {
            var point=collider.bounds.center+Vector3.Scale(collider.bounds.extents,offset);var ray=new Ray(scan.eyes.transform.position,(point-scan.eyes.transform.position).normalized);
            if(!ReferenceEquals(scan.Probe(ray),target))continue;
            scan.eyes.transform.rotation=Quaternion.LookRotation(ray.direction);
            scan.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
            if(Application.isBatchMode?scan.TryInteractInBatchTest(ray):scan.TryInteract(ray))return;
            throw new Exception("Target found but interaction input is gated: "+target.name+
                " (camera="+(scan.eyes==Camera.main)+", menu="+scan.menuOpen+", cutscene="+scan.cutscenePlaying+
                ", document="+scan.documentOpen+", phone="+scan.phoneOpen+")");
        }
        throw new Exception("Occluded/out of range: "+target.GetType().Name+" "+target.name+" from "+scan.transform.position);
    }

    static IEnumerator DeskDutyWork()
    {
        var duty=UnityEngine.Object.FindFirstObjectByType<OfficeDeskDuty>();
        var radio=UnityEngine.Object.FindFirstObjectByType<OfficeRadio>();
        var controls=radio.GetComponentsInChildren<RadioControl>();
        var desk=new Vector3(-4.08f,.05f,2.99f);
        var seat=Director.Binding("security.chair").chair;
        Use(seat,new Vector3(-4.8f,.05f,4.3f));
        UseFromHere(controls.Single(input=>input.control==RadioControl.Action.Power));
        Check(seat.IsOccupied&&radio.IsOn&&radio.speaker.isPlaying,
            "The physical radio is usable from the chair");
        yield return InspectProp(duty.register.transform,"Visitor register",()=>UseFromHere(duty.register));
        var ink=duty.register.GetComponent<DeskPageInk>();
        var properties=new MaterialPropertyBlock();
        ink.paper[0].GetPropertyBlock(properties);
        var page=properties.GetTexture("_BaseMap") as RenderTexture;
        Check(page!=null&&page.IsCreated()&&ink.lettering.All(line=>!line.GetComponent<Renderer>().enabled),
            "The physical paper receives an ink texture and world-space lettering is disabled");
        Check(radio.speaker.transform.position.x<seat.eyePosition.position.x-1,
            "Radio audio originates from the shelf behind the seated guard");
        string images=Path.GetDirectoryName(StoryDirector.CheckpointPath);
        if(Application.isBatchMode)
        {
            AimDesk(new Vector3(-3.12f,.87f,3.37f));
            yield return .45f;
            ScreenCapture.CaptureScreenshot(Path.Combine(images,"Office seated.png"));
            yield return .3f;
        }
        seat.Stand();
        if(Application.isBatchMode)
        {
            Position(new Vector3(-4.80f,.03f,3.03f));
            AimDesk(new Vector3(-3.02f,.87f,3.43f));
            yield return .40f;
            ScreenCapture.CaptureScreenshot(Path.Combine(images,"Office standing.png"));
            yield return .30f;
            Position(new Vector3(.35f,.03f,10.12f));
            AimDesk(new Vector3(3.17f,1.28f,10.80f));
            var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
            lift.CloseDoors();
            yield return Until(()=>lift.DoorAmount<.05f,"The aged elevator doors close for the hallway view");
            yield return .28f;
            ScreenCapture.CaptureScreenshot(Path.Combine(images,"Hallway elevator.png"));
            yield return .30f;
            lift.OpenDoors();
        }
        foreach(var action in new[]{RadioControl.Action.Tune,RadioControl.Action.Tune,RadioControl.Action.Volume})
            Use(controls.Single(input=>input.control==action),new Vector3(-4.1f,.05f,4.15f));
        Check(radio.Channel==2&&radio.Volume==3&&radio.speaker.spatialBlend==1&&radio.speaker.maxDistance<9,
            "Radio tuning and volume change its physical spatial speaker");

        var reception=UnityEngine.Object.FindObjectsByType<ReceptionControl>(FindObjectsSortMode.None);
        var window=reception.Single(item=>!item.visitorSide);
        var bell=reception.Single(item=>item.visitorSide);
        var windowApproach=ReceptionIntercomApproach;
        Use(bell,new Vector3(-1.27f,.05f,3.74f));
        Check(duty.bell.isPlaying,"The physical bell on the lobby sill rings");
        Position(windowApproach);
        Check(duty.Arrive(duty.demoResident)&&duty.bell.isPlaying,"Arrival while in the office rings the bell");
        Use(window,windowApproach);
        Check(duty.Waiting==null&&Director.state.officeDesk.signedIn.Count==0,"A resident complaint creates no register row");

        yield return Ride(2);
        int untouched=Director.state.workChecks.Count;
        Check(duty.Arrive(duty.demoDelivery)&&Director.state.officeDesk.signedIn.Count==0,
            "A delivery waits while the player is upstairs");
        yield return Until(()=>GameObject.Find("Incoming Message")?.transform.Find("Title")
            .GetComponent<TMPro.TMP_Text>().text=="Visitor waiting","Reception notification",10);
        Check(radio.IsOn&&radio.Channel==2&&radio.Volume==3,"Radio state stays set while the player is on another floor");
        yield return Ride(1);
        Use(window,windowApproach);
        Check(duty.CanSignIn&&Director.state.officeDesk.signedIn.Count==0,"Answering a visitor leaves confirmation to the physical register");
        Use(duty.register,desk);
        var saved=Director.state.officeDesk.signedIn.Single();
        Check(saved.arrivalTime=="22:43"&&!saved.left&&duty.register.pen.isPlaying,"Confirming the delivery plays pen audio and records the authored arrival");
        yield return Until(()=>duty.register.liveRows[0].timeIn.text=="22:43"&&duty.register.liveRows[0].visitor.text=="N. Tanaka",
            "Ink appears on the actual register page");
        if(Application.isBatchMode)
        {
            yield return .3f;
            ScreenCapture.CaptureScreenshot(Path.Combine(images,"Register with fresh ink.png"));
            yield return .3f;
        }
        Check(duty.OfferSignOut(saved.id),"The returning visitor can sign out at the register");
        Use(duty.register,desk);
        yield return Until(()=>duty.register.liveRows[0].timeOut.text=="22:51","Departure ink");
        Check(saved.left&&Director.state.officeDesk.signedIn.Count==1&&Director.state.workChecks.Count==untouched,
            "Departure updates the original row and leaves ordinary work progress alone");
        Use(duty.register,desk);
        var registerText=GameObject.Find("Object Inspection").transform.Find("Description Scroll/Viewport/Description")
            .GetComponent<TMPro.TMP_Text>().text;
        Check(registerText.Contains("N. Tanaka")&&registerText.Contains("Room 404")&&registerText.Contains("Out 22:51"),
            "Checking the register shows the current visitor entry and sign-out time");
        Director.Presentation.Close();
        Check(!duty.Arrive(duty.demoDelivery),"The same named visit cannot be logged twice");

        yield return ReloadWorkCheckpoint();
        duty=UnityEngine.Object.FindFirstObjectByType<OfficeDeskDuty>();
        radio=UnityEngine.Object.FindFirstObjectByType<OfficeRadio>();
        Check(duty.register.liveRows[0].timeOut.text=="22:51"&&radio.IsOn&&radio.Channel==2&&radio.Volume==3,
            "Register ink and radio controls restore from the shift checkpoint");
        var power=radio.GetComponentsInChildren<RadioControl>().Single(input=>input.control==RadioControl.Action.Power);
        Use(power,new Vector3(-4.1f,.05f,4.15f));
        Check(!radio.IsOn&&!radio.speaker.isPlaying,"Turning off the radio stops the physical speaker");
    }
    static void AimDesk(Vector3 point)
    {
        var scanner=InteractionScanner.Active;
        scanner.eyes.transform.LookAt(point);
        scanner.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
    }
    static IEnumerator RunDeskOnly()
    {
        if(Application.isBatchMode)SetGameViewSize(1600,900);
        yield return Until(()=>Director!=null&&Director.state!=null&&!Director.Opening,"Load security desk test");
        Director.JumpToBeat(Array.FindIndex(Director.definition.beats,beat=>beat.id=="work"));
        yield return WaitStep("work");
        yield return 1f;
        yield return DeskDutyWork();
        if(Environment.GetEnvironmentVariable("ELEVATOR_TEST_DESK_NPCS")=="1")yield return NpcDutyWork();
    }

    static IEnumerator RunOfficeCloseoutOnly()
    {
        SetGameViewSize(1600,900);
        yield return Until(()=>Director!=null&&Director.state!=null&&!Director.Opening,"Load office closeout check",60);
        var oldState=Director.state;
        Director.JumpToBeat(Array.FindIndex(Director.definition.beats,beat=>beat.id=="rules"));
        yield return Until(()=>Director.state!=oldState&&Director.state.messages.Any(m=>m.id=="reception.handover"),
            "Sign-in sends the supervisor's reception explanation",60);
        StoryDirector.Signal("rules.read");
        yield return WaitStep("work");

        var desk=UnityEngine.Object.FindFirstObjectByType<OfficeDeskDuty>();
        var ito=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>().scenarios
            .Single(scenario=>scenario.visit.id=="ito"&&scenario.night==Director.state.night).visit;
        var reception=UnityEngine.Object.FindObjectsByType<ReceptionControl>(FindObjectsSortMode.None)
            .Single(item=>!item.visitorSide);
        var windowApproach=ReceptionIntercomApproach;
        var bookApproach=new Vector3(-4.08f,.05f,2.99f);
        Position(windowApproach);
        var door=Director.Binding("office.door").target.transform;
        Check(reception.transform.position.z<door.position.z&&reception.transform.position.y>1.3f&&
            Vector3.Dot(reception.transform.up,Vector3.left)>.99f,
            "Intercom faces the office at chest height to the right of its door");
        var indicator=reception.transform.Find("Reception call indicator").GetComponent<Renderer>().sharedMaterial;
        bool IndicatorLit()=>indicator.GetColor("_BaseColor").r>1;
        Check(!IndicatorLit(),"Reception indicator is dark when no one is waiting");
        Check(desk.Arrive(ito)&&desk.bell.isPlaying&&reception.InteractionPrompt=="Speak to visitor",
            "The visitor's bell enables conversation at the wall intercom");
        yield return Until(IndicatorLit,"Reception indicator lights up",3);
        yield return Until(()=>!IndicatorLit(),"Reception indicator blinks",3);
        passed.Add("The call indicator alternates between lit and dark while a visitor waits");
        if(Environment.GetEnvironmentVariable("ELEVATOR_OFFICE_CLOSEOUT_ONLY")=="reception"&&
            SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            Position(new Vector3(-4.5f,.05f,4.6f));
            AimDesk(new Vector3(-2.2f,1.53f,5.56f));
            yield return Until(IndicatorLit,"Reception indicator is visible inside the office",3);
            string directory=Path.GetDirectoryName(StoryDirector.CheckpointPath);
            Directory.CreateDirectory(directory);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Reception intercom.png"));
            yield return .2f;
        }
        yield return WaitSubtitle("Someone's at the window.");
        Use(reception,windowApproach);
        yield return Until(()=>!IndicatorLit()&&!desk.CanAnswer,"Reception indicator stops after answering",3);
        passed.Add("The call indicator goes dark after answering");
        Check(desk.CanSignIn,"The wall intercom hands off to the register");
        yield return WaitSubtitle("I need to sign them in first.");
        Position(bookApproach);
        Check(desk.register.InteractionPrompt=="Register visitor",
            "The register exposes its contextual action");
        UseFromHere(desk.register);
        Check(desk.OfferSignOut("ito")&&desk.register.InteractionPrompt=="Record departure",
            "The register offers departure after sign-in");
        Use(desk.register,bookApproach);
        Check(Director.state.officeDesk.signedIn.Single().left,"The register still records departures");

        if(Environment.GetEnvironmentVariable("ELEVATOR_OFFICE_CLOSEOUT_ONLY")=="reception")yield break;
        var oldLift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        Director.JumpToBeat(Array.FindIndex(Director.definition.beats,beat=>beat.id=="returnkey"));
        yield return Until(()=>oldLift==null&&Director.Binding("desk.telephone")?.telephone!=null,
            "Load late shift from the borrowed-key step",60);
        var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Stairwell");
        Use(key,new Vector3(-4.05f,.05f,5.75f));
        var telephone=Director.Binding("desk.telephone").telephone;
        Check(Director.CurrentId=="telephone"&&telephone.Ringing&&!PhoneBattery.IsDocked,
            "The desk telephone rings without docking the phone");
        var station=UnityEngine.Object.FindFirstObjectByType<PhoneChargingStation>();
        var battery=Phone.GetComponent<PhoneBattery>();
        battery.SetCharge(65);
        Use(station,new Vector3(-4.1f,.05f,2.59f));
        battery.Tick(60);
        Check(PhoneBattery.IsDocked&&battery.Charge>65&&Director.CurrentId=="telephone","Optional charging still works");
        Use(station,new Vector3(-4.1f,.05f,2.59f));
        Check(!PhoneBattery.IsDocked,"The player can pick up the optionally docked phone");

        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        lift.metresPerSecond=6;
        var monitor=Director.Binding("lift.monitor").monitor;
        int channel=monitor.ChannelIndex;
        desk=UnityEngine.Object.FindFirstObjectByType<OfficeDeskDuty>();
        Use(desk.register,bookApproach);
        yield return Until(()=>lift.Moving,"The lift starts moving while the register is open");
        yield return Until(()=>lift.DoorsReady(2),"The empty lift is called upstairs");
        yield return Until(()=>lift.DoorsReady(1),"The empty lift arrives at 1F",22);
        Check(Director.Presentation.Inspection.IsOpen&&!Director.Dialogue.Has("elevator.empty")&&
            monitor.ChannelIndex==channel&&!Director.Binding("security.chair").chair.standingLocked,
            "The lift arrives in the background without a camera change, seat lock or unseen reaction");
        Director.Presentation.Close();
        Position(lift.Landing(1).TransformPoint(new Vector3(0,.045f,-1.55f)));
        AimDesk(InteractionScanner.Active.eyes.transform.position-lift.Landing(1).forward);
        yield return .3f;
        Check(!Director.Dialogue.Has("elevator.empty"),"Looking away does not trigger a reaction");
        AimDesk(lift.cabin.TransformPoint(new Vector3(0,1.23f,1.05f)));
        yield return WaitSubtitle("There's nobody in there.",4);
        yield return Until(()=>lift.DoorAmount<.01f,"The empty cabin closes at 1F",10);
        Check(Director.CurrentId=="telephone","The empty lift is independent of the closeout step");
        Use(telephone,new Vector3(-4.1f,.05f,2.59f));
        yield return WaitStep("report",20);
        Check(!PhoneBattery.IsDocked&&Director.TrySubmitReport("Finished the building checks and returned the key.")&&
            Director.AllowLeave,"The report and departure unlock without a phone or seat requirement");
    }

    static IEnumerator NpcDutyWork()
    {
        var encounter=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>();
        var desk=encounter.desk;
        var window=UnityEngine.Object.FindObjectsByType<ReceptionControl>(FindObjectsSortMode.None).Single(control=>!control.visitorSide);
        var guard=ReceptionIntercomApproach;
        var bookApproach=new Vector3(-4.08f,.05f,2.99f);
        var monitor=UnityEngine.Object.FindFirstObjectByType<CctvSystem>().monitors[0];
        Use(monitor,new Vector3(-4.15f,.05f,3.7f));
        Check(encounter.Queue("nakamura"),"Nakamura can queue while CCTV attention is pending");
        yield return .45f;
        Check(encounter.Actor==null,"An ordinary encounter waits for the camera interference");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.Entering,"Nakamura begins his outside entrance",22);
        Check(Vector3.Distance(encounter.Actor.transform.position,desk.futureEntranceBuffer.position)<.8f&&
            !DeskNpcEncounter.CanSee(InteractionScanner.Active.eyes,desk.futureEntranceBuffer.position),
            "Nakamura begins at the concealed external approach rather than in the lobby");
        yield return Until(()=>encounter.entrance.IsOpen,"The existing entrance opens for the actor");
        Check(encounter.entrance.playerTravelCollider.enabled&&encounter.entrance.playerTravelCollider.GetComponent<SceneEntrance>()!=null,
            "The opening animation preserves the player's scene transition collider");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.Waiting,"Nakamura reaches the office window",25);
        Check(encounter.KnocksPlayed==3&&encounter.Actor.animator!=null&&desk.Waiting.kind==OfficeVisitorKind.Resident,
            "Nakamura walks to the window, knocks three times and waits as a resident");
        CheckNpcVisualRig(encounter.Actor);
        Use(window,guard);
        yield return WaitSubtitle("You're the new guard");
        yield return WaitSubtitle("Good to meet you.");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.AtElevator,"Nakamura proceeds to the elevator",28);
        Check(Director.state.officeDesk.signedIn.All(entry=>entry.id!="nakamura"),
            "Nakamura goes to the elevator without a register entry");
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        var body=encounter.Actor.Body;
        yield return Until(()=>lift.HasPassenger(body)&&lift.Moving,"Nakamura boards and rides from the lobby without the guard",28);
        var cabinCamera=encounter.cctv.channels.Single(channel=>channel.location=="Lift Car").cameraSource;
        var viewed=cabinCamera.WorldToViewportPoint(encounter.Actor.transform.position+Vector3.up);
        Check(viewed.z>0&&viewed.x>0&&viewed.x<1&&viewed.y>0&&viewed.y<1,"The live cabin CCTV camera frames Nakamura");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.ToRoom&&lift.currentFloor==6,"Nakamura exits on 6F",35);
        yield return Until(()=>encounter.Current==null,"Nakamura walks into 601 and closes the door",32);

        yield return Ride(2);
        Check(encounter.Queue("ito"),"Ito can be queued while the player is working upstairs");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.Waiting,"Ito waits at the window",28);
        CheckNpcVisualRig(encounter.Actor);
        yield return Until(()=>GameObject.Find("Incoming Message")?.transform.Find("Title")
            .GetComponent<TMPro.TMP_Text>().text=="Visitor waiting","Ito notification upstairs");
        var waitingAt=encounter.Actor.transform.position;
        var fixture=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).Single(item=>item.signal=="inspect.light.2");
        Use(fixture,new Vector3(0,2.94f,5.5f));
        Check(Status("light.2")==PhoneManagementData.TaskStatus.Completed&&encounter.Current.phase==OfficeNpcPhase.Waiting&&
            Vector3.Distance(waitingAt,encounter.Actor.transform.position)<.05f,"Ito waits in place while the player finishes the 2F job");
        yield return ReloadWorkCheckpoint();
        encounter=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>();
        desk=encounter.desk;
        window=UnityEngine.Object.FindObjectsByType<ReceptionControl>(FindObjectsSortMode.None).Single(control=>!control.visitorSide);
        Check(encounter.Current?.phase==OfficeNpcPhase.Waiting&&desk.Waiting?.id=="ito"&&
            Vector3.Distance(waitingAt,encounter.Actor.transform.position)<.05f&&Status("light.2")==PhoneManagementData.TaskStatus.Completed,
            "Reloading preserves the waiting actor, pending registration and work completed upstairs");
        yield return Ride(1);
        Use(window,guard);
        yield return WaitSubtitle("delivery for 404");
        Check(!desk.CanSignIn&&encounter.Current.phase==OfficeNpcPhase.Waiting,"The conversation finishes before Ito can sign in");
        yield return Until(()=>desk.CanSignIn,"Ito is ready to sign in");
        Use(desk.register,bookApproach);
        var visit=Director.state.officeDesk.signedIn.Single(entry=>entry.id=="ito");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.AtElevator,"Ito proceeds to the elevator",24);
        Check(visit.destination=="404"&&!string.IsNullOrWhiteSpace(visit.arrivalTime)&&!visit.left&&
            desk.register.liveRows.Any(row=>row.visitor.text=="Ito"),"Signing Ito in writes his name and Room 404 in the book");
        lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        Position(lift.cabin.TransformPoint(new Vector3(0,.045f,.91f)));
        body=encounter.Actor.Body;
        yield return Until(()=>lift.HasPassenger(body),"Ito enters with the player already inside",24);
        Check(Vector3.Distance(encounter.Actor.transform.position,InteractionScanner.Active.transform.position)>.49f,
            "Ito reserves a passenger spot away from the player");
        var panel=lift.cabin.GetComponentsInChildren<ElevatorButton>();
        Use(panel.First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==2),InteractionScanner.Active.transform.position);
        yield return Until(()=>lift.DoorsReady(2),"A player-requested intermediate floor is served",20);
        Check(lift.HasPassenger(body),"Ito stays in the car at the intermediate stop");
        Use(panel.First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==4),InteractionScanner.Active.transform.position);
        yield return WaitSubtitle("orders this late");
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.ToRoom&&lift.currentFloor==4,"Ito exits at 4F",25);
        Position(new Vector3(-.46f,8.74f,6.2f));
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.ReturningToLift,"Ito completes the delivery at 404",26);
        yield return Until(()=>encounter.Current?.phase==OfficeNpcPhase.AtDesk,"Ito returns independently and waits to sign out",55);
        Check(!visit.left,"The original register row remains open while Ito waits at the desk");
        Use(desk.register,bookApproach);
        yield return Until(()=>encounter.Current==null,"Ito leaves through the entrance after signing out",24);
        Check(visit.left&&string.CompareOrdinal(visit.departureTime,visit.arrivalTime)>0&&Status("light.2")==PhoneManagementData.TaskStatus.Completed&&
            Director.state.officeDesk.signedIn.Count(entry=>entry.id=="ito")==1,"Ito's departure updates his existing row with a later shift time");
        lift.RequestPassengerFloor(6);
        lift.RequestStoryFloor(1);
        Check(!lift.IsRequested(6),"A story instruction overrides requests from ordinary passengers");

        Position(guard);
        lift.RestoreAtFloor(1);
        var service=encounter.elevator;
        var prefab=encounter.scenarios.First(s=>s.visit.id=="nakamura").prefab;
        var first=UnityEngine.Object.Instantiate(prefab,service.HallPoint(1,-.32f),Quaternion.identity);
        var second=UnityEngine.Object.Instantiate(prefab,service.HallPoint(1,.32f),Quaternion.identity);
        int exited=0;
        Action<int> record=floor=>{if(floor==2)exited++;};
        try
        {
            Check(service.Travel(first,1,2,false,null,null,record)&&service.Travel(second,1,2,false,null,null,record),
                "The elevator accepts two independent passenger journeys");
            yield return Until(()=>service.AboardCount==2,"Both passengers share the real cabin",22);
            Check(Vector3.Distance(first.transform.position,second.transform.position)>.55f,
                "Independent passengers keep separate standing positions");
            yield return Until(()=>exited==2,"Both passengers disembark at 2F",25);
        }
        finally
        {
            service.Cancel(first);service.Cancel(second);
            UnityEngine.Object.Destroy(first.gameObject);
            UnityEngine.Object.Destroy(second.gameObject);
        }

    }

    static void CheckNpcVisualRig(NarrativeActor actor)
    {
        var meshes=actor.model.GetComponentsInChildren<Renderer>();
        Check(meshes.Length==1&&meshes[0] is SkinnedMeshRenderer&&Mathf.Abs(meshes[0].bounds.min.y-actor.transform.position.y)<.07f&&
            meshes[0].sharedMaterials.Any(mat=>mat.name.Contains("Face_")&&mat.mainTexture!=null),
            actor.name+" uses a grounded rigged body and its licensed face texture");
    }
    static IEnumerator Ride(int floor)
    {
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();Position(lift.cabin.TransformPoint(new Vector3(0,.05f,.85f)));
        var button=lift.cabin.GetComponentsInChildren<ElevatorButton>().First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==floor);Use(button,InteractionScanner.Active.transform.position);
        double end=EditorApplication.timeSinceStartup+18;while(lift.currentFloor!=floor||lift.DoorAmount<.99f){lift.Tick(.1f);if(EditorApplication.timeSinceStartup>end)throw new Exception("Elevator failed to reach "+floor);yield return null;}
        Position(new Vector3(1.1f,(floor-1)*2.9f+.04f,10.8f));yield return .08f;
    }
    static void CheckDailyEnvironment(DailyEnvironment environment)
    {
        var board=environment.whiteboard;
        var content=board.Content;
        var tool=environment.props.Single(prop=>prop.id=="supervisor.screwdriver").target;
        var mug=environment.props.Single(prop=>prop.id=="guard.mug").target;
        var marker=environment.placements.Single(placement=>placement.id=="desk.spare.tool").marker;
        var originalToolPosition=tool.transform.position;
        var originalMarkerPosition=marker.position;
        var profile=UnityEngine.Object.Instantiate(Director.definition.environment);
        var alternate=ScriptableObject.CreateInstance<ShiftBoardContent>();
        var state=new NightState();
        try
        {
            marker.position+=Vector3.forward*.1f;
            profile.phases=profile.phases.Concat(new[]{new DailyEnvironmentProfile.Phase {
                afterBeat="first",requiredSignal="test.notice",previousReportRequest="N1-LIGHT",board=alternate,
                props=new[]{new DailyEnvironmentProfile.PropChange{propId="guard.mug",visibility=DailyEnvironmentProfile.Visibility.Hide},
                    new DailyEnvironmentProfile.PropChange{propId="supervisor.screwdriver",placementId="desk.spare.tool"}}
            }}).ToArray();
            state.completedSteps.Add("first");
            environment.Apply(profile,state);
            Check(board.Content==content&&!tool.activeSelf&&mug.activeSelf,"A future environment phase waits for its narrative signal");
            state.signals.Add("test.notice");
            environment.Apply(profile,state);
            Check(board.Content==content&&mug.activeSelf,"A report-dependent phase waits for an earlier shift report");
            state.previousReportRequests.Add("N1-LIGHT");
            environment.Apply(profile,state);
            Check(board.Content==alternate&&!mug.activeSelf&&tool.transform.position==marker.position,
                "A matched phase swaps the board, hides a prop and moves equipment to its marker");
            environment.Apply(null,state);
            Check(board.Content==null&&mug.activeSelf&&!tool.activeSelf&&tool.transform.position==originalToolPosition,
                "A night without a profile restores the original board and prop placement");
        }
        finally
        {
            marker.position=originalMarkerPosition;
            environment.Apply(Director.definition.environment,Director.state);
            UnityEngine.Object.Destroy(alternate);
            UnityEngine.Object.Destroy(profile);
        }
    }
    static IEnumerator Run()
    {
        Director.StartNight(1);double ready=EditorApplication.timeSinceStartup+30;while(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Alley"||InteractionScanner.Active==null||InteractionScanner.Active.gameObject.scene.name!="Alley"){if(EditorApplication.timeSinceStartup>ready)throw new Exception("Alley did not load");yield return null;}yield return .2f;Check(Director.Opening&&Director.Presentation.blackout.alpha>.99f,"Opening starts black");
        yield return WaitSubtitle("Two months behind");
        Check(Director.Presentation.subtitle.GetComponent<UnityEngine.UI.Outline>()!=null,"Opening is displayed with outlined subtitles");
        Director.SkipOpening();yield return WaitSubtitle("right street");
        Check(StoryDirector.DialogueRestrictions==DialogueControls.None,"Arrival dialogue leaves movement, look and interaction free");
        var incoming=GameObject.Find("Incoming Message");
        Check(incoming!=null&&!incoming.GetComponent<CanvasGroup>().blocksRaycasts&&
            !InteractionScanner.Active.phoneOpen&&!InteractionScanner.Active.documentOpen,
            "Supervisor preview appears without opening the phone or blocking input");
        Check(incoming.transform.Find("Title").GetComponent<TMPro.TMP_Text>().text=="New message"&&
            incoming.transform.Find("Preview").GetComponent<TMPro.TMP_Text>().text.Contains("building supervisor"),
            "Incoming card shows New message and the original text preview");
        var title=incoming.transform.Find("Title").GetComponent<TMPro.TMP_Text>();
        title.ForceMeshUpdate();
        Check(title.textInfo.characterInfo.Take(title.textInfo.characterCount).Count(c=>c.isVisible)>=5,
            "New message title is visibly laid out in the card");
        Check(incoming.transform.Find("Message Icon").GetComponent<PhoneIcon>().mainTexture.name=="whatsapp",
            "Notification uses the imported WhatsApp icon");
        yield return .32f;
        var cardRect=(RectTransform)incoming.transform;
        var canvas=incoming.GetComponentInParent<Canvas>();
        var viewport=(RectTransform)canvas.transform;
        if(viewport.rect.width<viewport.rect.height*1.4f)
        {
            var corners=new Vector3[4];
            cardRect.GetWorldCorners(corners);
            var subtitle=Director.Presentation.subtitle;
            var subtitleTop=subtitle.rectTransform.TransformPoint(Vector3.up*subtitle.preferredHeight);
            Check(corners[0].y>subtitleTop.y,"Narrow Game view keeps the message above the subtitle");
        }
        if(Application.isBatchMode&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(StoryDirector.CheckpointPath),"Supervisor-Notification.png"));
        Check(Director.CurrentId=="arrival","Arrival objective active");var clock=Director.Clock;Director.Tick(120);Check(Director.Clock==clock,"Clock does not advance by elapsed gameplay time");int count=Director.state.messages.Count;Director.Publish(StoryEventKind.SequenceCompleted,"empty-elevator");Check(Director.CurrentId=="arrival"&&Director.state.messages.Count==count,"Out-of-order events do not advance story");
        Position(new Vector3(22,.05f,60));
        double burst=EditorApplication.timeSinceStartup;
        foreach(var message in Director.definition.approachMessages)yield return WaitPhonePreview(message.body);
        Check(EditorApplication.timeSinceStartup-burst<8,"Message burst cycles all cards quickly");
        Check(Director.definition.approachMessages.All(expected=>Director.state.messages.Any(saved=>saved.id==expected.id&&saved.body==expected.body)),
            "All incoming messages retain their complete WhatsApp history");
        if(Application.isBatchMode&&Environment.GetCommandLineArgs().Contains("-verifyNotificationOnly"))yield break;
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).First(e=>e.destination=="Apartment").Travel();yield return WaitStep("handover.board",60);
        var environment=UnityEngine.Object.FindFirstObjectByType<DailyEnvironment>();
        var board=environment.whiteboard;
        Check(board.Content!=null&&board.GetComponentInChildren<Canvas>().renderMode==RenderMode.WorldSpace,
            "Night 1 handover is displayed on the existing physical lobby board");
        var handoverRecords=Phone.GetComponent<PhoneNarrativeBridge>();
        handoverRecords.RefreshManagement();
        var reports=handoverRecords.maintenanceContent.GetComponentsInChildren<PhoneStoryRow>(true)
            .Where(row=>row.gameObject.activeSelf).ToArray();
        Check(new[]{"N1-203","N1-LIGHT-2","N1-LIGHT","N1-CCTV","N1-SPILL","N1-MAIL"}.All(id=>reports.Any(row=>row.name==id&&row.time.text.Contains(" · "))),
            "Daytime reports are visible before Night 1 checklists begin");
        var complaint=environment.props.Single(prop=>prop.id=="mail.201.complaint").target.GetComponent<NarrativeInteractable>();
        var mailApproach=complaint.transform.position-complaint.transform.forward*.7f;
        mailApproach.y=.05f;
        Use(complaint,mailApproach);
        Check(Director.Presentation.Inspection.IsOpen&&Director.CurrentId=="handover.board","Mailbox correspondence opens the standard physical inspection and is optional");
        Director.Presentation.Close();
        var tool=environment.props.Single(prop=>prop.id=="supervisor.screwdriver");
        Check(!tool.target.activeInHierarchy&&!Director.TryBeginShift(),"The desk screwdriver stays removed and sign-in waits for the whiteboard");
        CheckDailyEnvironment(environment);
        var approach=board.transform.position-board.transform.forward*.85f;
        approach.y=.05f;
        Use(board,approach);yield return WaitStep("begin");
        Check(Director.Has(ShiftWhiteboard.ReadSignal)&&!Director.Presentation.Reading&&!InteractionScanner.Active.documentOpen,
            "Reading the board advances the handover without opening an overlay");
        passed.Add(ApartmentRoomAudit.Validate(GameObject.Find("Apartment").transform));
        var utility=GameObject.Find("Electrical Room").GetComponentInChildren<MaintenanceDoor>();Use(utility,new Vector3(-1.3f,.05f,7.2f));yield return .4f;
        var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Management");Use(key,new Vector3(-3.65f,.05f,7.35f));var officeDoor=Director.Binding("office.door").door;Use(officeDoor,new Vector3(-1.1f,.05f,5.75f));yield return .4f;
        var log=GameObject.Find("Management Room").GetComponentsInChildren<NarrativeInteractable>().First(r=>r.document!=null&&r.document.documentId=="guard-logbook");
        Use(log,new Vector3(-4.1f,.05f,3.0f));
        Check(Director.CurrentId=="begin","Optional logbook does not gate progression");
        Check(Director.Presentation.Inspection.IsOpen&&!Director.Presentation.modal.activeSelf&&InteractionScanner.Active.documentOpen,
            "Physical inspection opens the 3D view and locks world input");
        var turntable=GameObject.Find("Turntable").transform;
        Quaternion start=turntable.localRotation;
        var drag=GameObject.Find("3D Object Preview").GetComponent<InspectionDragSurface>();
        var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) {
            button=UnityEngine.EventSystems.PointerEventData.InputButton.Left,
            delta=new Vector2(176,112)
        };
        drag.OnDrag(pointer);yield return .3f;
        Check(Quaternion.Angle(start,turntable.localRotation)>45,"Horizontal and vertical dragging rotate the real mesh");
        GameObject.Find("Description Scroll").GetComponent<UnityEngine.UI.ScrollRect>().verticalNormalizedPosition=0;
        Director.Presentation.Close();
        Check(!Director.Presentation.Inspection.IsOpen&&!InteractionScanner.Active.documentOpen&&
            GameObject.Find("Inspection Camera")==null&&Director.Has("document.guard-logbook.read"),
            "Closing inspection releases the preview and retains the document read event");
        yield return WaitSubtitle("stopped halfway through");
        yield return WaitSubtitle("right back");
        double logbookTimeout=EditorApplication.timeSinceStartup+8;
        while(!Director.state.heardDialogue.Contains("guard.log")&&EditorApplication.timeSinceStartup<logbookTimeout)
            yield return null;
        Check(Director.state.heardDialogue.Contains("guard.log"),"Completing a one-time sequence records it in night state");
        Use(log,new Vector3(-4.1f,.05f,3.0f));Director.Presentation.Close();
        Check(!Director.Dialogue.Has("guard.log"),"Reopening the logbook does not replay the observation");
        var examinables=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None)
            .Where(i=>i.document!=null).ToArray();
        Check(examinables.Length>=5,"Found the five authored story props");
        if(Environment.GetEnvironmentVariable("ELEVATOR_TASK_AUDIT_ONLY")!="1")
            foreach(var prop in examinables)
                yield return InspectProp(prop.transform,prop.name,()=>prop.Interact(InteractionScanner.Active));
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);Phone.presentation.Tick(1);Phone.applications.Open(PhoneApplications.Page.Management);
        var dashboardIcons=Phone.applications.management.GetComponentsInChildren<PhoneIcon>()
            .Where(icon=>icon.gameObject.name=="Section Icon").ToArray();
        Check(dashboardIcons.Length==4&&dashboardIcons.All(icon=>icon.AssetName!=null&&icon.mainTexture.name==icon.AssetName),
            "All four Building Services tiles use imported icons");
        var bridgeForSignIn=Phone.GetComponent<PhoneNarrativeBridge>();
        var signIn=bridgeForSignIn.beginButton;
        Check(signIn.activeInHierarchy&&bridgeForSignIn.dashboardStatus.text=="Awaiting sign-in","Start shift is visible on the Building Services dashboard");
        signIn.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return WaitStep("rules");
        Check(bridgeForSignIn.dashboardStatus.text=="Active"&&!signIn.activeSelf,"Dashboard sign-in advances the story and updates status");
        Phone.applications.Open(PhoneApplications.Page.Regulations);
        var rules=Phone.applications.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
        rules.verticalNormalizedPosition=0;bridgeForSignIn.TickReading(.1f);
        yield return .8f;
        Check(Director.CurrentId=="rules"&&!Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,
            "Reading the rules with the phone up does not start the CCTV fault");
        Phone.SetOpen(false);yield return WaitStep("work");
        Check(new[]{"cctv","door.203","light.2","light.4"}.All(id=>Status(id)==PhoneManagementData.TaskStatus.Pending)&&
            Director.Presentation.objectiveGroup.alpha==0,"Four daytime jobs are open together without a forced objective");
        Check(Director.state.messages.Any(message=>message.id=="report.light.4"&&message.contact=="Maintenance"),
            "The 4F report is available before starting any ordinary work");
        CheckLegacyWorkMigration();
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Tasks);
        var tasks=Phone.GetComponentInChildren<PhoneManagement>(true);
        tasks.ShowTask(Array.FindIndex(tasks.data.assignments,task=>task.id=="door.203"));
        Check(tasks.detailBody.text.Contains("N1-203")&&tasks.detailBody.text.Contains("15:20")&&
            tasks.detailBody.text.Contains("Room 203 resident"),"The phone task shows its original report, time and source");
        tasks.ShowList();
        Phone.SetOpen(false);
        if(Environment.GetEnvironmentVariable("ELEVATOR_TEST_DESK_DUTY")=="1")yield return DeskDutyWork();
        bool fourthFirst=Environment.GetEnvironmentVariable("ELEVATOR_NIGHT_ONE_WORK_ORDER")=="fourth-first";
        if(!fourthFirst)
        {
            var keyForRounds=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Stairwell");
            Use(keyForRounds,new Vector3(-4.05f,.05f,5.75f));
            Check(BuildingKeys.IsCollected("Stairwell"),"The stairwell key can be borrowed before doing any maintenance");
            yield return CameraWork(true);
            Check(Status("door.203")==PhoneManagementData.TaskStatus.Pending,"CCTV repair leaves other work available");
            yield return SecondFloorWork(false);
            yield return FourthFloorWork(false);
        }
        else
        {
            yield return FourthFloorWork(true);
            Check(Director.CurrentId=="work"&&Status("cctv")==PhoneManagementData.TaskStatus.Pending,
                "The 4F encounter can finish first without skipping the rest of the work");
            yield return SecondFloorWork(true);
            yield return Ride(1);
            yield return CameraWork(false);
        }
        foreach(int floor in new[]{2,4})yield return WalkCorridor(floor);
        var latch=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None)
            .Single(item=>item.signal=="inspect.door.203").transform;
        var latchView=latch.position+Vector3.right*1.18f;
        latchView.y=2.95f;
        yield return PhotographLateEvidence("door.203",latchView,latch.position+Vector3.up*.90f);
        var fixture=Director.Binding("light.fault").transform.position;
        yield return PhotographLateEvidence("light.4",new Vector3(0,8.75f,fixture.z+1.15f),fixture);
        yield return WaitStep("return");
        if(!fourthFirst)yield return Ride(1);
        Position(new Vector3(-4.05f,.05f,5.75f));
        if(!fourthFirst)
        {
            yield return WaitStep("returnkey");
            var stairKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Stairwell");
            Use(stairKey,new Vector3(-4.05f,.05f,5.75f));
        }
        yield return WaitStep("telephone");
        Check(!BuildingKeys.IsCollected("Stairwell"),fourthFirst?"Elevator-only rounds skip returning an unborrowed key":"A borrowed key must be returned during closeout");
        Check(!PhoneBattery.IsDocked,"The desk telephone rings while the phone is in the player's pocket");
        var telephone=UnityEngine.Object.FindFirstObjectByType<NarrativeTelephone>();
        Use(telephone,new Vector3(-4.1f,.05f,2.59f));
        yield return WaitSubtitle("Security office.");
        Check(Director.CurrentId=="telephone"&&!telephone.Ringing,"Answering stops the ring while the silent call is open");
        yield return .60f;
        UseFromHere(telephone);
        yield return WaitStep("report",20);
        Phone.SetOpen(true);Phone.presentation.Tick(1);Phone.applications.Open(PhoneApplications.Page.Records);var bridge=Phone.GetComponent<PhoneNarrativeBridge>();bridge.ShowReport();bridge.reportInput.text="Patrol completed on floors 2 and 4. CCTV restarted and 4F light inspected. An unidentified caller disconnected.";bridge.SubmitReport();yield return WaitStep("leave");Check(Director.state.report.Length>12,"Nightly report accepted through phone");
        var nightOne=Director.state;
        int nightOneSteps=Director.definition.beats.Length;
        Check(Director.Presentation.objectiveGroup.alpha==0&&
            Director.definition.beats.Where(beat=>new[]{"leave","alley.trigger","alley.voice","home","fade"}.Contains(beat.id))
                .All(beat=>string.IsNullOrWhiteSpace(beat.objective)&&string.IsNullOrWhiteSpace(beat.guidance)),
            "Shift departure plays without objective prompts");
        Phone.SetOpen(false);UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).First(e=>e.destination=="Alley").Travel();yield return WaitStep("alley.trigger",60);Position(new Vector3(12,.05f,58));yield return WaitStep("alley.voice");yield return WaitStep("home",15);Position(new Vector3(0,.05f,-1));yield return WaitStep("fade");
        yield return WaitStep("arrival",60);
        Check(nightOne.completed&&nightOne.completedSteps.Count==nightOneSteps,"All Night 1 steps complete before the automatic handoff");
        Check(Director.state.night==2,"Night 2 starts automatically");
        Check(GameProgress.TryRead(out var chapter)&&chapter.currentNight==2&&chapter.highestCompletedNight==1,
            "A completed night saves only the next chapter and highest completion");
        Check(Director.state.previousReportRequests.Contains("N1-LIGHT"),"The submitted 4F inspection is available to later environment profiles");
        double handoff=EditorApplication.timeSinceStartup+12;
        while(Director.Opening&&EditorApplication.timeSinceStartup<handoff)yield return null;
        Check(!Director.Opening&&Director.CurrentId=="arrival"&&!InteractionScanner.Active.menuOpen&&GameObject.Find("Replay Night One")==null&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley","Night 2 opens in the playable alley without a restart menu");
        if(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_AUDIT")=="full")
            yield return RunNightTwo();
    }
}
