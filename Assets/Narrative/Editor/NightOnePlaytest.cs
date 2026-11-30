using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using System.IO;
using UnityEditor.SceneManagement;

// Editor-only acceptance driver. Positions the player between locations; it does not emit completion signals.
public static class NightOnePlaytest
{
    static readonly Stack<IEnumerator> routines=new Stack<IEnumerator>();
    static double waitUntil;
    public static string Result {get;private set;}="Not run";
    static bool oldBackground;
    static readonly List<string> passed=new List<string>();
    const string BatchKey="Elevator.NightOneAcceptanceBatch";

    public static void StartBatch()
    {
        if(!Application.isBatchMode || string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY")))
            throw new InvalidOperationException("Use batch mode and an isolated ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY.");
        SessionState.SetBool(BatchKey,true);
        EditorSceneManager.OpenScene("Assets/Scenes/Alley.unity");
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
        if(!Application.isPlaying){Result="Enter Play Mode first.";return;}EditorApplication.isPaused=false;routines.Clear();passed.Clear();routines.Push(Run());waitUntil=0;Result="Running";oldBackground=Application.runInBackground;Application.runInBackground=true;EditorApplication.update-=Update;EditorApplication.update+=Update;
    }
    static void Update()
    {
        EditorApplication.QueuePlayerLoopUpdate();if(EditorApplication.timeSinceStartup<waitUntil)return;
        try{if(routines.Count==0){Finish("PASS: "+string.Join("; ",passed));return;}var routine=routines.Peek();if(!routine.MoveNext()){routines.Pop();return;}var nested=routine.Current as IEnumerator;if(nested!=null)routines.Push(nested);else if(routine.Current is float)waitUntil=EditorApplication.timeSinceStartup+(float)routine.Current;}
        catch(Exception error){Finish("FAIL: "+error);Debug.LogError(Result);}
    }
    static void Finish(string result)
    {
        Result=result;
        EditorApplication.update-=Update;
        Application.runInBackground=oldBackground;
        string directory=Path.GetDirectoryName(StoryDirector.CheckpointPath);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"Night1Acceptance.txt"),result);
        if(SessionState.GetBool(BatchKey,false))
        {
            SessionState.EraseBool(BatchKey);
            EditorApplication.delayCall+=()=>EditorApplication.Exit(result.StartsWith("PASS:")?0:1);
        }
    }
    static StoryDirector Director=>StoryDirector.Active;
    static PhoneControls Phone=>UnityEngine.Object.FindFirstObjectByType<PhoneControls>();
    static void Check(bool condition,string description){if(!condition)throw new Exception(description+" (step "+Director.CurrentId+")");passed.Add(description);}
    static IEnumerator WaitStep(string id,float timeout=15)
    {double end=EditorApplication.timeSinceStartup+timeout;while(Director==null||Director.CurrentId!=id){if(EditorApplication.timeSinceStartup>end)throw new Exception("Expected "+id+", got "+(Director==null?"no director":Director.CurrentId));yield return null;}}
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
        double until=EditorApplication.timeSinceStartup+6;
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
        Position(at);var scan=InteractionScanner.Active;var colliders=target.GetComponentsInChildren<Collider>(true).Where(c=>c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger).ToArray();if(colliders.Length==0)throw new Exception("No physical collider for "+target.name);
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
        throw new Exception("Occluded/out of range: "+target.GetType().Name+" "+target.name+" from "+at);
    }
    static IEnumerator Ride(int floor)
    {
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();Position(lift.cabin.TransformPoint(new Vector3(0,.05f,.85f)));
        var button=lift.cabin.GetComponentsInChildren<ElevatorButton>().First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==floor);Use(button,InteractionScanner.Active.transform.position);
        double end=EditorApplication.timeSinceStartup+18;while(lift.currentFloor!=floor||lift.DoorAmount<.99f){lift.Tick(.1f);if(EditorApplication.timeSinceStartup>end)throw new Exception("Elevator failed to reach "+floor);yield return null;}
        Position(new Vector3(1.1f,(floor-1)*2.9f+.04f,10.8f));yield return .08f;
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
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).First(e=>e.destination=="Apartment").Travel();yield return WaitStep("begin");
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
        yield return WaitSubtitle("didn't finish the report");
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
        Phone.SetOpen(false);yield return WaitStep("cctv");
        var desk=UnityEngine.Object.FindFirstObjectByType<NarrativeWorkstation>();
        yield return InspectProp(desk.transform,"Desk notebook",()=>desk.Interact(InteractionScanner.Active));
        var monitor=UnityEngine.Object.FindFirstObjectByType<CctvSystem>().monitors[0];
        Use(monitor,new Vector3(-4.15f,.05f,3.7f));
        yield return .8f;
        Check(Director.CurrentId=="cctv"&&!Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,
            "Checking the monitor shows a normal feed before the fault");
        yield return WaitStep("camera.off");
        Check(Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,"Designated camera loses signal after the viewing pause");
        var cameraPower=UnityEngine.Object.FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None).First(s=>s.circuit!=null&&s.circuit.id=="CCTV Cameras"&&s.transform.position.y>0);Use(cameraPower,new Vector3(-4.4f,.05f,7.1f));yield return WaitStep("camera.on");Use(cameraPower,new Vector3(-4.4f,.05f,7.1f));yield return WaitStep("keys");Check(!Director.Binding("camera.fault").cameraFault.scriptedSignalLoss,"Restart restores CCTV feed");
        var stairKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Stairwell");Use(stairKey,new Vector3(-4.05f,.05f,5.75f));yield return WaitStep("patrol2");yield return Ride(2);
        var door=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).Single(i=>i.signal=="inspect.door.203");
        Check(door.GetComponentsInChildren<TextMesh>(true).Any(label=>label.text.Trim()=="203"),
            "The patrol inspection is attached to the door marked 203");
        Use(door,door.transform.position+new Vector3(.99f,.04f,0));
        var light2=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).First(i=>i.signal=="inspect.light.2");Use(light2,new Vector3(0,2.94f,5.5f));yield return WaitStep("patrol4");
        var lightReport=Director.state.messages.SingleOrDefault(message=>message.id=="report.light.4");
        Check(lightReport!=null && lightReport.contact=="Maintenance" &&
            StoryDirector.Value(Director.state.requests,"N1-LIGHT","")=="Reported",
            "Maintenance relays the resident's report after the second-floor patrol");
        yield return Ride(4);
        Position(new Vector3(0,8.74f,7.6f));var fault=UnityEngine.Object.FindFirstObjectByType<NarrativeLightFault>();
        fault.Tick(.01f,InteractionScanner.Active.eyes.transform.position);
        Check(fault.Active&&Director.CurrentId=="patrol4","Approaching the 4F light does not skip physical inspection");
        var light4=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).First(i=>i.signal=="inspect.light.4");
        var scanner=InteractionScanner.Active;
        Position(new Vector3(0,8.74f,5.5f));
        var eye=scanner.eyes.transform;
        Vector3 forward=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
        var levelView=new Ray(eye.position,forward);
        fault.Tick(.01f,eye.position);
        Check(scanner.Probe(levelView)!=light4&&fault.NearbyInspection(scanner)==light4,
            "The faulty light can be selected while looking straight down the corridor");
        Check(Application.isBatchMode?scanner.TryInteractInBatchTest(levelView):scanner.TryInteract(levelView),
            "The standard interact input inspects the nearby light without aiming at the ceiling");
        yield return WaitStep("leave4");
        Check(StoryDirector.Value(Director.state.requests,"N1-LIGHT","")=="Inspected"&&fault.Active,
            "Direct inspection records the result without requiring a switch or fixing the light");
        var slam=Director.Binding("door.slam").sound;
        yield return .6f;
        Check(Director.CurrentId=="leave4"&&!slam.isPlaying,"No slam plays beside the inspected fixture");
        var exitZones=UnityEngine.Object.FindObjectsByType<NarrativeSignalZone>(FindObjectsSortMode.None).Where(zone=>zone.signal=="floor.4.leave").ToArray();
        Check(exitZones.Length==2&&exitZones.Any(zone=>zone.GetComponent<BoxCollider>().bounds.Contains(new Vector3(-1.7f,8.74f,9.56f))),
            "The stairwell exit also has a departure trigger");
        Position(new Vector3(2.2f,8.74f,10.8f));yield return WaitStep("slam");
        Check(slam.isPlaying,"Approaching the elevator plays the spatial slam");
        yield return WaitSubtitle("Oh shit!");
        Check(Director.Dialogue.CurrentId=="slam.reaction","The door slam reaction follows the sound");
        yield return WaitStep("return",5);
        yield return WaitSubtitle("Is someone there?");
        yield return WaitSubtitle("going back downstairs");
        yield return Ride(1);
        Position(new Vector3(-4.05f,.05f,5.75f));yield return WaitStep("returnkey");Use(stairKey,new Vector3(-4.05f,.05f,5.75f));yield return WaitStep("charge");var station=UnityEngine.Object.FindFirstObjectByType<PhoneChargingStation>();Use(station,new Vector3(-4.1f,.05f,2.59f));yield return WaitStep("telephone");Check(PhoneBattery.IsDocked,"Borrowed key returned and phone docked");var telephone=UnityEngine.Object.FindFirstObjectByType<NarrativeTelephone>();Use(telephone,new Vector3(-4.1f,.05f,2.59f));
        yield return WaitSubtitle("Security office.");
        yield return WaitSubtitle("Can you hear me?");
        yield return WaitSubtitle("Who does that at this hour?");
        Check(Director.CurrentId=="telephone"&&!telephone.Ringing,"Answering ends the ring and the last line still gates progression");
        yield return WaitStep("sit",20);
        var seat=Director.Binding("security.chair").chair;Use(seat,new Vector3(-4.8f,.05f,4.3f));yield return WaitStep("empty");Check(seat.IsOccupied&&seat.standingLocked,"Seated elevator encounter locks standing only");seat.Stand();Check(seat.IsOccupied,"Standing prevented during encounter");var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();float speed=lift.metresPerSecond;lift.metresPerSecond=6;yield return WaitStep("collect",65);lift.metresPerSecond=speed;Check(lift.currentFloor==1&&lift.DoorAmount<.01f&&!seat.standingLocked,"Real elevator returns empty and closes; seat unlocks");seat.Stand();Use(station,new Vector3(-4.1f,.05f,2.59f));yield return WaitStep("report");
        Phone.SetOpen(true);Phone.presentation.Tick(1);Phone.applications.Open(PhoneApplications.Page.Records);var bridge=Phone.GetComponent<PhoneNarrativeBridge>();bridge.ShowReport();bridge.reportInput.text="Patrol completed on floors 2 and 4. CCTV restarted and 4F light inspected. An unidentified caller disconnected.";bridge.SubmitReport();yield return WaitStep("leave");Check(Director.state.report.Length>12,"Nightly report accepted through phone");
        var nightOne=Director.state;
        int nightOneSteps=Director.definition.beats.Length;
        Check(Director.Presentation.objectiveGroup.alpha==0&&
            Director.definition.beats.Where(beat=>new[]{"empty","leave","alley.trigger","alley.voice","home","fade"}.Contains(beat.id))
                .All(beat=>string.IsNullOrWhiteSpace(beat.objective)&&string.IsNullOrWhiteSpace(beat.guidance)),
            "The elevator encounter and shift departure play without objective prompts");
        Phone.SetOpen(false);UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).First(e=>e.destination=="Alley").Travel();yield return WaitStep("alley.trigger");Position(new Vector3(12,.05f,58));yield return WaitStep("alley.voice");yield return WaitStep("home",15);Position(new Vector3(0,.05f,-1));yield return WaitStep("fade");
        yield return WaitStep("arrival",10);
        Check(nightOne.completed&&nightOne.completedSteps.Count==nightOneSteps,"All Night 1 steps complete before the automatic handoff");
        Check(Director.state.night==2&&Director.state.messages.Any(message=>message.id=="report.light.4"),
            "Night 2 starts automatically with the previous shift's messages");
        double handoff=EditorApplication.timeSinceStartup+12;
        while(Director.Opening&&EditorApplication.timeSinceStartup<handoff)yield return null;
        Check(!Director.Opening&&Director.CurrentId=="arrival"&&!InteractionScanner.Active.menuOpen&&GameObject.Find("Replay Night One")==null&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley","Night 2 opens in the playable alley without a restart menu");
    }
}
