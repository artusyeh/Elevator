using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class NightOnePlaytest
{
    static IEnumerator RunRoomTaskChecks()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null&&!GameTransitions.Busy,"Room task test startup",60);
        string save=GameProgress.TryRead(out var before)?JsonUtility.ToJson(before):null;
        Check(Director.StartDevelopmentPreview(3,"N3-15",0,0,"work"),"Load isolated packing checkpoint");
        yield return Until(()=>Director.state.night==3&&ChapterTarget("Sort and pack the former guard's belongings")!=null&&!GameTransitions.Busy,"Packing checkpoint",45);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Packing handover",30);
        yield return ChapterUse("Sort and pack the former guard's belongings");
        Check(Director.Has("n3.storage.packed")&&!Director.Has("n3.storage.done"),"Packing does not falsely finish delivery");
        yield return .2f;
        yield return PickUpAndDeliverStorageBox();
        yield return .2f;
        Check(Status("n3.storage")==PhoneManagementData.TaskStatus.Completed,"Room 602 interior drop-off completes the task");
        var box=GameObject.Find("Former guard's packed belongings");
        Check(box!=null&&box.GetComponentsInChildren<Renderer>().Any(r=>r.enabled),"Packed box is visible inside the actual storage room");
        var bounds=box.GetComponentsInChildren<Renderer>()[0].bounds;
        Check(bounds.min.y>=14.49f&&bounds.max.x>3&&bounds.center.z>2,"The box is grounded inside Room 602");
        Check(ChapterTarget("Store the former guard's belongings")==null,"The completed drop-off cannot repeat");

        Check(Director.StartDevelopmentPreview(2,"N2-SATO",0,0,"work"),"Load isolated Room 201 work checkpoint");
        yield return Until(()=>Director.state.night==2&&InteractionScanner.Active!=null&&!GameTransitions.Busy&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment","Room 201 checkpoint",45);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Room 201 handover",30);
        UseRoomTaskFrom("Check the salt line",new Vector3(-.70f,2.95f,2.28f));
        Check(Status("n2.protection")==PhoneManagementData.TaskStatus.InProgress&&
            Status("n2.latch")!=PhoneManagementData.TaskStatus.Completed,"The salt inspection counts before the latch repair");
        var screwdriver=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(x=>x.keyId=="Screwdriver");
        yield return ChapterUseObject(screwdriver,"Utility-room screwdriver");
        Check(BuildingKeys.IsCollected("Screwdriver"),"The real utility-room screwdriver is collected");
        KnockAtRoom("201");
        yield return WaitChapterSignal("n2.sato.first.finished",100);
        yield return Until(()=>ChapterTarget("Inspect the latch")!=null,"Sato returns indoors",20);
        yield return 2f;
        UseRoomTaskFrom("Inspect the latch",new Vector3(-.70f,2.95f,2.28f));
        yield return .1f;
        UseRoomTaskFrom("Tighten the strike plate",new Vector3(-.70f,2.95f,2.28f));
        Check(Status("n2.latch")==PhoneManagementData.TaskStatus.Completed,"The closed-gate latch job completes through inspection and repair");
        yield return .2f;
        UseRoomTaskFrom("Check the paper charm",new Vector3(-.70f,2.95f,3.04f));
        Check(Status("n2.protection")==PhoneManagementData.TaskStatus.Completed,"Checking the real salt and charm completes the protection task");

        Check(Director.StartDevelopmentPreview(2,"N2-LATCH",0,0,"work"),"Load open-gate regression checkpoint");
        yield return Until(()=>ChapterTarget("Inspect the latch")!=null&&!GameTransitions.Busy,"Open-gate checkpoint",45);
        var roomKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None).First(x=>x.keyId=="Room 201");
        yield return ChapterUseObject(roomKey,"Room 201 key");
        var door=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None).Single(x=>x.roomNumber=="201");
        Use(door.gate,new Vector3(-.70f,2.95f,1.90f));
        yield return 1.5f;
        Check(door.gate.open,"Room 201 gate opens through its normal interaction");
        UseRoomTaskFrom("Inspect the latch",new Vector3(-.70f,2.95f,1.40f));
        yield return .1f;
        UseRoomTaskFrom("Tighten the strike plate",new Vector3(-.70f,2.95f,1.40f));
        Check(Status("n2.latch")==PhoneManagementData.TaskStatus.Completed,"Latch repair also works with the gate open");
        Check(save==(GameProgress.TryRead(out var after)?JsonUtility.ToJson(after):null),"Focused room tests preserve chapter save data");
    }

    static IEnumerator RunNightFourRepairRoutes()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null&&!GameTransitions.Busy,"Route test startup",60);
        foreach(bool refuse in new[]{true,false})
        {
            Check(Director.StartDevelopmentPreview(4,refuse?"N4-REFUSE":"N4-CLEAN",0,0,"work"),
                "Open the actual cleaning decision");
            yield return Until(()=>Director.state.night==4&&Director.Has("n4.call.done")&&!GameTransitions.Busy,"Decision is available",60);
            if(refuse)
            {
                float corruption=Director.state.corruption;
                UsePhoneTaskAction("n4.clean","Report suspicious request");
                Check(Director.Has("n4.refused")&&!Director.Has("n4.protection.0")&&!Director.Has("n4.protection.1")&&
                    !Director.Has("n4.protection.2")&&Mathf.Approximately(Director.state.corruption,corruption),
                    "Refusing through the phone records no removals and applies no corruption");
            }
            else
            {
                yield return ChapterUse("Remove the papers beside the window");
                yield return ChapterUse("Take down the entrance charm");
                yield return ChapterUse("Sweep away the protective salt");
                yield return WaitChapterSignal("n4.cleaned",15);
                Check(Director.Has("n4.protection.0")&&Director.Has("n4.protection.1")&&Director.Has("n4.protection.2"),
                    "The real removal interactions record all three objects independently");
            }
            Position(new Vector3(-.94f,11.64f,5.02f));
            yield return WaitChapterSignal("n4.yuri.missing",90);
            Position(new Vector3(-4.05f,.05f,3.10f));
            yield return WaitChapterSignal("n4.denial.done",95);
            var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
                .First(item=>item.keyId=="Stairwell"&&item.allowReturn);
            if(BuildingKeys.IsCollected(key.keyId))
                yield return ChapterUseObject(key,"Return the preview's stairwell key");
            yield return ChapterUseObject(key,"Borrow stairwell key");
            Check(BuildingKeys.IsCollected(key.keyId),"The stairwell key is actually borrowed");
            UsePhoneTaskAction("n4.report","File incident report");
            Check(Director.definition.management.assignments.Where(task=>task.requiredForCloseout)
                .All(task=>Status(task.id) is PhoneManagementData.TaskStatus.Completed or PhoneManagementData.TaskStatus.Reported),
                "Required assignments finish before the shift report");
            yield return WaitStep("report",25);
            Check(Director.ShiftCloseoutBlocker()?.Contains("Stairwell")==true&&!Director.TrySubmitReport("Night 4 incident summary."),
                "The shift report names and blocks on the borrowed stairwell key");
            yield return ChapterUseObject(key,"Return stairwell key");
            Position(new Vector3(-4.05f,.05f,3.10f));
            Check(Director.TrySubmitReport("Night 4 incident summary.")&&Director.Has("report.submitted"),
                "Returning the actual stairwell key allows submission on this branch");
        }
    }

    static IEnumerator RunNightFourPowerChecks()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null&&!GameTransitions.Busy,"Power test startup",60);
        Check(Director.StartDevelopmentPreview(4,"N4-SUPPLY",0,0,"work"),"Open the supply cabinet assignment");
        yield return ChapterUse("Inspect electrical supply",60);
        Check(Status("n4.supply")==PhoneManagementData.TaskStatus.Completed&&BuildingPower.MainSupply,
            "The physical cabinet completes inspection without cutting main power");
        Check(Director.StartDevelopmentPreview(4,"N4-07",6,0,"work"),"Open the actual elevator power failure sequence");
        yield return Until(()=>Director.state.night==4&&Director.Has("n4.restore.assigned")&&!GameTransitions.Busy,
            "Emergency recovery and supervisor breaker assignment",55);
        var lift=UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
        Check(!lift.HasPower&&!BuildingPower.MainSupply,"Main power and the lift remain unavailable after emergency recovery");
        var monitors=UnityEngine.Object.FindObjectsByType<CctvMonitor>(FindObjectsSortMode.None);
        Check(monitors.Length>0&&monitors.All(monitor=>!monitor.Powered),"Ordinary CCTV monitors lose power");
        var corridorLights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(light=>
            light.type!=LightType.Directional&&light.transform.position.y>3.3f&&Mathf.Abs(light.transform.position.x)<1.55f&&
            light.transform.position.z>1f&&light.transform.position.z<11.5f).ToArray();
        Check(corridorLights.Length>0&&corridorLights.All(light=>light.intensity==0||!light.enabled),
            "Residential corridors go dark during the outage");
        Phone.GetComponent<PhoneBattery>().SetCharge(0);
        Phone.SetFlashlight(true);
        Check(Phone.flashlight.IsOn,"Emergency reserve keeps the flashlight available without charging");
        var maintenanceKey=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(key=>key.allowReturn&&key.keyId=="Maintenance");
        var basementDoor=UnityEngine.Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None)
            .Single(door=>door.basementAccess!=null);
        Check(!basementDoor.CanInteract(InteractionScanner.Active),"The B1 access door requires the maintenance key");
        yield return ChapterUseObject(maintenanceKey,"Collect the B1 maintenance key");
        yield return ChapterUseObject(basementDoor,"Open the B1 stair door");
        Check(basementDoor.open,"The physical B1 door opens with the maintenance key");
        yield return 1.4f;
        Position(new Vector3(-2.94f,.05f,9.5f));
        var walker=InteractionScanner.Active.GetComponent<AlleyStudy.AlleyWalker>();
        foreach(var point in new[]{new Vector3(-2.94f,-1.45f,13.1f),new Vector3(-4.68f,-1.45f,13.1f),new Vector3(-4.68f,-2.9f,9.5f)})
        {
            for(int i=0;i<200;i++)
            {
                var direction=Vector3.ProjectOnPlane(point-walker.transform.position,Vector3.up);
                if(direction.magnitude<.095f)break;
                walker.transform.rotation=Quaternion.LookRotation(direction);
                walker.Step(Vector2.up,.025f,false);
            }
            Check(Vector3.Distance(point,walker.transform.position)<.28f,"Walk the actual B1 stairs to "+point);
        }
        yield return ChapterUse("Reset main breaker");
        Check(Status("n4.restore")==PhoneManagementData.TaskStatus.Completed&&lift.HasPower&&BuildingPower.MainSupply,
            "Resetting the physical breaker completes the task and restores elevator service");
        Check(monitors.Any(monitor=>monitor.Powered),"Resetting the main breaker restores CCTV service");
        yield return Until(()=>corridorLights.Any(light=>light.enabled&&light.intensity>0),
            "Some corridor lamps return after the restoration fade",20);
        float brightest=corridorLights.Where(light=>light.enabled).Max(light=>light.intensity);
        Check(brightest<1.5f,"Selected corridor lights return at reduced intensity (brightest "+brightest.ToString("0.00")+")");
    }

    static IEnumerator RunRoom404Checks()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null&&!GameTransitions.Busy,"Room 404 test startup",60);
        Check(Director.StartDevelopmentPreview(3,"N3-06",0,0,"work"),"Start the Room 404 complaint");
        yield return Until(()=>Director.state.night==3&&!GameTransitions.Busy&&ChapterTarget("Knock on Room 404")!=null,
            "Room 404 doorway and interaction are loaded",50);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Room 404 handover clears",30);
        KnockAtRoom("404");
        yield return WaitChapterSignal("n3.404.first",45);
        Check(Status("n3.noise")==PhoneManagementData.TaskStatus.InProgress,"The first conversation records partial progress");
        Position(new Vector3(0,8.75f,8.50f));
        yield return WaitChapterSignal("horror.complete.n3.infant",45);
        KnockAtRoom("404");
        yield return WaitChapterSignal("n3.404.done",45);
        Check(Status("n3.noise")==PhoneManagementData.TaskStatus.Completed,"The completed follow-up resolves the complaint");
    }

    static IEnumerator RunNightTwoTubeCheck()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null&&!GameTransitions.Busy,"5F fixture test startup",60);
        Check(Director.StartDevelopmentPreview(2,null,0,0,"work"),"Open Night 2 work without queuing a scare");
        yield return Until(()=>Director.state.night==2&&Director.Working&&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Apartment"&&!GameTransitions.Busy,"Night 2 corridor loaded",45);
        Position(new Vector3(.10f,11.65f,6.65f));
        yield return WaitChapterSignal("n2.tube.broken",35);
        Check(Director.FinishedWorkCount==0&&StoryDirector.Value(Director.state.requests,"N2-TUBE","")=="Open",
            "The actual 5F fixture bursts during an ordinary patrol without unrelated assignments");
    }

    static IEnumerator RunNightThreeCctvAfterRecord()
    {
        yield return Until(()=>Director!=null&&InteractionScanner.Active!=null&&!GameTransitions.Busy,"CCTV test startup",60);
        Check(Director.StartDevelopmentPreview(3,"N3-14",0,0,"work"),"Open the register before the CCTV checks");
        yield return Until(()=>Director.state.night==3&&Director.Has("n3.register.open")&&!GameTransitions.Busy,
            "Night 3 office interactions load",50);
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Office handover clears",35);
        var register=UnityEngine.Object.FindFirstObjectByType<VisitorRegisterBook>();
        Use(register,new Vector3(-4.08f,.05f,2.99f));
        Director.Presentation.Close();
        UsePhoneTaskAction("n3.records","Report discrepancy");
        yield return Until(()=>Director.Dialogue.CurrentId==null&&!Director.Presentation.Busy,"Discrepancy confirmation clears",30);
        yield return 4.5f;
        Check(!Director.Has("n3.register.arm")||Director.Has("n3.register.end"),
            "A reported register entry cannot arm a rule that blocks other work");
        var monitor=UnityEngine.Object.FindFirstObjectByType<CctvSystem>().monitors[0];
        var at=new Vector3(-4.15f,.05f,3.7f);
        Use(monitor,at);
        yield return WaitChapterSignal("n3.cctv.burst",20);
        yield return 5.4f;
        Use(monitor,at);
        yield return WaitChapterSignal("n3.white.arm",20);
        yield return .15f;
        Use(monitor,at);
        yield return WaitChapterSignal("n3.cctv.white.done",26);
        yield return 5.4f;
        Use(monitor,at);
        yield return Until(()=>monitor.InteractionPrompt=="Switch off feed","The abnormal office feed can be switched off",22);
        Use(monitor,at);
        yield return WaitChapterSignal("n3.cctv.office.done",25);
        Check(Status("n3.cctv")==PhoneManagementData.TaskStatus.Completed&&!Director.Has("n3.white.violation")&&
            !Director.Has("n3.officefeed.violation"),"All CCTV checks can be completed after the register without a rule violation");
    }

    static IEnumerator PickUpAndDeliverStorageBox()
    {
        yield return ChapterUse("Pick up the packed box");
        var key=UnityEngine.Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None)
            .First(item=>item.keyId=="Room 602"&&item.allowReturn);
        yield return ChapterUseObject(key,"Room 602 key");
        var door=UnityEngine.Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
            .Single(item=>item.roomNumber=="602");
        yield return ChapterUseObject(door.gate,"Room 602 gate");
        yield return 1.5f;
        yield return ChapterUseObject(door,"Room 602 door");
        yield return 1.5f;
        Position(new Vector3(1.18f,14.55f,1.90f));
        var body=InteractionScanner.Active.GetComponent<CharacterController>();
        for(int i=0;i<22;i++)
        {
            body.Move(Vector3.right*.07f);
            yield return .025f;
        }
        Check(body.transform.position.x>2.30f,"Walk through the unlocked 602 gate and door");
        UseRoomTaskFrom("Store the former guard's belongings",body.transform.position);
        Check(Director.Has("n3.storage.carried")&&Director.Has("n3.storage.done"),"Deliver the carried carton inside 602");
    }

    static void UseRoomTaskFrom(string prompt,Vector3 position)
    {
        Position(position);
        var scanner=InteractionScanner.Active;
        var targets=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Where(x=>x is IInteractionTarget t&&t.InteractionPrompt==prompt&&t.CanInteract(scanner));
        foreach(var target in targets)
        foreach(var hit in target.GetComponentsInChildren<Collider>().Where(c=>c.enabled))
        {
            var ray=new Ray(scanner.eyes.transform.position,(hit.bounds.center-scanner.eyes.transform.position).normalized);
            if(!ReferenceEquals(scanner.Probe(ray),target))continue;
            scanner.eyes.transform.rotation=Quaternion.LookRotation(ray.direction);
            scanner.GetComponent<AlleyStudy.AlleyWalker>().SyncLookPitch();
            Check(Application.isBatchMode?scanner.TryInteractInBatchTest(ray):scanner.TryInteract(ray),prompt+" from a normal player position");
            return;
        }
        throw new Exception("Could not interact with "+prompt+" from "+position);
    }
}
