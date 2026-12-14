using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Continues the isolated Night 1 driver through the authored chapter content.
// Its interactions go through InteractionScanner, just as the player does.
public static partial class NightOnePlaytest
{
    static IEnumerator RunNightTwoOnly()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null,"Load chapter test",60);
        Check(GameProgress.TryRead(out var initial)&&initial.currentNight==2&&initial.highestCompletedNight==1,
            "Night 2 isolated run uses a real Night 1 completion save");
        Director.StartNight(2);
        yield return RunNightTwo();
    }

    static MonoBehaviour ChapterTarget(string prompt)
    {
        return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .FirstOrDefault(item=>item is IInteractionTarget target &&
                target.InteractionPrompt==prompt && target.CanInteract(InteractionScanner.Active));
    }

    static IEnumerator ChapterUse(string prompt,float timeout=15,float? floorHeight=null)
    {
        double until=EditorApplication.timeSinceStartup+timeout;
        MonoBehaviour item=null;
        while((item=ChapterTarget(prompt))==null)
        {
            if(EditorApplication.timeSinceStartup>until)
                throw new Exception("No available interaction: "+prompt+" (night "+Director.state.night+", beat "+Director.CurrentId+")");
            yield return null;
        }
        yield return ChapterUseObject(item,prompt,until,floorHeight);
    }

    static IEnumerator ChapterUseObject(MonoBehaviour item,string prompt,double until=0,float? floorHeight=null)
    {
        if(until==0)until=EditorApplication.timeSinceStartup+15;
        var scanner=InteractionScanner.Active;
        Collider hit=null;
        while((hit=item.GetComponentsInChildren<Collider>(true).FirstOrDefault(c=>c.enabled&&c.gameObject.activeInHierarchy))==null)
        {
            if(EditorApplication.timeSinceStartup>until)throw new Exception("No active collider: "+prompt);
            yield return null;
        }
        Vector3 center=hit.bounds.center;
        float ground=floorHeight??Mathf.Round((center.y-1.0f)/2.9f)*2.9f+.05f;
        foreach(float radius in new[]{.85f,1.2f,1.65f,2f})
        {
            for(int i=0;i<16;i++)
            {
                float angle=i*Mathf.PI/8;
                Position(new Vector3(center.x+Mathf.Cos(angle)*radius,ground,center.z+Mathf.Sin(angle)*radius));
                Physics.SyncTransforms();
                var ray=new Ray(scanner.eyes.transform.position,(center-scanner.eyes.transform.position).normalized);
                if(!ReferenceEquals(scanner.Probe(ray),item))continue;
                scanner.eyes.transform.rotation=Quaternion.LookRotation(ray.direction);
                scanner.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
                if(Application.isBatchMode?scanner.TryInteractInBatchTest(ray):scanner.TryInteract(ray))
                {
                    passed.Add("Interacted with "+prompt+" on Night "+Director.state.night);
                    yield break;
                }
            }
        }
        throw new Exception("Could not reach "+prompt+" with the player raycast; target at "+center);
    }

    static IEnumerator WalkCorridor(int floor)
    {
        string signal="n"+Director.state.night+".patrol."+floor;
        float y=(floor-1)*2.9f+.05f;
        Position(new Vector3(0,y,6.05f));
        var scanner=InteractionScanner.Active;
        scanner.eyes.transform.rotation=Quaternion.LookRotation(Vector3.forward);
        scanner.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return .15f;
        bool alreadyChecked=Director.Has(signal);
        if(!alreadyChecked)
            Check(!Director.Has(signal+".checkpoint.2"),"Arriving at "+floor+"F does not complete its route");
        var body=scanner.GetComponent<CharacterController>();
        for(int i=0;i<100&&!Director.Has(signal);i++)
        {
            body.Move(Vector3.forward*.09f);
            yield return .035f;
            if(!alreadyChecked&&i==12)
                Check(!Director.Has(signal),"Walking one checkpoint does not complete "+floor+"F");
        }
        if(!Director.Has(signal))
            throw new Exception("Corridor patrol missed floor "+floor+" at "+scanner.transform.position+
                " ("+Director.CurrentId+"; checkpoints: "+Director.Has(signal+".checkpoint.1")+" / "+
                Director.Has(signal+".checkpoint.2")+")");
        passed.Add("Residential corridor patrol registered on floor "+floor);
    }

    static IEnumerator WaitChapterSignal(string signal,float timeout)
    {
        double until=EditorApplication.timeSinceStartup+timeout;
        while(!Director.Has(signal))
        {
            if(Director.Dialogue.HasChoices)
            {
                var type=Director.Dialogue.GetType();
                const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|
                    System.Reflection.BindingFlags.NonPublic;
                var choices=type.GetField("visibleResponses",flags)?.GetValue(Director.Dialogue) as Array;
                if(choices?.Length>0)
                {
                    type.GetMethod("ResolveResponse",flags)?.Invoke(Director.Dialogue,
                        new[]{choices.GetValue(0)});
                    passed.Add("Selected the first authored response in "+Director.Dialogue.CurrentId);
                }
            }
            if(EditorApplication.timeSinceStartup>until)
                throw new Exception("Expected "+signal+"; dialogue="+Director.Dialogue.CurrentId+
                    ", beat="+Director.CurrentId);
            yield return null;
        }
    }

    static IEnumerator RunNightTwo()
    {
        yield return Until(()=>Director!=null&&Director.state?.night==2&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley", "Night 2 alley",60);
        if(Director.Opening)Director.SkipOpening();
        yield return Until(()=>!Director.Opening&&InteractionScanner.Active!=null,"Night 2 controls",30);
        Check(Director.CurrentId=="arrival","Night 2 starts at its arrival beat");
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(e=>e.destination=="Apartment").Travel();
        yield return WaitStep("begin",60);
        var board=UnityEngine.Object.FindFirstObjectByType<ShiftWhiteboard>();
        if(board!=null)
        {
            var approach=board.transform.position-board.transform.forward*.85f;
            approach.y=.05f;
            Use(board,approach);
        }
        var utility=GameObject.Find("Electrical Room").GetComponentInChildren<MaintenanceDoor>();
        Use(utility,new Vector3(-1.3f,.05f,7.2f));
        yield return .4f;
        var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Management");
        Use(key,new Vector3(-3.65f,.05f,7.35f));
        var officeDoor=Director.Binding("office.door").door;
        Use(officeDoor,new Vector3(-1.1f,.05f,5.75f));
        yield return .4f;
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Management);
        Phone.GetComponent<PhoneNarrativeBridge>().beginButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Phone.SetOpen(false);
        yield return WaitStep("work",20);
        Check(Director.definition.management.assignments.Count(a=>a.requiredForCloseout)>=6,
            "Night 2 work assignments are loaded");
        var monitor=UnityEngine.Object.FindFirstObjectByType<CctvSystem>().monitors.First(item=>item.Powered);
        yield return ChapterUseObject(monitor,"Night 2 CCTV monitor");
        Check(Status("n2.cctv")==PhoneManagementData.TaskStatus.Completed,"The CCTV check completes through the physical monitor");
        for(int floor=2;floor<=6;floor++)yield return WalkCorridor(floor);
        Check(Status("n2.patrol")==PhoneManagementData.TaskStatus.Completed,
            "All five residential floors were patrolled");
        yield return ChapterUse("Knock on Room 201");
        Position(new Vector3(-.8f,2.95f,2.25f));
        yield return Until(()=>Director.Has("n2.sato.met"),"Mrs. Sato conversation",30);
        yield return Until(()=>Director.Has("n2.sato.first.finished"),"Mrs. Sato finishes speaking",45);
        yield return .5f;
        var room201=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .Single(item=>item.roomNumber=="201");
        var latch=room201.gate.leaf.GetComponentsInChildren<Renderer>().Single(item=>item.name=="Gate Lock");
        yield return PhotographLateEvidence("n2.latch",new Vector3(-.70f,2.95f,2.28f),latch.bounds.center);
        yield return Until(()=>Director.Has("n2.latch.inspect"),"Latch inspection");
        Check(Status("n2.latch")==PhoneManagementData.TaskStatus.InProgress,
            "Photographing the Room 201 latch advances the work record");
        var screwdriver=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(item=>item.keyId=="Screwdriver");
        yield return ChapterUseObject(screwdriver,"Utility-room screwdriver");
        Check(BuildingKeys.IsCollected("Screwdriver"),"Aki took the real utility-room screwdriver");
        yield return ChapterUse("Tighten the strike plate");
        Check(Status("n2.latch")==PhoneManagementData.TaskStatus.Completed,
            "Tightening the strike plate finishes the latch job");
        yield return ChapterUse("Check the salt line");
        yield return ChapterUse("Check the paper charm");
        Check(Status("n2.protection")==PhoneManagementData.TaskStatus.Completed,
            "Both physical protections were checked");
        yield return PhotographLateEvidence("n2.protection",new Vector3(-.52f,2.95f,2.46f),
            room201.transform.position+Vector3.up*.38f);
        Position(new Vector3(0,2.95f,6.5f));
        yield return ChapterUse("Check the corridor lights");
        Check(Status("n2.lights")==PhoneManagementData.TaskStatus.Completed,
            "The second-floor light inspection completes its task");
        yield return ChapterUse("Knock on Room 503");
        yield return Until(()=>Director.Has("n2.yuri.met"),"Yuri's first conversation",55);
        yield return ChapterUse("Knock on Room 201",35);
        yield return Until(()=>Director.Has("n2.sato.note.offered"),"Mrs. Sato offers her note",55);
        yield return ChapterUse("Take Mrs. Sato's note");
        yield return ChapterUse("Knock on Room 503",35);
        yield return Until(()=>Director.Has("n2.note.delivered"),"Note handed to Yuri",25);
        Check(Status("n2.note")==PhoneManagementData.TaskStatus.Completed,
            "The 201-to-503 note was delivered through the resident interaction");
        var roomKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(item=>item.keyId=="Room 306");
        yield return ChapterUseObject(roomKey,"Room 306 key");
        Check(BuildingKeys.IsCollected("Room 306"),"The actual Room 306 key was borrowed");
        var laundry=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .First(item=>item.roomNumber=="306");
        if(laundry.gate!=null&&!laundry.gate.open)
            yield return ChapterUseObject(laundry.gate,"Room 306 gate");
        yield return ChapterUseObject(laundry,"Room 306 door");
        yield return Until(()=>laundry.entrance.open,"Room 306 opens",10);
        var washer=GameObject.Find("Room 306").transform.Cast<Transform>().Where(part=>part.name=="washing-machine")
            .OrderBy(part=>Mathf.Abs(part.position.z-laundry.transform.position.z)).First();
        yield return PhotographLateEvidence("n2.laundry",new Vector3(3.14f,5.85f,8.27f),washer.position+Vector3.up*.43f);
        yield return ChapterUse("Inspect the washing machine");
        yield return Until(()=>Director.Has("n2.washer.checked"),"Washing machine inspection",15);
        yield return ChapterUse("Unplug the washing machine");
        Check(Status("n2.laundry")==PhoneManagementData.TaskStatus.Completed,
            "Unplugging the faulty Room 306 washer completes the work task");
        yield return Until(()=>Director.Dialogue.CurrentId==null&&
            !Director.Dialogue.Has("n2.washer")&&!Director.Dialogue.Has("n2.unplugged")&&
            !Director.Presentation.Busy,
            "Night 2 washer reactions clear before patrol",30);
        Position(new Vector3(0,5.85f,10.3f));
        yield return Until(()=>Director.Has("horror.finished.n2.laundry"),
            "Room 306 encounter ends after Aki leaves the washer",30);
        yield return WaitStep("return",60);
        Position(new Vector3(-4.05f,.05f,3.1f));
        yield return WaitStep("closeout",20);
        foreach(var borrowed in UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .Where(item=>item.allowReturn&&BuildingKeys.IsCollected(item.keyId)).ToArray())
            yield return ChapterUseObject(borrowed,"Return "+borrowed.keyId);
        Check(!UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .Any(item=>item.allowReturn&&BuildingKeys.IsCollected(item.keyId))&&!BuildingKeys.IsCollected("Room 306"),
            "All borrowed keys were returned");
        yield return WaitStep("report",65);
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Records);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();
        report.ShowReport();
        report.reportInput.text="Checked 201, the second-floor light, and the washer in 306. Patrolled all floors and delivered Mrs. Sato's note.";
        report.SubmitReport();
        yield return WaitStep("leave",20);
        Check(Director.Has("report.submitted")&&Status("n2.report")==PhoneManagementData.TaskStatus.Completed,
            "The management app accepts the completed Night 2 report");
        Phone.SetOpen(false);
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(e=>e.destination=="Alley").Travel();
        yield return WaitStep("home",60);
        Position(new Vector3(0,.05f,-1));
        yield return Until(()=>Director.state.night==3&&Director.CurrentId=="arrival",
            "Night 3 chapter handoff",80);
        Check(GameProgress.TryRead(out var progress)&&progress.currentNight==3&&
            progress.highestCompletedNight==2,
            "Night 2 completion unlocks Night 3 in the isolated save");
        if(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_AUDIT")=="full")
            yield return RunNightThree();
    }

    static IEnumerator RunNightThreeOnly()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null,"Load Night 3 test",60);
        Check(GameProgress.TryRead(out var initial)&&initial.currentNight==3,
            "Night 3 isolated test save is unlocked");
        Director.StartNight(3);
        yield return RunNightThree();
    }

    static IEnumerator RunNightThree()
    {
        yield return Until(()=>Director!=null&&Director.state?.night==3&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley","Night 3 alley",60);
        if(Director.Opening)Director.SkipOpening();
        yield return Until(()=>!Director.Opening&&InteractionScanner.Active!=null,"Night 3 controls",30);
        Check(Director.CurrentId=="arrival","Night 3 starts at its arrival beat");
        Position(new Vector3(0,.05f,43));
        yield return Until(()=>Director.Has("n3.alley.crossed"),"Night 3 alley crossing",35);
        Check(Director.Has("n3.alley.crossed"),"Hasshaku-sama completes the first alley crossing");
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(e=>e.destination=="Apartment").Travel();
        yield return WaitStep("begin",60);
        var board=UnityEngine.Object.FindFirstObjectByType<ShiftWhiteboard>();
        if(board!=null)
        {
            var approach=board.transform.position-board.transform.forward*.85f;
            approach.y=.05f;
            Use(board,approach);
        }
        var utility=GameObject.Find("Electrical Room").GetComponentInChildren<MaintenanceDoor>();
        Use(utility,new Vector3(-1.3f,.05f,7.2f));
        yield return .4f;
        var officeKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Management");
        Use(officeKey,new Vector3(-3.65f,.05f,7.35f));
        Use(Director.Binding("office.door").door,new Vector3(-1.1f,.05f,5.75f));
        yield return .4f;
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Management);
        Phone.GetComponent<PhoneNarrativeBridge>().beginButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Phone.SetOpen(false);
        yield return WaitStep("work",20);
        for(int floor=2;floor<=6;floor++)yield return WalkCorridor(floor);
        Check(Status("n3.patrol")==PhoneManagementData.TaskStatus.Completed,
            "Night 3 patrol covers all five residential floors");
        KnockAtRoom("404");
        yield return WaitChapterSignal("n3.404.first",50);
        Position(new Vector3(0,8.75f,8.5f));
        yield return Until(()=>Director.Has("horror.complete.n3.infant"),
            "Room 404 infant encounter ends without approaching the cry",45);
        KnockAtRoom("404");
        yield return WaitChapterSignal("n3.404.done",50);
        Check(Status("n3.noise")==PhoneManagementData.TaskStatus.Completed,
            "The Room 404 follow-up is recorded");
        yield return ChapterUse("Speak to Yuri");
        yield return WaitChapterSignal("n3.yuri.done",120);
        yield return ChapterUse("Knock on Room 201");
        yield return Until(()=>Director.Has("n3.sato.done"),"Night 3 Mrs. Sato conversation",55);
        yield return ChapterUse("Check protective materials · 201");
        yield return ChapterUse("Check the salt line");
        yield return ChapterUse("Replace missing charm · 503");
        Check(Status("n3.protection")==PhoneManagementData.TaskStatus.Completed,
            "Mrs. Sato and both protected doors were checked");
        yield return ChapterUse("Sort and pack the former guard's belongings");
        yield return PickUpAndDeliverStorageBox();
        Check(Status("n3.storage")==PhoneManagementData.TaskStatus.Completed,
            "The former guard's belongings were stored in 602");
        var register=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
        Use(register,new Vector3(-4.08f,.05f,2.99f));
        Director.Presentation.Close();
        Check(Director.Has("n3.register.seen"),"Aki inspects the unexpected register entry");
        UsePhoneTaskAction("n3.records","Report discrepancy");
        Check(Status("n3.records")==PhoneManagementData.TaskStatus.Completed,
            "The maintenance discrepancy was reported");
        var monitor=UnityEngine.Object.FindFirstObjectByType<CctvSystem>().monitors[0];
        for(int stage=0;stage<3;stage++)
        {
            yield return Until(()=>
            {
                var runtime=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .FirstOrDefault(item=>item.GetType().Name=="NightThreeScene"&&
                        item.gameObject.scene.name=="Apartment");
                var ready=runtime?.GetType().GetProperty("Ready",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                return ready!=null&&ready.GetValue(runtime) is bool available&&available;
            },"CCTV interaction ready",35);
            Use(monitor,new Vector3(-4.15f,.05f,3.7f));
            yield return .2f;
            var scanner=InteractionScanner.Active;
            scanner.eyes.transform.rotation=Quaternion.LookRotation(Vector3.back);
            scanner.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
            string signal=stage==0?"n3.cctv.burst":stage==1?"n3.cctv.white.done":"n3.cctv.office.done";
            double cctvUntil=EditorApplication.timeSinceStartup+32;
            while(!Director.Has(signal)&&EditorApplication.timeSinceStartup<cctvUntil)yield return null;
            if(!Director.Has(signal))
            {
                var runtime=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .FirstOrDefault(item=>item.GetType().Name=="NightThreeScene"&&
                        item.gameObject.scene.name=="Apartment");
                var eventId=runtime?.GetType().GetProperty("EventId")?.GetValue(runtime);
                var stageName=runtime?.GetType().GetProperty("Stage")?.GetValue(runtime);
                throw new Exception("CCTV phase "+(stage+1)+" timed out (beat="+Director.CurrentId+
                    ", working="+Director.Working+
                    ", event="+eventId+", stage="+stageName+", player="+scanner.transform.position+")");
            }
        }
        Check(Status("n3.cctv")==PhoneManagementData.TaskStatus.Completed,
            "All three CCTV phases completed through monitor use");
        var vacant=GameObject.Find("502 Doorway - Vacant").transform.position;
        yield return PhotographLateEvidence("n3.yuri",new Vector3(.48f,11.65f,vacant.z),vacant+Vector3.up*1.12f);
        var monitorBank=Director.Binding("security.monitors")?.transform??monitor.screen.transform;
        yield return PhotographLateEvidence("n3.cctv",new Vector3(-4.15f,.05f,3.7f),monitorBank.position);
        // CCTV is inside the office: the proximity-based return beat can finish
        // immediately, and closeout can also finish if no keys were borrowed.
        yield return Until(()=>Director.CurrentId=="return"||Director.CurrentId=="closeout"||
            Director.CurrentId=="report","Night 3 closeout begins",60);
        if(Director.CurrentId=="return")Position(new Vector3(-4.05f,.05f,3.1f));
        yield return Until(()=>Director.CurrentId=="closeout"||Director.CurrentId=="report",
            "Night 3 office return completes",20);
        if(Director.CurrentId=="closeout")
        {
            foreach(var borrowed in UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
                .Where(item=>item.allowReturn&&BuildingKeys.IsCollected(item.keyId)).ToArray())
                yield return ChapterUseObject(borrowed,"Return "+borrowed.keyId);
            yield return WaitStep("report",75);
        }
        Check(Director.Has("n3.window.done"),"Night 3 office-window encounter completes");
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Records);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();
        report.ShowReport();
        report.reportInput.text="Completed rounds, checked 404, 201 and 503, and put the former guard's belongings in 602. Reported the CCTV and register issues.";
        report.SubmitReport();
        yield return WaitStep("leave",20);
        Phone.SetOpen(false);
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(e=>e.destination=="Alley").Travel();
        yield return WaitStep("home",60);
        Position(new Vector3(0,.05f,-1));
        yield return Until(()=>Director.state.night==4&&Director.CurrentId=="arrival",
            "Night 4 chapter handoff",80);
        Check(GameProgress.TryRead(out var progress)&&progress.currentNight==4&&
            progress.highestCompletedNight==3,"Night 3 completion unlocks Night 4");
        if(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_AUDIT")=="full")
            yield return RunNightFour();
    }

    public static void StartWelfareChecks()=>StartRoutine(RunWelfareChecks());
    public static void StartRecordChecks()=>StartRoutine(RunRecordChecks());
    public static void StartRoom402Checks()=>StartRoutine(RunRoom402Checks());
    public static void StartDoorCircuitChecks()=>StartRoutine(RunRoom402Checks(false));
    public static void StartVendingApproachChecks()=>StartRoutine(RunVendingApproachChecks());
    public static void StartReturningVisitorChecks()=>StartRoutine(RunReturningVisitorChecks());
    public static void StartResidentConversationChecks()=>StartRoutine(RunResidentConversationChecks());
    public static void StartDevelopmentContinuationChecks()=>StartRoutine(RunDevelopmentContinuationChecks());

    static IEnumerator RunDevelopmentContinuationChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load development continuation checks",45);
        string permanentSave=GameProgress.TryRead(out var original)?JsonUtility.ToJson(original):null;
        foreach(var point in new[]{(night:1,id:"N1-LIGHT2"),(night:2,id:"N2-DELIVER"),(night:3,id:"N3-14"),(night:4,id:"N4-402")})
        {
            Check(Director.StartDevelopmentPreview(point.night,point.id,0,0,"work",continueStory:true),"Start playable checkpoint "+point.id);
            yield return Until(()=>Director.state.night==point.night&&InteractionScanner.Active!=null&&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&!GameTransitions.Busy,
                "Playable encounter loads",45);
            yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Checkpoint handover clears",30);
            if(point.night==1)
            {
                Check(Status("cctv")==PhoneManagementData.TaskStatus.Completed&&Status("door.203")==PhoneManagementData.TaskStatus.Completed,
                    "Earlier Night 1 jobs are completed in the development checkpoint");
                var light=UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None).Single(item=>item.signal=="inspect.light.2");
                Use(light,new Vector3(0,2.94f,5.5f));
                Check(Status("light.2")==PhoneManagementData.TaskStatus.Completed&&Director.Working&&Director.WorkTaskAvailable("light.4"),
                    "Completing the selected Night 1 encounter leaves the following job playable");
            }
            else if(point.night==2)
            {
                Check(Status("n2.patrol")==PhoneManagementData.TaskStatus.Completed&&Director.Has("n2.note.taken"),
                    "Note delivery checkpoint includes earlier rounds and the actual note state");
                KnockAtRoom("503");
                yield return WaitChapterSignal("n2.note.delivered",100);
                Check(Status("n2.note")==PhoneManagementData.TaskStatus.Completed,"Selected note delivery completes through Yuri's conversation");
                yield return Until(()=>Director.CurrentId!="work","Night 2 continues into closeout",20);
            }
            else if(point.night==3)
            {
                Check(Status("n3.cctv")==PhoneManagementData.TaskStatus.Completed,"Records checkpoint includes the earlier surveillance work");
                var book=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
                Use(book,new Vector3(-4.08f,.05f,2.99f));Director.Presentation.Close();
                yield return Until(()=>Director.Dialogue.CurrentId==null,"Register observation finishes",25);
                Phone.SetOpen(true);Phone.presentation.Tick(1);
                Phone.applications.Open(PhoneApplications.Page.Tasks);
                var manager=Phone.GetComponent<PhoneManagement>();
                manager.ShowTask(Array.FindIndex(manager.data.assignments,t=>t.id=="n3.records"));
                manager.taskDetail.transform.Find("Report discrepancy").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Check(Status("n3.records")==PhoneManagementData.TaskStatus.Completed&&Director.WorkTaskAvailable("n3.storage"),
                    "Reporting the selected discrepancy leaves storage work available");
                Phone.SetOpen(false);
            }
            else
            {
                Check(Status("n4.restore")==PhoneManagementData.TaskStatus.Completed,"Room 402 checkpoint includes the supervisor's power-restoration assignment");
                yield return ChapterUse("Inspect Room 402 circuit");
                yield return ChapterUse("Fix Room 402 circuit");
                Check(Status("n4.402")==PhoneManagementData.TaskStatus.Completed&&Director.WorkTaskAvailable("n4.welfare"),
                    "Repairing the selected circuit leaves the resident checks available");
            }
        }
        Check(Director.StartDevelopmentPreview(1,"N1-REPORT",0,0,"report",continueStory:true),"Load Night 1 ending checkpoint");
        yield return Until(()=>Director.state.night==1&&Director.CurrentId=="report"&&!GameTransitions.Busy,"Report checkpoint ready",45);
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Records);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();report.ShowReport();
        report.reportInput.text="Building checks completed. Borrowed keys returned and visitor departures recorded.";
        var submit=report.reportForm.GetComponentsInChildren<PhoneNavigationButton>(true).Single(b=>b.action==PhoneNavigationButton.Action.SubmitReport);
        submit.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();Phone.SetOpen(false);
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None).First(e=>e.destination=="Alley").Travel();
        yield return Until(()=>UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley"&&!GameTransitions.Busy,"Return to alley after the report",45);
        Position(new Vector3(12f,.05f,58));
        yield return Until(()=>Director.CurrentId=="home","Departure vocalization finishes",70);
        Position(new Vector3(0,.05f,-1));
        yield return Until(()=>Director.state.night==2&&Director.CurrentId=="arrival","Development run continues into Night 2",80);
        Check(Director.IsDevelopmentPreview&&Director.DevelopmentContinuesStory,"Next night remains isolated development gameplay");
        Check(permanentSave==(GameProgress.TryRead(out var after)?JsonUtility.ToJson(after):null),"Cross-night development continuation does not alter the real save");
    }

    static IEnumerator RunResidentConversationChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load resident conversation checks",45);
        string permanentSave=GameProgress.TryRead(out var original)?JsonUtility.ToJson(original):null;
        foreach(int night in new[]{2,3})foreach(bool yuriFirst in new[]{true,false})
        {
            Check(Director.StartDevelopmentPreview(night,night==2?"N2-SATO":"N3-16",0,0,"work"),
                "Start Night "+night+" resident checks, "+(yuriFirst?"Yuri first":"Sato first"));
            yield return Until(()=>Director.state.night==night&&InteractionScanner.Active!=null&&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&!GameTransitions.Busy,"Resident doors ready",45);
            yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Handover clears",30);
            string[] rooms=yuriFirst?new[]{"503","201"}:new[]{"201","503"};
            foreach(string room in rooms)
            {
                string signal="n"+night+"."+(room=="503"?"yuri":"sato")+(night==2?".met":".done");
                Check(!Director.Has(signal),"Conversation starts unfinished at Room "+room);
                KnockAtRoom(room);
                yield return Until(()=>Director.Dialogue.CurrentId?.StartsWith("n"+night+"."+(room=="503"?"yuri":"sato"))==true,
                    "Resident answers the actual door knock",25);
                Check(!Director.Has(signal),"Starting dialogue alone does not complete Room "+room+" conversation");
                yield return WaitChapterSignal(signal,110);
                yield return 8f;
            }
            if(night==2)
            {
                if(!Director.Has("n2.sato.note.offered")&&!Director.Dialogue.Has("n2.sato.note"))KnockAtRoom("201");
                yield return WaitChapterSignal("n2.sato.note.offered",90);
                Check(Status("n2.note")!=PhoneManagementData.TaskStatus.Completed,"Speaking alone does not falsely complete the note delivery");
                yield return ChapterUse("Take Mrs. Sato's note");
                yield return 8f;
                KnockAtRoom("503");
                yield return WaitChapterSignal("n2.note.delivered",90);
                Check(Status("n2.note")==PhoneManagementData.TaskStatus.Completed,
                    "Night 2 note mission completes with "+(yuriFirst?"Yuri first":"Sato first"));
            }
            else
            {
                Check(Status("n3.yuri")==PhoneManagementData.TaskStatus.Completed,"Night 3 Yuri conversation completes her mission");
                Check(Status("n3.protection")!=PhoneManagementData.TaskStatus.Completed,"Sato mission still requires checking both protective materials");
                yield return ChapterUse("Check protective materials · 201");
                yield return ChapterUse("Check the salt line");
                yield return ChapterUse("Replace missing charm · 503");
                Check(Status("n3.protection")==PhoneManagementData.TaskStatus.Completed,
                    "Night 3 protection mission completes with "+(yuriFirst?"Yuri first":"Sato first"));
            }
        }
        Check(permanentSave==(GameProgress.TryRead(out var after)?JsonUtility.ToJson(after):null),"Conversation checks preserve the permanent save");
    }

    static IEnumerator RunYuriReturnChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load Yuri return checks",45);
        foreach(int night in new[]{2,3,4})
        {
            var encounter=night==2?"N2-06":night==3?"N3-05":"N4-14";
            Check(Director.StartDevelopmentPreview(night,encounter,night==2?1:0,0,"work"),
                "Start Night "+night+" Yuri preview");
            yield return Until(()=>Director.state.night==night&&InteractionScanner.Active!=null&&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&!GameTransitions.Busy,
                "Room 503 is loaded",45);
            yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Handover clears",30);
            var door=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
                .Single(item=>item.roomNumber=="503");
            Transform yuri;
            if(night<4)
            {
                var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
                Position(lift.cabin.TransformPoint(new Vector3(.20f,.04f,1.29f)));
                yield return WaitChapterSignal(night==2?"n2.yuri.met":"n3.yuri.done",60);
                yuri=UnityEngine.Object.FindObjectsByType<NarrativeActor>(FindObjectsSortMode.None)
                    .Single(actor=>actor.name=="Yuri").transform;
                Position(lift.GetComponent<ElevatorPassengerService>().HallPoint(1,1.25f,2));
            }
            else
            {
                KnockAtRoom("503");
                yield return WaitChapterSignal("n4.yuri.stay.finished",120);
                yuri=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                    .Single(item=>item.name=="Yuri · Night IV");
            }
            yield return CheckYuriInside(yuri,door,"Night "+night);
            if(night==3)yield return CheckDiscrepancySlip();
            if(night==2)
            {
                Check(Director.StartDevelopmentPreview(2,"N2-NOTE",0,0,"work"),"Start Sato's ofuda handover");
                yield return Until(()=>!GameTransitions.Busy&&Director.Has("n2.yuri.met")&&
                    Director.Dialogue.CurrentId==null,"Load the ofuda handover",45);
                KnockAtRoom("201");
                yield return WaitChapterSignal("n2.sato.note.offered",50);
                yield return CheckHeldOfuda("Mrs. Sato");
                yield return ChapterUse("Take Mrs. Sato's note");
                Check(Director.Has("n2.note.taken"),"Aki takes the ofuda through its physical interaction");
                door=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
                    .Single(item=>item.roomNumber=="503");
                KnockAtRoom("503");
                yield return CheckHeldOfuda("Yuri");
                yield return WaitChapterSignal("n2.note.delivered",60);
                var mounted=GameObject.Find("Mrs. Sato's ofuda · Room 503");
                Check(mounted!=null&&mounted.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap").name=="Protective Ofuda",
                    "Yuri places the textured ofuda at 503");
                var point=mounted.transform.position;
                Check(Physics.Raycast(point+Vector3.right*.10f,Vector3.left,out var wall,.15f,~0,QueryTriggerInteraction.Ignore)&&
                    wall.normal.x>.85f&&Mathf.Abs(point.x-wall.point.x)<.02f,"The ofuda sits flush against the corridor wall");
                yuri=UnityEngine.Object.FindObjectsByType<NarrativeActor>(FindObjectsSortMode.None)
                    .Single(actor=>actor.name=="Yuri").transform;
                yield return CheckYuriInside(yuri,door,"Note handover");
            }
        }
        yield return CheckNakamuraCatchUp();
    }

    static IEnumerator CheckDiscrepancySlip()
    {
        var book=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
        Use(book,new Vector3(-4.08f,.05f,2.99f));
        Director.Presentation.Close();
        yield return Until(()=>GameObject.Find("Maintenance discrepancy slip")!=null,"The Night 3 desk slip appears",15);
        var paper=GameObject.Find("Maintenance discrepancy slip");
        var point=paper.transform.position;
        var isOnDesk=Physics.Raycast(point+Vector3.up*.021f,Vector3.down,out var support,.041f,~0,QueryTriggerInteraction.Ignore)&&
            support.normal.y>.9f&&Mathf.Abs(point.y-support.point.y)<.004f;
        Check(isOnDesk,"The discrepancy slip lies on the actual desktop");
        Check(paper.GetComponent<MeshFilter>().sharedMesh.name=="Desk slip · curled edge"&&
            paper.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap")?.name=="Maintenance Discrepancy"&&
            paper.GetComponentInChildren<TextMesh>()==null,
            "The Night 3 slip prints the maintenance details directly on the paper mesh");
    }

    static IEnumerator CheckNakamuraCatchUp()
    {
        Check(Director.StartDevelopmentPreview(1,"N1-NAKAMURA",0,0,"work"),"Start Nakamura's reception preview");
        yield return Until(()=>Director.state.night==1&&!GameTransitions.Busy,"Load Nakamura's route",45);
        var visits=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>();
        yield return Until(()=>visits.Current?.phase==OfficeNpcPhase.Waiting,"Nakamura waits at the window",45);
        yield return Until(()=>ChapterTarget("Speak to Nakamura")!=null,"Nakamura leaves the window with catch-up interaction",35);
        Check(!visits.Current.conversationFinished,"Missing the reception window leaves the conversation available");
        yield return ChapterUse("Speak to Nakamura");
        Check(visits.Actor!=null&&!visits.Actor.Walking,"Nakamura stops for the in-person conversation");
        yield return Until(()=>visits.Current?.conversationFinished==true,"Nakamura finishes the authored conversation",60);
        yield return Until(()=>visits.Actor?.Walking==true||visits.Current?.phase==OfficeNpcPhase.AtElevator,
            "Nakamura resumes his route",10);
        Check(ChapterTarget("Speak to Nakamura")==null,"Nakamura's completed conversation cannot repeat on the route");
    }

    static IEnumerator CheckHeldOfuda(string resident)
    {
        yield return Until(()=>GameObject.Find("Mrs. Sato's ofuda")?.GetComponentInParent<NarrativeActor>()?.name==resident,
            resident+" holds the ofuda",20);
        var paper=GameObject.Find("Mrs. Sato's ofuda");
        Check(paper.transform.parent.name=="Hand_R"&&
            paper.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap").name=="Protective Ofuda",
            resident+" holds the textured paper on her hand bone");
    }

    static IEnumerator CheckYuriInside(Transform yuri,RoomAccessLock door,string context)
    {
        yield return Until(()=>door.gate.open&&door.entrance.open,context+" · 503 opens for Yuri",30);
        yield return Until(()=>!door.gate.open,context+" · gate starts closing after Yuri enters",30);
        Check(door.entrance.open&&yuri.position.x<door.transform.position.x-1.12f,
            context+" · Yuri clears the swing and the gate closes first");
        yield return Until(()=>!yuri.gameObject.activeSelf,context+" · Yuri completes her walk home",35);
        Check(yuri.position.x<door.transform.position.x-.45f&&
            Mathf.Abs(yuri.position.y-door.transform.position.y)<.3f,
            context+" · Yuri reaches the interior of 503");
        Check(!door.entrance.open&&door.entrance.locked&&!door.gate.open&&door.gate.locked&&
            Quaternion.Angle(door.entrance.leaf.localRotation,Quaternion.identity)<5&&
            Quaternion.Angle(door.gate.leaf.localRotation,Quaternion.identity)<5,
            context+" · the physical door and gate close and relock");
    }

    static IEnumerator RunNightFourStabilityChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load Night 4 stability checks",45);
        Check(Director.StartDevelopmentPreview(4,"N4-07",6,0,"work"),"Start the Night 4 lift outage");
        yield return Until(()=>Director.Has("n4.outage")&&!BuildingPower.MainSupply,"The supply cuts while Aki is aboard",45);
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        var walker=InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>();
        Check(lift.Moving&&lift.IsInside(walker.transform),"Aki begins the outage inside the stalled cabin");
        for(int i=0;i<26;i++)
        {
            var input=i<8?Vector2.left:i<17?Vector2.down:Vector2.right;
            walker.Step(input,.055f,true);
            yield return .07f;
            var feet=lift.cabin.InverseTransformPoint(walker.transform.position);
            if(!lift.IsInside(walker.transform)||feet.y>.18f)
                throw new Exception("Aki escaped the cabin during recovery at "+feet);
        }
        yield return Until(()=>!lift.Moving&&lift.DoorAmount>.95f,"Emergency lift opens at a landing",35);
        Check(lift.IsInside(walker.transform),"Aki stays inside the cabin through emergency landing");
        var stairs=UnityEngine.Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None)
            .Where(item=>item.name=="Stairwell Door"&&item.basementAccess==null).ToArray();
        Check(stairs.Length>0&&stairs.All(item=>!item.locked),"Emergency stairwell doors are unlocked");
        var puddle=GameObject.Find("Ceiling leak puddle");
        Check(puddle!=null&&puddle.GetComponent<MeshFilter>().sharedMesh.name=="Ground-conforming water film"&&
            puddle.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap")!=null,
            "Office leak uses a ground-conforming water film");

        Check(Director.StartDevelopmentPreview(4,"N4-13",0,0,"work"),"Start a powered shift for delivery and battery checks");
        yield return Until(()=>!GameTransitions.Busy&&BuildingPower.MainSupply&&Director.state.night==4,
            "The powered apartment is ready",45);
        Position(new Vector3(-4.05f,.05f,3.1f));
        var battery=Phone.GetComponent<PhoneBattery>();
        battery.BeginNight(100);
        Phone.SetFlashlight(true);
        battery.Tick(60);
        Check(Mathf.Abs(battery.Charge-83)<.1f,"One minute of flashlight use consumes 17 percent");
        Phone.SetOpen(true);
        battery.Tick(60);
        Check(Mathf.Abs(battery.Charge-63)<.1f,"The phone and flashlight together consume 20 percent a minute");
        battery.Tick(190);
        Check(battery.Charge==0&&!Phone.IsOpen&&!Phone.flashlight.IsOn,
            "An empty battery shuts off both the screen and the flashlight once power is restored");
        battery.BeginNight(100);
        Phone.SetOpen(false);
        Phone.SetFlashlight(false);

        yield return RunRoom402Checks(false);

        Check(Director.StartDevelopmentPreview(4,null,0,0,"work"),"Load Night 4's normal work phase for delivery");
        yield return Until(()=>!GameTransitions.Busy&&BuildingPower.MainSupply&&Director.state.night==4&&
            Director.OfficeEncounterAvailable,"Night 4 reception is ready",45);
        var visits=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>();
        Position(new Vector3(-4.05f,.05f,3.1f));
        Check(visits.Current?.id=="ito"||visits.QueuedId=="ito"||visits.Queue("ito"),"Queue Night 4 delivery");
        double receptionDeadline=EditorApplication.timeSinceStartup+65;
        while(!visits.desk.CanAnswer||visits.Current?.id!="ito")
        {
            if(EditorApplication.timeSinceStartup>receptionDeadline)
                throw new Exception($"Delivery could not be answered. Visit: {visits.Current?.id}, " +
                    $"phase: {visits.Current?.phase}, queued: {visits.QueuedId}, " +
                    $"player: {InteractionScanner.Active.transform.position}, available: {Director.OfficeEncounterAvailable}.");
            yield return null;
        }
        visits.desk.Answer();
        yield return Until(()=>visits.desk.CanSignIn,"Aki can sign in the delivery",55);
        visits.desk.SignIn();
        yield return Until(()=>visits.Current?.phase==OfficeNpcPhase.ToElevator,"The delivery worker sets off for the lift",15);
        BuildingPower.SetMain(false);
        yield return Until(()=>visits.Current?.phase==OfficeNpcPhase.WaitingForPower&&!visits.Actor.Walking,
            "The delivery worker waits in the lobby during the outage",30);
        Check(Vector3.Distance(visits.Actor.transform.position,visits.desk.visitorWindowMark.position)<.3f,
            "The delivery worker clears the lift and stair route");
        BuildingPower.SetMain(true);
        yield return Until(()=>visits.Current?.phase==OfficeNpcPhase.ToElevator&&visits.Actor.Walking,
            "The delivery worker resumes after power is restored",15);
    }

    static IEnumerator RunRoom402Checks(bool closeout=true)
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load story runtime",45);
        Check(Director.StartDevelopmentPreview(4,"N4-402",0,0,"work"),"Load Room 402 work preview");
        yield return Until(()=>Director.Has("n4.power.restored")&&InteractionScanner.Active!=null&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&!GameTransitions.Busy,
            "Room 402 preview available",45);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Handover clears",30);
        BuildingKeys.Return("Room 402");
        var room=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).Single(r=>r.roomNumber=="402");
        Check(room.locked&&room.requiredKeyId=="Room 402"&&!BuildingKeys.Has("Room 402"),"Room 402 has its own locked entrance");
        var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).Single(k=>k.keyId=="Room 402"&&k.allowReturn);
        yield return ChapterUseObject(key,"402 key");
        Check(BuildingKeys.Has("Room 402"),"Collect the physical Room 402 key from the office board");
        yield return ChapterUseObject(room.gate,"Room 402 gate");
        yield return 1.5f;
        yield return ChapterUseObject(room,"Room 402 door");
        yield return 1.5f;
        Check(room.gate.open&&room.entrance.open&&!room.locked,"Room 402 opens with the same gate and door controls as other rooms");
        Position(new Vector3(.95f,8.75f,1.90f));
        var body=InteractionScanner.Active.GetComponent<CharacterController>();
        for(int i=0;i<90;i++){body.Move(new Vector3(.023f,-.008f,0));yield return .02f;}
        Check(body.transform.position.x>2.70f,"Player physically walks through the Room 402 doorway without an invisible wall");
        var panel=UnityEngine.Object.FindFirstObjectByType<RoomCircuitPanel>();
        Check(panel!=null&&panel.GetComponentInChildren<Renderer>().enabled,"Visible circuit breaker is authored inside Room 402");
        Check(!BuildingPower.IsEnabled(panel.circuit),"Room 402 circuit starts tripped after the main supply is restored");
        Check(panel.damagedConnection.activeSelf&&!panel.repairedConnection.activeSelf,"Circuit box visibly starts with a loose wire");
        yield return ChapterUse("Inspect Room 402 circuit");
        Check(Director.Has("n4.402.inspected"),"Physical panel inspection records the fault");
        yield return ChapterUse("Fix Room 402 circuit");
        Check(Status("n4.402")==PhoneManagementData.TaskStatus.Completed,"Physical breaker reset completes the Room 402 task");
        Check(BuildingPower.IsPowered(panel.circuit),"Reset restores the actual room lighting circuit");
        Check(!panel.damagedConnection.activeSelf&&panel.repairedConnection.activeSelf,"Fixing the circuit secures the visible wire connection");
        yield return Until(()=>Director.Dialogue.CurrentId=="n4.402.reconnected","Aki reacts after the connection is repaired",10);
        Check(Director.definition.dialogue.Find("n4.402.reconnected").lines[0].text=="There. That should hold.",
            "Aki's reconnection subtitle plays after the repair");
        if(!closeout)yield break;

        Check(Director.StartDevelopmentPreview(4,"N4-15",0,0,"work"),"Load isolated patrol check");
        yield return Until(()=>Director.Has("n4.yuri.done")&&!GameTransitions.Busy,"Patrol prerequisites available",45);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Patrol handover clears",30);
        Director.state.signals.RemoveAll(s=>s.StartsWith("n4.patrol."));
        Director.state.tasks.RemoveAll(task=>task.id=="n4.patrol");
        Director.state.workChecks.RemoveAll(check=>check.StartsWith("n4.patrol/"));
        for(int floor=2;floor<=6;floor++)
        {
            yield return WalkCorridor(floor);
            if(floor<6)Check(Status("n4.patrol")!=PhoneManagementData.TaskStatus.Completed,"Patrol waits for all residential floors");
        }
        yield return Until(()=>Status("n4.patrol")==PhoneManagementData.TaskStatus.Completed,"All five floors complete patrol",10);

        Check(Director.StartDevelopmentPreview(4,"N4-DENIAL",0,0,"work"),"Load final report conversation");
        yield return Until(()=>Director.state.night==4&&Director.Has("n4.denial.done"),"Supervisor denial finishes",100);
        UsePhoneTaskAction("n4.report","File incident report");
        yield return WaitStep("report",30);
        foreach(var borrowed in UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .Where(key=>key.allowReturn&&BuildingKeys.IsCollected(key.keyId)).ToArray())
            yield return ChapterUseObject(borrowed,"Return "+borrowed.keyId);
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Management);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();
        report.Refresh();
        Check(report.beginButton.activeInHierarchy&&report.beginButton.GetComponent<PhoneNavigationButton>().action==PhoneNavigationButton.Action.ShowReport,
            "Building Services dashboard exposes Submit report");
        report.beginButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Check(report.reportForm.activeInHierarchy,"Dashboard button opens the incident report form");
        report.reportInput.text="Restored the B1 supply, checked Room 402, and reported the unusual instructions and Yuri's disappearance.";
        var submit=report.reportForm.GetComponentsInChildren<PhoneNavigationButton>(true).Single(b=>b.action==PhoneNavigationButton.Action.SubmitReport);
        submit.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return WaitStep("leave",15);
        Check(!report.reportForm.activeSelf,"Submitting the incident report unlocks departure");
        Phone.SetOpen(false);
    }

    static IEnumerator RunVendingApproachChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load alley test runtime",45);
        Check(Director.StartDevelopmentPreview(4,"N4-01",0,0,"arrival"),"Load the Night 4 alley approach");
        yield return Until(()=>Director.state.night==4&&InteractionScanner.Active!=null&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley"&&!GameTransitions.Busy,"Alley controls available",45);
        yield return WalkVendingApproach();
    }

    static IEnumerator WalkVendingApproach()
    {
        yield return Until(()=>!Director.Opening&&!Director.Presentation.Busy&&Director.Dialogue.CurrentId==null,"Opening clears",30);
        var machine=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t=>t.name=="Vending Machine").OrderBy(t=>Mathf.Abs(t.position.z-12.5f)).First();
        float machineZ=machine.position.z;
        Position(new Vector3(0,.05f,4f));
        var walker=InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>();
        bool started=false;int lastFrame=-1;
        double until=EditorApplication.timeSinceStartup+20;
        while(!Director.Has("n4.vending.damaged"))
        {
            if(EditorApplication.timeSinceStartup>until)throw new Exception("Vending collapse did not complete on the sprint approach");
            if(lastFrame==Time.frameCount){yield return null;continue;}
            lastFrame=Time.frameCount;
            walker.Step(Vector2.up,Time.deltaTime,true);
            if(Director.Has("n4.vending.started")&&!started)
            {
                started=true;
                Check(machineZ-walker.transform.position.z>5f,"Machine begins collapsing well ahead of the sprinting player");
            }
            yield return null;
        }
        Check(started&&walker.transform.position.z<machineZ-.95f,"Machine falls before the sprinting player reaches it");
        Check(machine.GetComponentsInChildren<BoxCollider>().Any(c=>c.enabled),"Fallen machine keeps its existing solid collision");
    }

    static IEnumerator RunReturningVisitorChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load visitor test runtime",45);
        foreach(int night in new[]{2,3,4})
        {
            Check(Director.StartDevelopmentPreview(night,night==2?"N2-NOTE":night==3?"N3-16":"N4-402",night==3?1:0,0,"work"),"Load Night "+night+" visitor check");
            yield return Until(()=>Director.state.night==night&&InteractionScanner.Active!=null&&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&!GameTransitions.Busy,"Visitor prerequisites available",45);
            yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Visitor handover clears",30);
            var encounters=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>();
            for(int chapter=1;chapter<=7;chapter++)
                Check(encounters.scenarios.Count(s=>s.night==chapter&&s.visit.id=="nakamura")==1,"One Nakamura visit scheduled for Night "+chapter);
            var expected=encounters.scenarios.Single(s=>s.night==night&&s.visit.id=="nakamura");
            Position(new Vector3(-4.05f,.05f,3.1f));
            if(encounters.Current==null&&string.IsNullOrEmpty(encounters.QueuedId))
                Check(encounters.Queue("nakamura"),"Queue Nakamura on Night "+night);
            yield return Until(()=>encounters.Current?.id=="nakamura"&&encounters.Current.phase==OfficeNpcPhase.Waiting,"Returning Nakamura reaches reception",45);
            var window=UnityEngine.Object.FindObjectsByType<ReceptionControl>(FindObjectsSortMode.None).Single(c=>!c.visitorSide);
            Use(window,ReceptionIntercomApproach);
            string conversationId=night==3?expected.conversationAfterObservation.id:expected.conversation.id;
            yield return Until(()=>Director.Dialogue.Has(conversationId),"Night-specific Nakamura conversation plays",15);
            Check(expected.conversation.id=="reception.nakamura.n"+night,"Uses returning greeting instead of the first-night introduction");
            yield return Until(()=>encounters.Current==null,"Nakamura completes his existing trip to Room 601",100);
            Check(Director.state.officeDesk.signedIn.All(v=>v.id!="nakamura"),"Returning resident does not need registration");
            if(night==3)
            {
                Check(Director.Has("n3.alley.witnessed")&&conversationId.EndsWith("sighting"),"Aki asks Nakamura about the woman only after a witnessed sighting");
                continue;
            }
            Position(new Vector3(-4.05f,.05f,3.1f));
            if(encounters.Current==null&&string.IsNullOrEmpty(encounters.QueuedId))Check(encounters.Queue("ito"),"Queue returning Ito");
            yield return Until(()=>encounters.Current?.id=="ito"&&encounters.Current.phase==OfficeNpcPhase.Waiting,"Ito reaches reception",45);
            Use(window,new Vector3(-2.72f,.05f,4.69f));
            yield return Until(()=>Director.Dialogue.Has("reception.ito.n"+night),"Night-specific Ito conversation plays",15);
            var scenario=encounters.scenarios.Single(s=>s.night==night&&s.visit.id=="ito");
            if(night==4)Check(scenario.conversation.lines.Any(l=>l.text.Contains("weather"))&&
                scenario.rideConversation.lines.Any(l=>l.text.Contains("raining")),"Night 4 dialogue acknowledges the storm at reception and in the lift");
            yield return Until(()=>encounters.desk.CanSignIn,"Ito finishes speaking before registration",30);
            yield return 2f;
            Check(encounters.Current.phase==OfficeNpcPhase.Waiting,"Ito waits until the actual register is used");
            Use(encounters.desk.register,new Vector3(-4.08f,.05f,2.99f));
            yield return Until(()=>encounters.Current.phase==OfficeNpcPhase.ToElevator||encounters.Current.phase==OfficeNpcPhase.AtElevator,"Registration releases returning delivery worker",15);
            Check(Director.state.officeDesk.signedIn.Any(v=>v.id=="ito"&&v.destination=="404"),"Returning Ito is recorded for Room 404");
        }
    }

    static IEnumerator RunRecordChecks()
    {
        yield return Until(()=>Director!=null&&!GameTransitions.Busy,"Load story runtime",45);
        Check(Director.StartDevelopmentPreview(3,"N3-14",0,0,"work"),"Load Night 3 register event");
        yield return Until(()=>Director.Has("n3.register.open")&&InteractionScanner.Active!=null&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment","Register preview available",45);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Handover clears",30);
        var manager=Phone.GetComponent<PhoneManagement>();
        int index=Array.FindIndex(manager.data.assignments,task=>task.id=="n3.records");
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Tasks);
        manager.ShowTask(index);
        var button=manager.taskDetail.transform.Find("Report discrepancy").GetComponent<UnityEngine.UI.Button>();
        Check(!button.interactable,"Reporting requires inspecting the physical register");
        Phone.SetOpen(false);
        var book=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
        Use(book,new Vector3(-4.08f,.05f,2.99f));
        Director.Presentation.Close();
        Check(Director.Has("n3.register.seen"),"Physical register inspection records the first requirement");
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Maintenance);
        var request=Phone.GetComponentsInChildren<PhoneStoryRow>(true).First(row=>row.name=="N3-ERR");
        request.GetComponent<PhoneNavigationButton>().Activate();
        Check(manager.taskDetail.activeInHierarchy,"Maintenance entry opens its reporting task");
        button=manager.taskDetail.transform.Find("Report discrepancy").GetComponent<UnityEngine.UI.Button>();
        Check(button.interactable,"Report discrepancy becomes available after inspection");
        button.onClick.Invoke();
        Check(Status("n3.records")==PhoneManagementData.TaskStatus.Completed&&Director.Has("n3.records.reported"),
            "Phone report completes the records task");
        int messages=Director.state.messages.Count;
        button.onClick.Invoke();
        Check(Director.state.messages.Count==messages,"Repeated report clicks do not duplicate messages");
        Phone.SetOpen(false);
        yield return Until(()=>!GameTransitions.Busy,"Finish record event",15);
        Check(Director.StartDevelopmentPreview(4,"N4-06",0,0,"work"),"Load Night 4 before outage");
        yield return Until(()=>Director.state.night==4&&Director.DevelopmentEvent=="N4-06"&&
            Director.Has("n4.supply.done"),"Power instability preview",45);
        var assignment=Director.definition.management.assignments.First(task=>task.id=="n4.restore");
        Check(!Director.Has(assignment.revealSignal)&&!Director.Has("n4.outage"),
            "Restore main power is hidden before the outage");
        yield return Until(()=>!GameTransitions.Busy,"Finish instability transition",15);
        Check(Director.StartDevelopmentPreview(4,"N4-07",6,0,"work"),"Load production elevator outage");
        yield return Until(()=>Director.Has("n4.restore.assigned"),"Supervisor assigns restoration after outage",65);
        Check(Director.Has("n4.outage")&&Director.state.messages.Any(m=>m.id=="n4.restore.request"),
            "Outage and supervisor text precede the power restoration task");
    }

    static IEnumerator RunWelfareChecks()
    {
        yield return Until(()=>Director!=null,"Load story development runtime",45);
        yield return Until(()=>!GameTransitions.Busy,"Finish active scene transition",45);
        string permanentSave=GameProgress.TryRead(out var before)?JsonUtility.ToJson(before):null;
        foreach(int night in new[]{2,3,4})
        {
            Check(Director.StartDevelopmentPreview(night,null,0,0,"arrival"),"Start Night "+night+" in development mode");
            yield return Until(()=>!GameTransitions.Busy&&Director.state.night==night&&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley"&&
                InteractionScanner.Active!=null,"Load Night "+night+" arrival",45);
            Director.SkipOpening();
            yield return WaitStep("arrival",15);
        }

        foreach(bool yuriFirst in new[]{true,false})
        {
            Check(Director.StartDevelopmentPreview(4,"N4-SATO",0,0,"work"),"Set up Night 4 welfare checks");
            yield return Until(()=>UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&
                Director.Has("n4.power.restored")&&InteractionScanner.Active!=null,"Load Night 4 welfare check doors",45);
            yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,
                "Chapter handover finishes before knocking",30);
            yield return 1f;
            if(yuriFirst)
            {
                var ordinary=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                    .First(t=>t.name=="Apartment Door"&&t.GetComponent<RoomAccessLock>()==null&&t.position.y>2.8f&&t.position.y<3f);
                KnockAtDoor(ordinary);
                Check(!Director.Has("n4.sato.done")&&!Director.Has("n4.yuri.done"),"Other doors knock without advancing the welfare task");
                yield return 1f;
            }
            string[] rooms=yuriFirst?new[]{"503","201"}:new[]{"201","503"};
            for(int i=0;i<rooms.Length;i++)
            {
                string room=rooms[i];
                if(i>0)yield return 8f;
                yield return Until(()=>ChapterTarget("Knock on Room "+room)!=null,
                    "Resident ready at Room "+room,35);
                KnockAtRoom(room);
                yield return WaitChapterSignal(room=="503"?"n4.yuri.done":"n4.sato.done",95);
                Check(Status("n4.welfare")==(i==0?PhoneManagementData.TaskStatus.InProgress:PhoneManagementData.TaskStatus.Completed),
                    "Welfare task updates after Room "+room+" (first visit: "+rooms[0]+")");
                if(room=="503")
                    Position(new Vector3(0,11.65f,10));
            }
        }
        Check(Director.StartDevelopmentPreview(2,"N2-NOTE",0,0,"work"),"Set up Night 2 note handoff");
        yield return Until(()=>UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&
            Director.state.night==2&&Director.Has("n2.yuri.met"),"Load Night 2 note prerequisites",40);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Night 2 handover clears",30);
        yield return 1f;
        KnockAtRoom("201");
        yield return WaitChapterSignal("n2.sato.note.offered",70);
        yield return ChapterUse("Take Mrs. Sato's note");
        Check(Status("n2.note")==PhoneManagementData.TaskStatus.InProgress,"Taking the note records the first task step");
        KnockAtRoom("503");
        yield return WaitChapterSignal("n2.note.delivered",70);
        Check(Status("n2.note")==PhoneManagementData.TaskStatus.Completed,"Handing the note to Yuri completes Night 2 note task");
        yield return RunStorageCheck();
        Check(permanentSave==(GameProgress.TryRead(out var after)?JsonUtility.ToJson(after):null),
            "Development chapter starts preserve the permanent save");
    }

    static IEnumerator RunStorageCheck()
    {
        Check(Director.StartDevelopmentPreview(3,"N3-15",0,0,"work"),"Set up Night 3 packing interaction");
        yield return Until(()=>Director.state.night==3&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&
            ChapterTarget("Sort and pack the former guard's belongings")!=null,"Load Night 3 packing preview",45);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Packing handover clears",30);
        yield return ChapterUse("Sort and pack the former guard's belongings");
        yield return .2f;
        Check(UnityEngine.Object.FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None)
            .All(item=>item.document?.documentId is not ("guard-jacket" or "coffee-mug" or "guard-logbook")),
            "Packed office belongings disappear from the desk");
        yield return PickUpAndDeliverStorageBox();
        yield return .2f;
        Check(Status("n3.storage")==PhoneManagementData.TaskStatus.Completed&&
            GameObject.Find("Former guard's packed belongings")!=null,
            "An existing carton appears in the furnished Room 602 and completes the storage task");
    }

    static void KnockAtRoom(string number)
    {
        var door=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .Single(item=>item.roomNumber==number);
        KnockAtDoor(door.transform,number);
    }

    static void KnockAtDoor(Transform door,string roomNumber=null)
    {
        var scanner=InteractionScanner.Active;
        var at=door.position;
        var hall=at.x<0?Vector3.right:Vector3.left;
        Position(at+hall*1.10f+Vector3.up*.03f);
        var aim=at+Vector3.up*1.12f;
        var ray=new Ray(scanner.eyes.transform.position,(aim-scanner.eyes.transform.position).normalized);
        scanner.eyes.transform.rotation=Quaternion.LookRotation(ray.direction);
        Check(scanner.TryKnockInEditorTest(ray,roomNumber),"Knock on the physical door at "+at);
    }

    static IEnumerator RunNightFourOnly()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null,"Load Night 4 test",60);
        Check(GameProgress.TryRead(out var initial)&&initial.currentNight==4&&
            initial.highestCompletedNight==3,"Night 4 isolated test save is unlocked");
        Director.StartNight(4);
        yield return RunNightFour();
    }

    static IEnumerator RunNightFour()
    {
        bool stairsRoute=Environment.GetEnvironmentVariable("ELEVATOR_NIGHT4_ROUTE")=="stairs";
        yield return Until(()=>Director!=null&&Director.state?.night==4&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley","Night 4 alley",60);
        if(Director.Opening)Director.SkipOpening();
        yield return Until(()=>!Director.Opening&&InteractionScanner.Active!=null,"Night 4 controls",30);
        Check(Director.CurrentId=="arrival","Night 4 starts in the storm alley");
        yield return WalkVendingApproach();
        Check(Director.Has("n4.vending.damaged"),"The vending machine collapses during the storm");
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(e=>e.destination=="Apartment").Travel();
        yield return WaitStep("begin",60);
        var utility=GameObject.Find("Electrical Room").GetComponentInChildren<MaintenanceDoor>();
        Use(utility,new Vector3(-1.3f,.05f,7.2f));
        yield return .4f;
        var officeKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Management");
        Use(officeKey,new Vector3(-3.65f,.05f,7.35f));
        Use(Director.Binding("office.door").door,new Vector3(-1.1f,.05f,5.75f));
        yield return .4f;
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Management);
        Phone.GetComponent<PhoneNarrativeBridge>().beginButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Phone.SetOpen(false);
        yield return WaitStep("work",25);
        yield return ChapterUse("Check the leak");
        var leak=GameObject.Find("Check the leak").transform.position;
        yield return PhotographLateEvidence("n4.leak",InteractionScanner.Active.transform.position,leak);
        yield return ChapterUse("Inspect electrical supply");
        Check(Status("n4.leak")==PhoneManagementData.TaskStatus.Completed&&
            Status("n4.supply")==PhoneManagementData.TaskStatus.Completed,
            "Leak and incoming electrical supply are physically inspected");
        var stairKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Stairwell"&&k.allowReturn);
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        if(stairsRoute)
        {
            yield return ChapterUseObject(stairKey,"Stairwell key");
            var upstairs=UnityEngine.Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None)
                .Where(door=>door.name=="Stairwell Door"&&door.basementAccess==null)
                .OrderBy(door=>Mathf.Abs(door.transform.position.y-2.9f)).First();
            yield return ChapterUseObject(upstairs,"2F stairwell door");
            Position(new Vector3(0,2.95f,5.95f));
            yield return 2f;
            Check(!Director.Has("n4.outage")&&BuildingPower.MainSupply,"The stairs cannot bypass the elevator check");
        }
        {
            Position(lift.cabin.TransformPoint(new Vector3(0,.05f,.85f)));
            var button=lift.cabin.GetComponentsInChildren<ElevatorButton>()
                .First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==4);
            Use(button,InteractionScanner.Active.transform.position);
            yield return Until(()=>Director.Has("n4.outage"),"Elevator power failure",35);
            Check(Status("n4.lift")==PhoneManagementData.TaskStatus.Completed,"The real ride completes the elevator assignment");
            var emergencyButton=lift.cabin.GetComponentsInChildren<ElevatorButton>()
                .First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==3);
            yield return Until(()=>Director.DevelopmentStage.StartsWith("Press 3, then",StringComparison.Ordinal),
                "Night 4 emergency is ready to measure the player's response",15);
            UseFromHere(emergencyButton);
            yield return LateTurns(3);
            yield return Until(()=>Director.Has("n4.mirror.done"),"Elevator emergency procedure",50);
            Check(Director.Has("n4.mirror.followed")&&!Director.Has("n4.mirror.violation"),
                "Floor 3 and three turns clear the elevator rule");
            yield return Until(()=>lift.DoorAmount>.8f&&!lift.Moving,"Elevator emergency recovery",25);
            yield return ChapterUseObject(stairKey,"Stairwell key");
        }
        var maintenanceKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Maintenance"&&k.allowReturn);
        yield return ChapterUseObject(maintenanceKey,"Maintenance key");
        var main=UnityEngine.Object.FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None)
            .First(item=>item.mainBreaker);
        yield return ChapterUseObject(main,"Main breaker");
        yield return Until(()=>Director.Has("n4.power.restored"),"Main power restored",20);
        Check(Status("n4.restore")==PhoneManagementData.TaskStatus.Completed,
            "Resetting the real B1 main breaker restores power");
        var roomKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Room 402"&&k.allowReturn);
        yield return ChapterUseObject(roomKey,"402 key");
        var room402=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).Single(r=>r.roomNumber=="402");
        yield return ChapterUseObject(room402.gate,"Room 402 gate");
        yield return 1.5f;
        yield return ChapterUseObject(room402,"Room 402 door");
        yield return 1.5f;
        yield return ChapterUse("Inspect Room 402 circuit");
        yield return ChapterUse("Fix Room 402 circuit");
        Check(Status("n4.402")==PhoneManagementData.TaskStatus.Completed,
            "Room 402 circuit is inspected and reset through its physical switch");
        var circuit=UnityEngine.Object.FindFirstObjectByType<RoomCircuitPanel>();
        yield return PhotographLateEvidence("n4.402",InteractionScanner.Active.transform.position,circuit.transform.position);
        if(stairsRoute)KnockAtRoom("201");
        else yield return ChapterUse("Knock on Room 201",35);
        yield return WaitChapterSignal("n4.sato.done",80);
        if(stairsRoute)KnockAtRoom("503");
        else yield return ChapterUse("Knock on Room 503",35);
        yield return WaitChapterSignal("n4.yuri.done",100);
        Check(Status("n4.welfare")==PhoneManagementData.TaskStatus.Completed,
            "Mrs. Sato and Yuri are checked through resident conversations");
        Position(new Vector3(0,5.83f,6.15f));
        yield return Until(()=>Director.Has("n4.dark.arm"),"Corridor blackout begins",20);
        Position(new Vector3(0,5.83f,9.0f));
        yield return Until(()=>Director.Has("n4.dark.done"),"Corridor blackout resolves",20);
        Position(new Vector3(0,11.64f,7.35f));
        yield return Until(()=>Director.Has("n4.po.arm"),"Distant vocalization begins",25);
        var view=InteractionScanner.Active.eyes.transform;
        view.rotation=Quaternion.Euler(80,view.eulerAngles.y,0);
        InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return Until(()=>Director.Has("n4.po.done"),"Distant vocalization resolves",35);
        for(int floor=2;floor<=6;floor++)yield return WalkCorridor(floor);
        yield return Until(()=>Director.Has("n4.patrol.done"),"Residential patrol",20);
        Check(Status("n4.patrol")==PhoneManagementData.TaskStatus.Completed,
            "All residential corridors are patrolled");
        Position(new Vector3(0,11.64f,7.35f));
        yield return Until(()=>Director.Has("n4.board.altered"),"Whiteboard changes",30);
        Position(new Vector3(-4.05f,.05f,3.1f));
        yield return Until(()=>Director.Has("n4.call.ringing"),"02:13 maintenance call",35);
        if(!stairsRoute)
        {
            var telephone=UnityEngine.Object.FindFirstObjectByType<NarrativeTelephone>();
            yield return ChapterUseObject(telephone,"Answer maintenance call");
        }
        yield return WaitChapterSignal("n4.call.done",90);
        Check(Director.Has("n4.call.answered")!=stairsRoute,"The cleaning request arrives after the selected call response");
        if(stairsRoute)
        {
            Position(new Vector3(-.86f,11.63f,5.05f));
            yield return Until(()=>Director.Has("n4.503.choice.seen"),"Room 503 opens for the inspection",25);
            yield return ChapterUse("Take down the entrance charm");
            yield return ChapterUse("Remove the papers beside the window");
            yield return ChapterUse("Sweep away the protective salt");
        }
        else UsePhoneTaskAction("n4.clean","Report suspicious request");
        Position(new Vector3(-.90f,11.63f,5.05f));
        yield return WaitChapterSignal("n4.yuri.missing",100);
        Check(Director.Has(stairsRoute?"n4.cleaned":"n4.refused"),"The selected cleaning decision leads to Yuri's disappearance");
        Position(new Vector3(-4.05f,.05f,3.1f));
        yield return WaitChapterSignal("n4.denial.done",95);
        foreach(var key in UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .Where(item=>item.allowReturn&&BuildingKeys.IsCollected(item.keyId)).ToArray())
            yield return ChapterUseObject(key,"Return "+key.keyId);
        var officePosition=new Vector3(-4.05f,.05f,3.1f);
        if(stairsRoute)
        {
            var battery=Phone.GetComponent<PhoneBattery>();
            battery.SetCharge(0);
            Check(!battery.CanUse,"The desk report route works with a depleted phone");
            var register=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
            Check(register.InteractionPrompt=="File incident report","The physical register offers the incident report");
            Use(register,officePosition);
            yield return WaitStep("report",60);
            Check(register.InteractionPrompt=="Submit report","The physical register offers the shift report");
            Use(register,officePosition);
            Check(Director.Presentation.reportEntry.activeInHierarchy,"The physical desk opens the report form");
            Director.Presentation.reportInput.text="Restored power in B1. Removed the papers and salt from 503. Yuri is missing.";
            Director.Presentation.submitButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        }
        else
        {
            Position(officePosition);
            Phone.SetOpen(true);Phone.presentation.Tick(1);
            Phone.applications.Open(PhoneApplications.Page.Management);
            var report=Phone.GetComponent<PhoneNarrativeBridge>();
            var dashboardAction=report.beginButton.GetComponent<PhoneNavigationButton>();
            Check(dashboardAction.action==PhoneNavigationButton.Action.FileIncidentReport,"Apartment Management offers the incident report");
            dashboardAction.Activate();
            yield return WaitStep("report",60);
            Check(Phone.IsOpen&&dashboardAction.action==PhoneNavigationButton.Action.ShowReport,"The shift report appears while the phone stays open");
            if(Environment.GetEnvironmentVariable("ELEVATOR_TASK_AUDIT_ONLY")!="1"&&!Director.Has("n4.candle.done"))
            {
                Position(new Vector3(.70f,8.75f,2.30f));
                yield return Until(()=>Director.Has("n4.candle.arm"),"The optional infant encounter remains available before submission",30);
                Position(new Vector3(0,8.75f,6.80f));
                yield return Until(()=>Director.Has("n4.candle.done"),"Aki can leave the optional encounter safely",25);
                Check(Director.CurrentId=="report","The optional encounter leaves the shift report available");
                Position(officePosition);
                Phone.SetOpen(true);Phone.presentation.Tick(1);
                Phone.applications.Open(PhoneApplications.Page.Management);
            }
            dashboardAction.Activate();
            report.reportInput.text="Restored power in B1 and refused the unconfirmed request about Room 503. Yuri is missing.";
            report.reportForm.GetComponentsInChildren<PhoneNavigationButton>(true)
                .Single(item=>item.action==PhoneNavigationButton.Action.SubmitReport).Activate();
        }
        yield return WaitStep("leave",30);
        Phone.SetOpen(false);
        UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(e=>e.destination=="Alley").Travel();
        yield return WaitStep("home",70);
        Position(new Vector3(0,.05f,-1));
        yield return Until(()=>GameProgress.TryRead(out var result)&&result.currentNight==5,
            "Night 5 unlock",90);
        Check(GameProgress.TryRead(out var progress)&&progress.currentNight==5&&
            progress.highestCompletedNight==4,"Night 4 completion unlocks Night 5 in the isolated save");
    }

    static void UsePhoneTaskAction(string taskId,string action)
    {
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Tasks);
        var manager=Phone.GetComponent<PhoneManagement>();
        manager.ShowTask(Array.FindIndex(manager.data.assignments,task=>task.id==taskId));
        var button=manager.taskDetail.transform.Find(action)?.GetComponent<UnityEngine.UI.Button>();
        Check(button!=null&&button.interactable,action+" is available in the phone task");
        button.onClick.Invoke();
        Phone.SetOpen(false);
    }
}
