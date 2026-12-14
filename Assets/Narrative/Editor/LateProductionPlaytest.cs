using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class NightOnePlaytest
{
    static IEnumerator RunLateProduction()
    {
        yield return Until(()=>Director!=null&&Director.state!=null,"Production director",60);
        if(float.TryParse(Environment.GetEnvironmentVariable("ELEVATOR_LATE_TEST_SPEED"),out float speed))
            Time.timeScale=Mathf.Clamp(speed,1,2.5f);
        int first=int.TryParse(Environment.GetEnvironmentVariable("ELEVATOR_CHAPTER_START"),out int value)?value:5;
        int last=int.TryParse(Environment.GetEnvironmentVariable("ELEVATOR_LATE_TEST_END"),out int end)?Mathf.Clamp(end,first,7):7;
        Check(GameProgress.TryRead(out var progress)&&progress.currentNight==first&&progress.highestCompletedNight==first-1,
            "Isolated save begins at the requested unlocked chapter");
        Director.StartNight(first);
        for(int night=first;night<=last;night++)
        {
            yield return ArriveForLateShift(night);
            if(night==5)yield return WorkNightFive();
            if(night==6)yield return WorkNightSix();
            if(night==7)yield return WorkNightSeven();
            yield return FileLateReport(night);
            if(night==7)
            {
                Time.timeScale=1;
                yield return WaitStep("emergency",30);
                yield return Until(()=>Director.Has("n7.protection.failed"),"Protection fails during the ordinary closeout",20);
                yield return CompleteFinalEscape();
            }
            yield return WaitStep("leave",30);
            yield return UseLateEntrance("Alley");
            yield return WaitStep("home",55);
            if(night<7)Position(new Vector3(0,.05f,-1));
            else
            {
                yield return Until(()=>!GameTransitions.Busy&&!InteractionScanner.Active.cutscenePlaying,
                    "The final alley transition returns player control",25);
                Check(Director.DevelopmentThreatMode is not (null or "None"),
                    "The building pursuer remains active after the alley handoff");
                yield return WalkLatePath(new Vector3(22,.05f,58),new Vector3(11,.05f,58),new Vector3(0,.05f,58),
                    new Vector3(0,.05f,44),new Vector3(0,.05f,29),new Vector3(0,.05f,15),new Vector3(0,.05f,.4f));
                yield return Until(()=>Director.Has("n7.replacement.arrived"),"A physical replacement appears at the real exit",35);
                Check(Director.state.messages.Any(message=>message.id=="n7.payment"&&message.body.Contains("¥350,000")),
                    "The full contract amount arrives in the finale");
            }
            int completed=night;
            yield return Until(()=>GameProgress.TryRead(out var saved)&&saved.highestCompletedNight==completed,
                "Night "+night+" saved through the production ending",60);
            if(completed<7)
            {
                yield return Until(()=>Director.state?.night==completed+1&&Director.CurrentId=="arrival"&&!GameTransitions.Busy,
                    "Enter the next night through the production ending",65);
                Check(GameProgress.TryRead(out var next)&&next.currentNight==completed+1,
                    "Night "+(completed+1)+" opens with the previous shift completed");
            }
            Debug.Log("LATE PRODUCTION COMPLETED NIGHT "+night);
        }
        if(last<7)yield break;
        yield return Until(()=>SceneManager.GetActiveScene().name==GameShell.TitleScene,"Final transition to title",35);
        Check(GameProgress.TryRead(out var ending)&&ending.gameCompleted&&ending.highestCompletedNight==7,
            "The production finale saves campaign completion");
    }

    static IEnumerator ArriveForLateShift(int night)
    {
        yield return Until(()=>Director?.state?.night==night&&SceneManager.GetActiveScene().name=="Alley"&&
            Director.CurrentId=="arrival"&&!GameTransitions.Busy&&InteractionScanner.Active!=null,
            "Night "+night+" arrival",90);
        yield return Until(()=>!Director.Opening,"Night "+night+" introduction ends",50);
        Check(!Director.IsDevelopmentPreview,"Night "+night+" uses the production story path");
        yield return UseLateEntrance("Apartment");
        yield return WaitStep("begin",60);
        yield return Until(()=>!GameTransitions.Busy&&InteractionScanner.Active!=null&&!InteractionScanner.Active.cutscenePlaying,
            "The apartment entrance transition restores input",25);
        yield return .25f;
        var board=UnityEngine.Object.FindFirstObjectByType<ShiftWhiteboard>();
        yield return ChapterUseObject(board,"Night "+night+" physical whiteboard");
        Check(Director.Has(ShiftWhiteboard.ReadSignal),"The physical board emits its reading signal");
        var utility=GameObject.Find("Electrical Room").GetComponentInChildren<MaintenanceDoor>();
        Use(utility,new Vector3(-1.3f,.05f,7.2f));
        yield return .44f;
        var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(k=>k.keyId=="Management");
        Use(key,new Vector3(-3.65f,.05f,7.35f));
        Use(Director.Binding("office.door").door,new Vector3(-1.1f,.05f,5.75f));
        yield return .5f;
        Position(new Vector3(-4.08f,.05f,3.35f));
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Regulations);
        string[] displayed=Phone.applications.pages.Single(p=>p.page==PhoneApplications.Page.Regulations)
            .root.GetComponentsInChildren<UnityEngine.UI.Text>().Select(t=>t.text).ToArray();
        foreach(var rule in NightRegulations.For(night))
            Check(displayed.Contains(rule.text),"Night "+night+" phone regulation: "+rule.title);
        Phone.applications.Open(PhoneApplications.Page.Management);
        Phone.GetComponent<PhoneNarrativeBridge>().beginButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Phone.SetOpen(false);
        yield return WaitStep("work",25);
    }

    static IEnumerator WorkNightFive()
    {
        yield return ChapterUse("Review the storm damage note");
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        Position(lift.cabin.TransformPoint(new Vector3(0,.054f,.80f)));
        UseFromHere(FloorButton(lift,6));
        yield return Until(()=>Director.Has("n5.lift.walked")&&lift.DoorsReady(6),"The lift stops floor by floor on the way to 6F",65);
        Check(Enumerable.Range(2,5).All(floor=>Director.Has("n5.lift.stop."+floor)),
            "The 6F request records every stop along the route");
        yield return Until(()=>Director.Has("n5.guard.done"),"Optional guard is safely ignored",22);
        yield return LateRide(lift,1);
        yield return Until(()=>Director.Has("n5.b2.ended"),"Production B2 ride completes",20);
        yield return Until(()=>lift.DoorsReady(1),"B2 leaves a usable lift",15);
        UseFromHere(FloorButton(lift,5));
        double deadline=EditorApplication.timeSinceStartup+26;
        while(!(Director.DevelopmentStage=="Stop between floors"&&FloorButton(lift,3).CanInteract(InteractionScanner.Active)))
        {
            if(lift.DoorsReady(5)||EditorApplication.timeSinceStartup>=deadline)
                throw new Exception("The elevator reached its destination without the Night 5 emergency. Last stage: "+Director.DevelopmentStage);
            yield return null;
        }
        passed.Add("The emergency begins before the next landing");
        UseFromHere(FloorButton(lift,3));
        yield return LateTurns(3);
        yield return Until(()=>Director.Has("n5.rotation.ended")&&lift.DoorsReady(5),"Night 5 emergency resumes travel",26);
        yield return KnockLate("503");
        yield return Until(()=>Director.Has("n5.welfare.done"),"Yuri's door can be checked by knocking",15);
        yield return ChapterUse("Open vacant Room 502");
        var sill=GameObject.Find("502 Doorway - Vacant").transform.position;
        var outside=new Vector3(.85f,sill.y+.05f,sill.z);
        Position(outside);
        yield return 1f;
        yield return WalkLateMarks(new[]{new Vector3(3.28f,outside.y,outside.z)});
        var belongings=ChapterTarget("Examine the belongings in Room 502");
        Check(belongings!=null,"The belongings are available after walking into Room 502");
        var player=InteractionScanner.Active;
        var bag=belongings.GetComponent<BoxCollider>().bounds.center;
        var view=new Ray(player.eyes.transform.position,bag-player.eyes.transform.position);
        Check(Application.isBatchMode?player.TryInteractInBatchTest(view):player.TryInteract(view),
            "The player can examine the bag from inside Room 502");
        yield return WalkLateMarks(new[]{outside});
        yield return WaitChapterSignal("n5.502.payoff",35);
        Position(new Vector3(0,11.64f,6.37f));
        var scan=InteractionScanner.Active;
        yield return Until(()=>GameObject.Find("Room 000 camera-only doorway")!=null,"Night 5 phone doorway",28);
        var doorway=GameObject.Find("Room 000 camera-only doorway").transform;
        var sight=doorway.position+Vector3.up*1.17f-scan.eyes.transform.position;
        scan.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(sight,Vector3.up));
        scan.eyes.transform.rotation=Quaternion.LookRotation(sight);
        scan.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Residents);
        Check(Phone.applications.CurrentPage==PhoneApplications.Page.Residents,"Residents follows the real welfare check");
        Phone.applications.Open(PhoneApplications.Page.Camera);
        var camera=Phone.GetComponent<PhoneCameraApp>();
        yield return Until(()=>camera.IsLive,"Night 5 phone camera can frame Room 000",10);
        camera.RequestCapture();
        yield return Until(()=>Director.Has("n5.doorway.photographed"),"The real phone shutter captures Room 000",10);
        Phone.SetOpen(false);
        yield return Until(()=>Director.Has("n5.doorway.physical"),"Room 000 stays after the phone is lowered",10);
        Check(Director.Has("photo.evidence.n5.anomaly"),"The photograph is attached to the Night 5 task");
        Position(new Vector3(0,11.64f,doorway.position.z-6.5f));
        yield return Until(()=>Director.Has("n5.doorway.done"),"Refusing the Room 000 lure is safe",20);
        yield return KnockLate("201");
        yield return WaitChapterSignal("n5.sato.done",45);
        yield return ChapterUse("Lay Mrs. Sato's salt outside the office");
        yield return ChapterUse("Attach Mrs. Sato's paper charm");
        Check(Director.Has("n5.office.protected")&&!Director.Has("n5.basement.ended"),
            "The real protection assignment completes while ignoring the false basement order");
        var salt=GameObject.Find("Security office protection line");
        if(salt==null)throw new Exception("The completed office salt line is missing");
        var saltPoint=salt.transform.position;
        yield return PhotographLateEvidence("n5.protection",saltPoint+new Vector3(.99f,0,.15f),saltPoint+Vector3.up*.025f);
        yield return WalkCorridor(3);
        yield return WalkCorridor(5);
        yield return PhotographLateEvidence("n5.lift",new Vector3(-.35f,5.85f,9.52f),ThirdFloorStair()+Vector3.up*.92f);
        yield return WaitChapterSignal("n5.404.report",20);
        yield return OpenLateRoom("404");
        Position(new Vector3(3.30f,8.74f,5.37f));
        yield return Until(()=>GameObject.Find("Room 404 damage")!=null,"The actual Room 404 damage is available",19);
        yield return PhotographLateEvidence("n5.404",new Vector3(3.55f,8.74f,5.83f),GameObject.Find("Room 404 damage").transform.position);
        yield return WaitChapterSignal("n5.404.evidence",15);
        Check(Status("n5.404")==PhoneManagementData.TaskStatus.Completed,"A real photo of the 404 ceiling completes the assignment");
        yield return OpenLateRoom("306");
        Position(new Vector3(3.80f,5.84f,8.25f));
        yield return Until(()=>GameObject.Find("Washer photographic anomaly")!=null,"The unplugged washer runs in 306",25);
        var washer=GameObject.Find("Washer photographic anomaly").transform;
        yield return PhotographLateEvidence("n5.306",new Vector3(3.84f,5.84f,8.27f),washer.position);
        yield return .5f;
        var maintenanceKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(key=>key.keyId=="Maintenance"&&key.allowReturn);
        yield return WaitChapterSignal("n5.basement.assigned",20);
        yield return ChapterUseObject(maintenanceKey,"the maintenance key");
        var basementDoor=UnityEngine.Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None)
            .Single(door=>door.basementAccess!=null);
        Use(basementDoor,new Vector3(-3.05f,-2.85f,9.55f));
        yield return Until(()=>basementDoor.open,"The borrowed maintenance key opens the B1 access door",10);
        yield return ChapterUse("Inspect the basement equipment");
        yield return ChapterUse("Inspect the B1 booster pumps");
        var pumps=GameObject.Find("Twin Booster Pumps").transform;
        yield return PhotographLateEvidence("n5.basement",pumps.position+Vector3.back*1.95f+Vector3.up*.045f,
            pumps.position+Vector3.up*.60f);
        Check(Status("n5.basement")==PhoneManagementData.TaskStatus.InProgress,
            "Both pumps are photographed, with the return to 1F still pending");
        Position(new Vector3(0,-2.85f,6.8f));
        yield return Until(()=>Director.DevelopmentStage=="Something in the basement","B1 chase starts on leaving the pump room",18);
        yield return WalkLateMarks(new[]{new Vector3(0,-2.85f,9.56f),new Vector3(-2.94f,-2.85f,9.56f),
            new Vector3(-4.68f,-2.85f,9.56f),new Vector3(-4.68f,-1.40f,13.05f),
            new Vector3(-2.94f,-1.40f,13.05f),new Vector3(-2.94f,.05f,9.56f)});
        yield return WaitChapterSignal("n5.basement.returned",20);
        Check(Director.Has("n5.basement.ended")&&Status("n5.basement")==PhoneManagementData.TaskStatus.Completed,
            "Aki escapes up the actual B1 stairs and finishes the pump assignment");
    }

    static IEnumerator OpenLateRoom(string number)
    {
        var room=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .Single(item=>item.roomNumber==number);
        var approach=room.transform.position+Vector3.left*1.15f+Vector3.up*.045f;
        if(room.gate!=null&&!room.gate.open)
        {
            Use(room.gate,approach);
            yield return Until(()=>room.gate.open,"Room "+number+" gate opens",12);
            yield return Until(()=>Quaternion.Angle(room.gate.leaf.localRotation,Quaternion.identity)>80,"Room "+number+" gate clears the doorway",10);
        }
        Use(room,approach);
        yield return Until(()=>room.entrance.open,"Room "+number+" opens through its physical door",12);
        yield return Until(()=>Quaternion.Angle(room.entrance.leaf.localRotation,Quaternion.identity)>70,"Room "+number+" door clears the doorway",10);
    }

    static IEnumerator WorkNightSix()
    {
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        Position(lift.cabin.TransformPoint(new Vector3(0,.054f,.80f)));
        yield return Until(()=>Director.DevelopmentStage=="Six turns before selecting a floor","Night 6 entry ritual",12);
        yield return LateTurns(6);
        yield return Until(()=>Director.Has("n6.entry.done"),"Six turns qualify",12);
        UseFromHere(FloorButton(lift,5));
        yield return Until(()=>Director.DevelopmentStage=="Face the mirror","Separate mirror emergency",24);
        var mirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
        var scan=InteractionScanner.Active;
        Vector3 direction=mirror.transform.position-scan.eyes.transform.position;
        scan.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,Vector3.up));
        scan.eyes.transform.rotation=Quaternion.LookRotation(direction);
        scan.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return Until(()=>Director.Has("n6.mirror.done")&&lift.DoorsReady(5),"Mirror procedure resumes the lift",30);
        var yuriDoor=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .Single(item=>item.roomNumber=="503").transform;
        yield return PhotographLateEvidence("n6.patrol",new Vector3(-.30f,11.64f,5.05f),yuriDoor.position+Vector3.up*.9f);
        yield return ChapterUse("Inspect the corridor outside 503");
        yield return Until(()=>Director.Has("n6.patrol.checked"),"Upper corridor check registers",15);
        // Leave the upper corridor after the inspection. Waiting for capture range tests the failure route.
        Position(new Vector3(-4.08f,.05f,3.35f));
        var reception=UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>();
        var officeArea=Director.Binding("office.zone")?.GetComponent<NarrativeSignalZone>();
        Check(officeArea?.Contains(scan.transform)==true,"Aki reaches the protected office for the window encounter");
        var glass=GameObject.Find("Reception Glass").GetComponent<Renderer>().bounds.center;
        AimAtWindow(glass);
        double revealDeadline=EditorApplication.timeSinceStartup+36;
        GameObject apparition=null;
        while((apparition=GameObject.Find("Hasshaku-sama · office window"))==null)
        {
            if(Director.FatalSequenceActive||EditorApplication.timeSinceStartup>revealDeadline)
                throw new Exception($"Office window encounter stalled (stage {Director.DevelopmentStage}, "+
                    $"threat {Director.DevelopmentThreatMode}, dialogue {Director.Dialogue.CurrentId}, "+
                    $"fatal sequence {Director.FatalSequenceActive}, beat {Director.CurrentId}, "+
                    $"protected {officeArea?.Contains(scan.transform)}, position {scan.transform.position})");
            yield return null;
        }
        Check(reception.Current?.id!="nakamura","Nakamura has not begun moving out during the office window event");
        var face=apparition.GetComponentsInChildren<Transform>(true).FirstOrDefault(item=>item.name=="DEF_Head");
        while(apparition!=null&&!Director.Has("n6.window.seen")&&EditorApplication.timeSinceStartup<revealDeadline)
        {
            AimAtWindow(face!=null?face.position:glass);
            yield return null;
        }
        yield return Until(()=>Director.Has("n6.window.seen"),"Safety and the off-duty window reveal",25);
        Check(!Director.FatalSequenceActive,"Reaching the protected office ends immediate danger");
        yield return ChapterUse("Inspect the office salt and paper charms");
        var officeSalt=GameObject.Find("Security office protection line").transform.position;
        yield return PhotographLateEvidence("n6.office",officeSalt+new Vector3(.99f,0,.15f),
            officeSalt+Vector3.up*.025f);
        yield return ChapterUse("Inspect the stairwell light");
        yield return WalkCorridor(2);
        yield return WalkCorridor(6);
        yield return ChapterUse("Inspect the former guard's box");
        Director.Presentation.Close();
        Position(new Vector3(-4.08f,.05f,3.35f));
        var officeZone=Director.Binding("office.zone")?.GetComponent<NarrativeSignalZone>();
        Check(officeZone?.Contains(scan.transform)==true,"Aki waits for Nakamura inside the protected office");
        yield return Until(()=>reception?.Current is { id:"nakamura",phase:OfficeNpcPhase.AtDesk }||Director.Has("n6.nakamura.departed"),
            "Nakamura reaches reception on his own schedule",80);
        Check(GameObject.Find("Hasshaku-sama · office window")==null,"Nakamura's farewell is separate from the window apparition");
        yield return Until(()=>Director.Dialogue.Has("n6.nakamura.farewell")||Director.Has("n6.nakamura.departed"),
            "Nakamura starts the farewell when Aki is at reception",25);
        yield return Until(()=>reception.Current?.finalConversationFinished==true||Director.Has("n6.nakamura.departed")||
            Director.FatalSequenceActive,
            "Nakamura delivers the full farewell",80);
        Check(!Director.FatalSequenceActive,"The farewell stays safe inside the protected office");
        yield return Until(()=>Director.Has("n6.nakamura.departed"),"Nakamura takes the physical lobby exit",35);
        Phone.SetOpen(false);
        if(!Director.Has("n6.ito.false"))
        {
            yield return Until(()=>Director.Has("n6.ito.at.landing"),"The visitor comes through the entrance and rides the lift to 4F",65);
            var liftApproach=new Vector3(.17f,8.74f,6.36f);
            yield return Until(()=>
            {
                var monster=GameObject.Find("Hasshaku-sama · hallway");
                return monster==null||Mathf.Abs(monster.transform.position.y-liftApproach.y)>2.25f;
            },"Wait under office protection until the live patrol leaves the fourth floor",65);
            Position(liftApproach);
            yield return Until(()=>Director.Dialogue.Has("n6.ito.recognize")||Director.Has("n6.ito.false")||Director.FatalSequenceActive,
                "Approaching the fourth-floor lift starts the false visitor encounter",24);
            var body=scan.GetComponent<CharacterController>();
            for(int step=0;step<12&&!Director.FatalSequenceActive;step++)
            {
                body.Move(Vector3.back*.09f);
                yield return .035f;
            }
            if(!Director.FatalSequenceActive)Position(new Vector3(-4.08f,.05f,3.35f));
            yield return Until(()=>Director.Has("n6.ito.false")||Director.FatalSequenceActive,
                "The false visitor encounter resolves after Aki withdraws to the protected office",42);
            Check(!Director.FatalSequenceActive,"The false visitor was investigated without entering capture range (Aki "+
                scan.transform.position+", threat "+Director.DevelopmentThreatMode+", death "+Director.CurrentDeathSequence+")");
        }
        yield return OpenLateRoom("404");
        var investigator=InteractionScanner.Active;
        Phone.SetOpen(false);
        Position(new Vector3(2.62f,8.74f,4.95f));
        var ceiling=new Vector3(3.20f,11.30f,5.55f)-investigator.eyes.transform.position;
        investigator.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(ceiling,Vector3.up));
        investigator.eyes.transform.rotation=Quaternion.LookRotation(ceiling);
        investigator.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        yield return WaitChapterSignal("n6.404.reveal",45);
        Check(StoryDirector.Value(Director.state.tasks,"n6.404","")==nameof(PhoneManagementData.TaskStatus.Completed)&&
            !Director.Has("photo.evidence.n6.404"),"Investigating the scraping completes Room 404 without another photo");
        Position(ReceptionIntercomApproach);
        var crt=UnityEngine.Object.FindObjectsByType<CctvMonitor>(FindObjectsSortMode.None).First(item=>item.Powered);
        for(int attempt=0;attempt<3&&!Director.Has("n6.cctv.done");attempt++)
        {
            yield return ChapterUseObject(crt,"review the CRT footage");
            yield return 4f;
        }
        yield return Until(()=>Director.Has("n6.cctv.done"),"The surveillance investigation completes",28);

        void AimAtWindow(Vector3 point)
        {
            var sight=point-scan.eyes.transform.position;
            scan.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(sight,Vector3.up));
            scan.eyes.transform.rotation=Quaternion.LookRotation(sight);
            scan.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
        }
    }

    static IEnumerator WorkNightSeven()
    {
        yield return ChapterUse("Inspect the 3F stair landing");
        yield return Until(()=>Director.Has("n7.landing.checked"),"3F landing registers",20);
        yield return KnockLate("201");
        yield return WaitChapterSignal("n7.sato.done",36);
        Check(Status("n7.sato")==PhoneManagementData.TaskStatus.Completed,"Sato's real doorway conversation completes the final welfare check");
        var deskMonitor=UnityEngine.Object.FindObjectsByType<CctvMonitor>(FindObjectsSortMode.None).First(item=>item.Powered);
        yield return ChapterUseObject(deskMonitor,"check CCTV at the security desk");
        Check(Director.Has("n7.desk.checked"),"The live desk monitor records its half of the surveillance check");
        Position(new Vector3(-4.08f,.05f,3.35f));
        Phone.SetOpen(true);
        Phone.applications.Open(PhoneApplications.Page.Surveillance);
        var security=Phone.applications.pages.Single(p=>p.page==PhoneApplications.Page.Surveillance).root;
        var picture=security.transform.Find("Captured Photo").GetComponent<UnityEngine.UI.RawImage>();
        yield return Until(()=>picture.texture!=null&&Director.Has("n7.remote.checked")&&
            Status("n7.record")==PhoneManagementData.TaskStatus.Completed,
            "A live feed renders in Surveillance and completes the work assignment",22);
        var first=picture.texture;
        security.transform.Find("Next Photo").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return Until(()=>picture.texture!=null&&picture.texture!=first,"Phone changes the live camera",14);
        Phone.SetOpen(false);
        yield return PhotographLateEvidence("n7.landing",new Vector3(-.35f,5.85f,9.52f),ThirdFloorStair()+Vector3.up*.92f);
        var salt=GameObject.Find("Security office protection line");
        Check(salt!=null,"The protected office has an actual salt line to photograph");
        Vector3 line=salt.transform.position;
        yield return PhotographLateEvidence("n7.protection",line+new Vector3(.99f,0,.15f),line+Vector3.up*.025f);
        var room404=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .Single(item=>item.roomNumber=="404");
        if(room404.locked||room404.gate?.locked==true)
        {
            var key404=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
                .First(item=>item.allowReturn&&item.keyId==room404.requiredKeyId);
            yield return ChapterUseObject(key404,"borrow the Room 404 key");
        }
        yield return OpenLateRoom("404");
        Position(new Vector3(2.62f,8.74f,4.95f));
        yield return ChapterUse("Inspect the ceiling damage in 404",floorHeight:8.74f);
        var damage=GameObject.Find("Room 404 damage").transform.position;
        yield return PhotographLateEvidence("n7.vacant",new Vector3(2.62f,8.74f,4.95f),damage);
        yield return ChapterUse("Check vacant Room 502");
        yield return ChapterUse("Check vacant Room 601");
        yield return Until(()=>Director.Has("n7.room601.voice"),"The reported presence behind 601 is investigated",38);
    }

    static IEnumerator CompleteFinalEscape()
    {
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        yield return WalkLateMarks(new[]{new Vector3(-3.53f,.05f,5.67f),new Vector3(-.95f,.05f,5.67f),
            new Vector3(0,.05f,6.4f)});
        Position(lift.cabin.TransformPoint(new Vector3(0,.054f,.80f)));
        yield return LateRide(lift,6);
        yield return OpenLateRoom("602");
        yield return ChapterUse("Take the entrance override key");
        Check(Director.Has("n7.escape.key"),"The physical key in Room 602 is collected");
        Position(lift.cabin.TransformPoint(new Vector3(0,.054f,.80f)));
        UseFromHere(FloorButton(lift,1));
        yield return Until(()=>Director.Has("n7.escape.interrupted")&&lift.DoorsReady(3),
            "The descending lift stops at 3F during the escape",32);
        Position(new Vector3(0,5.85f,8.95f));
        yield return Until(()=>Director.Has("n7.escape.descent"),"Leaving the cabin enables the stair descent",10);
        Position(new Vector3(0,.05f,8.95f));
        yield return WalkLatePath(new Vector3(0,.05f,5.1f),new Vector3(0,.05f,1.65f));
        yield return ChapterUse("Use the entrance override key");
        Check(Director.Has("n7.escape.ready"),"The mechanical release unlocks the final exit");
    }

    static Vector3 ThirdFloorStair()
    {
        float height=UnityEngine.Object.FindFirstObjectByType<ElevatorController>().Landing(3).position.y;
        return UnityEngine.Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None)
            .Where(door=>door.name=="Stairwell Door").OrderBy(door=>Mathf.Abs(door.transform.position.y-height))
            .First().transform.position;
    }

    static IEnumerator PhotographLateEvidence(string task,Vector3 position,Vector3 at)
    {
        var battery=Phone.GetComponent<PhoneBattery>();
        if(!battery.CanUse)
        {
            var station=UnityEngine.Object.FindFirstObjectByType<PhoneChargingStation>();
            if(PhoneBattery.IsDocked)yield return ChapterUseObject(station,"collect the phone");
            if(!battery.CanUse)
            {
                yield return ChapterUseObject(station,"put the phone on its charger");
                yield return Until(()=>battery.Charge>5,"The desktop charger restores enough battery for evidence",45);
                yield return ChapterUseObject(station,"collect the charged phone");
            }
        }
        string signal="photo.evidence."+task;
        var views=task=="n7.protection"?new[]{position,position+new Vector3(-.27f,0,.08f),
            position+new Vector3(.24f,0,-.40f)}:new[]{position};
        foreach(var view in views)
        {
            Position(view);
            var player=InteractionScanner.Active;
            var sight=at-player.eyes.transform.position;
            player.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(sight,Vector3.up));
            player.eyes.transform.rotation=Quaternion.LookRotation(sight);
            player.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
            var camera=Phone.GetComponent<PhoneCameraApp>();
            double until=EditorApplication.timeSinceStartup+16;
            while(!camera.IsLive||camera.ViewCamera==null)
            {
                if(Director.FatalSequenceActive||EditorApplication.timeSinceStartup>=until)
                    throw new Exception($"Camera unavailable for {task}: {Director.DevelopmentStage}, phone {Phone.IsOpen}, {battery.Percentage}%, page {Phone.applications.CurrentPage}, document {player.documentOpen}, cutscene {player.cutscenePlaying}");
                if(!Phone.IsOpen)Phone.SetOpen(true);
                if(Phone.IsOpen&&Phone.applications.CurrentPage!=PhoneApplications.Page.Camera)
                    Phone.applications.Open(PhoneApplications.Page.Camera);
                yield return null;
            }
            yield return .30f;
            var rear=camera.ViewCamera.transform;
            var correction=Quaternion.FromToRotation(rear.forward,at-rear.position);
            var corrected=correction*player.eyes.transform.forward;
            player.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(corrected,Vector3.up));
            player.eyes.transform.rotation=Quaternion.LookRotation(corrected);
            player.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
            yield return .30f;
            camera.RequestCapture();
            yield return .48f;
            if(Director.Has(signal))break;
            var blockers=Physics.RaycastAll(rear.position,(at-rear.position).normalized,Vector3.Distance(rear.position,at),
                camera.ViewCamera.cullingMask,QueryTriggerInteraction.Ignore).OrderBy(hit=>hit.distance)
                .Where(hit=>!hit.transform.IsChildOf(player.transform)).Select(hit=>hit.transform.name);
            Debug.Log($"Evidence retry {task}: lens {rear.position:F2}, subject {at:F2}, screen {camera.ViewCamera.WorldToViewportPoint(at):F2}, " +
                $"stage {Director.DevelopmentStage}, blockers {string.Join(", ",blockers)}");
        }
        yield return Until(()=>Director.Has(signal),"Report evidence captured for "+task,10);
        Phone.SetOpen(false);
    }

    static IEnumerator LateRide(ElevatorController lift,int floor)
    {
        UseFromHere(FloorButton(lift,floor));
        yield return Until(()=>lift.DoorsReady(floor),"Real elevator opens on "+floor+"F",26);
        yield return .15f;
    }

    static ElevatorButton FloorButton(ElevatorController lift,int floor)=>lift.cabin.GetComponentsInChildren<ElevatorButton>()
        .Single(button=>button.action==ElevatorButton.Action.Floor&&button.floor==floor);

    static IEnumerator LateTurns(int count)
    {
        if(GameOptions.Current.avoidRequiredSpins){yield return 6.6f;yield break;}
        var avatar=InteractionScanner.Active.transform;
        for(int turn=0;turn<count*8+2;turn++){avatar.Rotate(0,45,0);yield return .075f;}
    }

    static IEnumerator KnockLate(string room)
    {
        KnockAtRoom(room);
        yield return .35f;
    }

    static IEnumerator FileLateReport(int night)
    {
        var unfinished=Director.definition.management.assignments.Where(item=>item.requiredForCloseout&&
            Status(item.id) is not (PhoneManagementData.TaskStatus.Completed or PhoneManagementData.TaskStatus.Reported))
            .Select(item=>item.title).ToArray();
        Check(unfinished.Length==0,unfinished.Length==0?$"Every required Night {night} assignment is complete":
            $"Night {night} still needs {string.Join(", ",unfinished)}");
        foreach(var key in UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .Where(item=>item.allowReturn&&BuildingKeys.IsCollected(item.keyId)))
            yield return ChapterUseObject(key,"return the "+key.keyId+" key");
        Position(new Vector3(-4.08f,.05f,3.35f));
        yield return WaitStep("report",40);
        Phone.SetOpen(true);
        Phone.presentation.Tick(1);
        Phone.applications.Open(PhoneApplications.Page.Records);
        var report=Phone.GetComponent<PhoneNarrativeBridge>();
        report.ShowReport();
        Check(report.reportForm.activeInHierarchy,"Night "+night+" report opens in Records");
        report.reportInput.text="Completed the assigned checks and recorded the unusual activity for management.";
        report.reportForm.GetComponentsInChildren<PhoneNavigationButton>(true)
            .Single(item=>item.action==PhoneNavigationButton.Action.SubmitReport).Activate();
        Phone.SetOpen(false);
        Check(!string.IsNullOrWhiteSpace(Director.state.report),"Night "+night+" accepted a submitted report. "+Director.ShiftCloseoutBlocker());
        yield return null;
    }

    static IEnumerator UseLateEntrance(string destination)
    {
        var exit=UnityEngine.Object.FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None)
            .First(item=>item.destination==destination);
        yield return ChapterUseObject(exit,destination+" building entrance",EditorApplication.timeSinceStartup+18);
    }

    static IEnumerator WalkLatePath(params Vector3[] marks)
    {
        yield return WalkLateMarks(marks,requireFinalThreat:true);
    }

    static IEnumerator WalkLateMarks(Vector3[] marks,bool requireFinalThreat=false)
    {
        var walker=InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>();
        bool threatActive=false;
        foreach(var mark in marks)
        {
            double until=EditorApplication.timeSinceStartup+9;
            while(Vector3.ProjectOnPlane(mark-walker.transform.position,Vector3.up).magnitude>.22f)
            {
                if(Director.FatalSequenceActive)
                    throw new Exception($"Aki was captured at {walker.transform.position} on the way to {mark}");
                if(EditorApplication.timeSinceStartup>until)
                    throw new Exception("Physical walk blocked from "+walker.transform.position+" toward "+mark);
                var direction=Vector3.ProjectOnPlane(mark-walker.transform.position,Vector3.up);
                walker.transform.rotation=Quaternion.LookRotation(direction);
                threatActive|=Director.DevelopmentThreatMode!="None";
                walker.Step(Vector2.up,Time.deltaTime,true);
                yield return null;
            }
        }
        Check(!Director.FatalSequenceActive,"The physical escape route remains survivable");
        if(requireFinalThreat)Check(threatActive,"The final threat becomes active during the escape");
    }
}
