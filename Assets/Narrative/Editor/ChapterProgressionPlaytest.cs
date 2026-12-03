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

    static IEnumerator ChapterUse(string prompt,float timeout=15)
    {
        double until=EditorApplication.timeSinceStartup+timeout;
        MonoBehaviour item=null;
        while((item=ChapterTarget(prompt))==null)
        {
            if(EditorApplication.timeSinceStartup>until)
                throw new Exception("No available interaction: "+prompt+" (night "+Director.state.night+", beat "+Director.CurrentId+")");
            yield return null;
        }
        yield return ChapterUseObject(item,prompt,until);
    }

    static IEnumerator ChapterUseObject(MonoBehaviour item,string prompt,double until=0)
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
        float ground=Mathf.Round((center.y-1.0f)/2.9f)*2.9f+.05f;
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
                if(scanner.TryInteractInBatchTest(ray))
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
        float y=(floor-1)*2.9f+.05f;
        Position(new Vector3(0,y,6.05f));
        var scanner=InteractionScanner.Active;
        scanner.eyes.transform.rotation=Quaternion.LookRotation(Vector3.forward);
        scanner.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return .15f;
        for(int i=1;i<=300;i++)
        {
            int phase=i%40;
            float z=6.15f+(phase<=20?phase:40-phase)*.16f;
            StoryDirector.Warp(new Vector3(0,y,z),Vector3.zero,Vector3.zero);
            yield return .025f;
            if(Director.Has("n2.patrol."+floor)||Director.Has("n3.patrol."+floor))break;
        }
        if(!Director.Has("n2.patrol."+floor)&&!Director.Has("n3.patrol."+floor))
        {
            var runtime=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .FirstOrDefault(item=>item.GetType().Name==(Director.state.night==2?"NightTwoScene":"NightThreeScene")&&
                    item.gameObject.scene==scanner.gameObject.scene);
            var field=runtime?.GetType().GetField(Director.state.night==2?"hallExposure":"patrolSeconds",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var exposure=(field?.GetValue(runtime) as float[])?[floor]??-1;
            throw new Exception("Corridor patrol missed floor "+floor+
                " (dialogue="+Director.Dialogue.CurrentId+", busy="+Director.Presentation.Busy+
                ", cutscene="+scanner.cutscenePlaying+", phone="+scanner.phoneOpen+
                ", working="+Director.Working+", exposure="+exposure+
                ", position="+scanner.transform.position+")");
        }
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
        for(int floor=2;floor<=6;floor++)yield return WalkCorridor(floor);
        Check(Status("n2.patrol")==PhoneManagementData.TaskStatus.Completed,
            "All five residential floors were patrolled");
        yield return ChapterUse("Knock on Room 201");
        Position(new Vector3(-.8f,2.95f,2.25f));
        yield return Until(()=>Director.Has("n2.sato.met"),"Mrs. Sato conversation",30);
        yield return Until(()=>Director.Has("n2.sato.first.finished"),"Mrs. Sato finishes speaking",45);
        yield return .5f;
        yield return ChapterUse("Inspect the latch");
        yield return Until(()=>Director.Has("n2.latch.inspect"),"Latch inspection");
        Check(Status("n2.latch")==PhoneManagementData.TaskStatus.InProgress,
            "Physical latch inspection advances the work record");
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
        var laundry=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .First(item=>item.roomNumber=="306");
        if(laundry.gate!=null&&!laundry.gate.open)
            yield return ChapterUseObject(laundry.gate,"Room 306 gate");
        yield return ChapterUseObject(laundry,"Room 306 door");
        yield return Until(()=>laundry.entrance.open,"Room 306 opens",10);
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
        yield return WaitStep("report",65);
        Check(Director.Has("n2.window.done")&&Director.Has("n2.po.done"),
            "Office window impact and distant call completed during closeout");
        Position(new Vector3(-4.05f,.05f,3.1f));
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Records);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();
        report.ShowReport();
        report.reportInput.text="Checked 201, the second-floor light, and the washer in 306. Patrolled all floors and delivered Mrs. Sato's note.";
        report.SubmitReport();
        yield return WaitStep("leave",20);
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
        yield return ChapterUse("Knock on Room 404");
        Position(new Vector3(0,8.75f,8.5f));
        yield return Until(()=>Director.Has("horror.complete.n3.infant"),
            "Room 404 infant encounter ends without approaching the cry",45);
        yield return ChapterUse("Follow up with Room 404");
        Check(Status("n3.noise")==PhoneManagementData.TaskStatus.Completed,
            "The Room 404 follow-up is recorded");
        yield return ChapterUse("Speak to Yuri");
        yield return WaitChapterSignal("n3.yuri.done",120);
        yield return ChapterUse("Knock on Room 201");
        yield return Until(()=>Director.Has("n3.sato.done"),"Night 3 Mrs. Sato conversation",55);
        yield return ChapterUse("Check protective materials · 201");
        yield return ChapterUse("Check protective materials · 503");
        Check(Status("n3.protection")==PhoneManagementData.TaskStatus.Completed,
            "Mrs. Sato and both protected doors were checked");
        yield return ChapterUse("Sort and pack the former guard's belongings");
        yield return ChapterUse("Open Room 604 storage");
        yield return ChapterUse("Store the former guard's belongings");
        Check(Status("n3.storage")==PhoneManagementData.TaskStatus.Completed,
            "The former guard's belongings were stored in 604");
        yield return Until(()=>Director.Has("n3.register.open"),"Night 3 register event becomes available",25);
        var register=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
        Use(register,new Vector3(-4.08f,.05f,2.99f));
        Director.Presentation.Close();
        Check(Director.Has("n3.register.seen"),"Aki inspects the unexpected register entry");
        yield return ChapterUse("Report the maintenance discrepancy");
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
        report.reportInput.text="Completed rounds, checked 404, 201 and 503, and put the former guard's belongings in 604. Reported the CCTV and register issues.";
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
        yield return Until(()=>Director!=null&&Director.state?.night==4&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley","Night 4 alley",60);
        if(Director.Opening)Director.SkipOpening();
        yield return Until(()=>!Director.Opening&&InteractionScanner.Active!=null,"Night 4 controls",30);
        Check(Director.CurrentId=="arrival","Night 4 starts in the storm alley");
        Position(new Vector3(0,.05f,12.5f));
        yield return Until(()=>Director.Has("n4.vending.damaged"),"Night 4 vending collapse",45);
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
        yield return ChapterUse("Inspect electrical supply");
        Check(Status("n4.leak")==PhoneManagementData.TaskStatus.Completed&&
            Status("n4.supply")==PhoneManagementData.TaskStatus.Completed,
            "Leak and incoming electrical supply are physically inspected");
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        Position(lift.cabin.TransformPoint(new Vector3(0,.05f,.85f)));
        var button=lift.cabin.GetComponentsInChildren<ElevatorButton>()
            .First(b=>b.action==ElevatorButton.Action.Floor&&b.floor==4);
        Use(button,InteractionScanner.Active.transform.position);
        yield return Until(()=>Director.Has("n4.outage"),"Elevator power failure",35);
        var mirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
        var camera=InteractionScanner.Active.eyes.transform;
        camera.rotation=Quaternion.LookRotation(mirror.transform.position-camera.position);
        InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return Until(()=>Director.Has("n4.mirror.done"),"Elevator mirror encounter",40);
        Check(!Director.Has("n4.mirror.violation"),"Facing the mirror follows the elevator rule");
        yield return Until(()=>lift.DoorAmount>.8f&&!lift.Moving,"Elevator emergency recovery",25);
        var stairKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Stairwell"&&k.allowReturn);
        yield return ChapterUseObject(stairKey,"Stairwell key");
        var maintenanceKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(k=>k.keyId=="Maintenance"&&k.allowReturn);
        yield return ChapterUseObject(maintenanceKey,"Maintenance key");
        var main=UnityEngine.Object.FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None)
            .First(item=>item.mainBreaker);
        yield return ChapterUseObject(main,"Main breaker");
        yield return Until(()=>Director.Has("n4.power.restored"),"Main power restored",20);
        Check(Status("n4.restore")==PhoneManagementData.TaskStatus.Completed,
            "Resetting the real B1 main breaker restores power");
        yield return ChapterUse("Unlock Room 402");
        yield return ChapterUse("Inspect Room 402 circuit");
        yield return ChapterUse("Reset Room 402 breaker");
        Check(Status("n4.402")==PhoneManagementData.TaskStatus.Completed,
            "Room 402 circuit is inspected and reset through its physical switch");
        yield return ChapterUse("Knock on Room 201");
        yield return WaitChapterSignal("n4.sato.done",80);
        yield return ChapterUse("Knock on Room 503");
        yield return WaitChapterSignal("n4.yuri.done",100);
        Check(Status("n4.welfare")==PhoneManagementData.TaskStatus.Completed,
            "Mrs. Sato and Yuri are checked through resident conversations");
        Position(new Vector3(0,5.83f,6.15f));
        yield return Until(()=>Director.Has("n4.dark.arm"),"Corridor blackout begins",20);
        Position(new Vector3(0,5.83f,9.0f));
        yield return Until(()=>Director.Has("n4.dark.done"),"Corridor blackout resolves",20);
        Position(new Vector3(0,11.64f,7.35f));
        yield return Until(()=>Director.Has("n4.po.arm"),"Distant vocalization begins",25);
        camera=InteractionScanner.Active.eyes.transform;
        camera.rotation=Quaternion.LookRotation(Vector3.down);
        InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return Until(()=>Director.Has("n4.po.done"),"Distant vocalization resolves",35);
        Position(new Vector3(0,5.83f,6.15f));
        Position(new Vector3(-2.96f,5.83f,9.32f));
        yield return Until(()=>Director.Has("n4.patrol.done"),"Residential patrol",20);
        Check(Status("n4.patrol")==PhoneManagementData.TaskStatus.Completed,
            "The corridor and stairwell patrol is completed");
        Position(new Vector3(0,11.64f,7.35f));
        yield return Until(()=>Director.Has("n4.board.altered"),"Whiteboard changes",30);
        Position(new Vector3(-4.05f,.05f,3.1f));
        yield return Until(()=>Director.Has("n4.call.ringing"),"02:13 maintenance call",35);
        var telephone=UnityEngine.Object.FindFirstObjectByType<NarrativeTelephone>();
        yield return ChapterUseObject(telephone,"Answer maintenance call");
        yield return WaitChapterSignal("n4.call.done",90);
        Position(new Vector3(-1.76f,11.63f,5.05f));
        yield return Until(()=>Director.Has("n4.503.choice.seen"),"Room 503 decision",25);
        yield return ChapterUse("Leave the protective materials in place");
        yield return WaitChapterSignal("n4.yuri.missing",100);
        Check(Director.Has("n4.refused"),"Aki refuses the forged cleaning request");
        Position(new Vector3(-4.05f,.05f,3.1f));
        yield return WaitChapterSignal("n4.denial.done",95);
        yield return WaitStep("report",60);
        Phone.SetOpen(true);Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Records);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();
        report.ShowReport();
        report.reportInput.text="Inspected the leak, restored power in B1, checked 402, and spoke to Mrs. Sato and Yuri. I refused the unconfirmed request about Room 503. Yuri is missing.";
        report.SubmitReport();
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
}
