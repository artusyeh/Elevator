#if UNITY_EDITOR
using System.Linq;
using UnityEngine;

public sealed partial class StoryDirector
{
    string FirstNightPreviewStage => FirstNightPreviewComplete?"Complete":
        previewEvent=="N1-LIFT"?officeLift?.Stage??"Waiting near the security office":
        Dialogue.CurrentId??CurrentId;

    bool FirstNightPreviewComplete => previewEvent switch
    {
        "N1-ARRIVAL"=>state.completedSteps.Contains("arrival"),
        "N1-CAT"=>Has("n1.cat.done"),
        "N1-SHUTTER"=>Has("n1.shutter.scrape"),
        "N1-BOARD"=>state.completedSteps.Contains("handover.board"),
        "N1-SHIFT"=>state.completedSteps.Contains("begin"),
        "N1-GUARD"=>state.signals.Any(id=>id.StartsWith("n1.preview.inspect.")),
        "N1-RULES"=>state.completedSteps.Contains("rules"),
        "N1-CCTV"=>NarrativeWork.Finished(state,"cctv"),
        "N1-LATCH"=>NarrativeWork.Finished(state,"door.203"),
        "N1-LIGHT2"=>NarrativeWork.Finished(state,"light.2"),
        "N1-LIGHT4"=>NarrativeWork.Finished(state,"light.4"),
        "N1-SLAM"=>state.completedWorkEncounters.Contains("fourth-floor-slam"),
        "N1-DOORS"=>Has("n1.door.knock.violation"),
        "N1-NAKAMURA"=>state.officeDesk.handled.Contains("nakamura"),
        "N1-ITO"=>state.officeDesk.signedIn.Any(row=>row.id=="ito"&&row.left),
        "N1-KEY"=>state.completedSteps.Contains("returnkey"),
        "N1-CALL"=>state.completedSteps.Contains("telephone"),
        "N1-LIFT"=>officeLift?.Finished==true,
        "N1-REPORT"=>state.completedSteps.Contains("report"),
        "N1-VOICE"=>state.completedSteps.Contains("alley.voice"),
        "N1-END"=>state.completed,_=>false
    };

    void PrepareFirstNightPreview(string id,int stage)
    {
        var sc=InteractionScanner.Active;
        if(sc==null||id=="N1-ARRIVAL")return;
        Dialogue.Clear();
        Vector3 office=new(-4.10f,.055f,4.03f);
        Vector3 officeWindow=new(-2.27f,1.27f,2.68f);
        Vector3 hall=new(0,8.745f,6.13f);
        var board=FindFirstObjectByType<ShiftWhiteboard>();
        var lockable=Binding("office.door")?.door;
        if(!DevelopmentContinuesStory&&id is not ("N1-ARRIVAL" or "N1-CAT" or "N1-SHUTTER" or "N1-VOICE" or "N1-LIFT"))
            state.signals.Add(OfficeLiftEncounter.StartedSignal);

        void Aim(Vector3 point,Vector3 target)=>NightTwoScene.PreviewAim(point,target);
        void LookFromOffice(Vector3 target)=>Aim(office,target);
        void AimAt(Vector3 target,Vector3 offset)=>Aim(target+offset,target);
        void CompleteJob(string taskId,int? checks=null)
        {
            var task=definition.management.assignments.FirstOrDefault(item=>item.id==taskId);
            if(task!=null)NarrativeWork.RestoreChecks(state,task,checks??task.requirements.Length);
        }
        void AimAtSignal(string signal,Vector3 feet)
        {
            var target=FindObjectsByType<NarrativeInteractable>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
                .FirstOrDefault(item=>item.signal==signal);
            Aim(feet,target!=null?target.transform.position:feet+Vector3.forward+Vector3.up);
        }
        if(Working&&!DevelopmentContinuesStory)
        {
            if(id!="N1-NAKAMURA")state.officeDesk.handled.Add("nakamura");
            if(id!="N1-ITO")state.officeDesk.handled.Add("ito");
        }
        switch(id)
        {
            case "N1-DOORS":
                Aim(new Vector3(0,2.95f,5.6f),new Vector3(0,4.3f,6.7f));
                break;
            case "N1-CAT":
            case "N1-SHUTTER": nightTwoScene?.PrepareNightOneAlleyPreview(id);break;
            case "N1-BOARD":
                if(board!=null)Aim(new Vector3(.63f,.04f,board.transform.position.z),board.transform.position);
                break;
            case "N1-SHIFT":
                Aim(new Vector3(-2.8f,.05f,7.72f),new Vector3(-3.89f,1.40f,7.82f));
                break;
            case "N1-RULES":
                if(lockable!=null)lockable.SetLocked(false);
                LookFromOffice(officeWindow);
                var phone=sc.GetComponentInChildren<PhoneControls>(true);
                if(phone!=null){phone.SetOpen(true);phone.applications.Open(PhoneApplications.Page.Regulations);}
                break;
            case "N1-GUARD":
                LookFromOffice(new Vector3(-5.18f,1.75f,4.92f));
                break;
            case "N1-CCTV":
                if(stage==0)LookFromOffice(Binding("lift.monitor")?.transform.position??officeWindow);
                else
                {
                    CompleteJob("cctv",1);
                    var encounter=definition.workEncounters.First(item=>item.id=="cctv-interference");
                    Run(encounter.cues[0].actions);
                    state.completedWorkEncounters.Add(encounter.id);
                    var power=FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None)
                        .FirstOrDefault(item=>item.circuit?.id=="CCTV Cameras"&&item.transform.position.y>0);
                    if(power!=null)AimAt(power.transform.position,new Vector3(.60f,-1.22f,-.83f));
                }
                break;
            case "N1-LATCH":
                AimAtSignal("inspect.door.203",new Vector3(-.72f,2.95f,5.05f));
                break;
            case "N1-LIGHT2":
                AimAtSignal("inspect.light.2",new Vector3(0,2.95f,5.67f));
                break;
            case "N1-LIGHT4":
                Aim(hall,new Vector3(0,10.06f,8.6f));
                break;
            case "N1-SLAM":
                CompleteJob("light.4");
                Aim(new Vector3(.20f,8.74f,7.30f),new Vector3(.13f,10.03f,10.65f));
                break;
            case "N1-NAKAMURA":
            case "N1-ITO":
                LookFromOffice(officeWindow);
                FindFirstObjectByType<DeskNpcEncounter>()?.Queue(id=="N1-ITO"?"ito":"nakamura");
                break;
            case "N1-KEY":
                BuildingKeys.Collect("Stairwell");
                LookFromOffice(new Vector3(-3.43f,.81f,2.72f));
                break;
            case "N1-CALL":
                if(Binding("desk.telephone") is NarrativeBinding handset)
                {
                    NightTwoScene.PreviewTelephone(handset.telephone);
                    handset.telephone?.Ring();
                }
                break;
            case "N1-LIFT":
                BuildingKeys.Collect("Stairwell");
                Binding("lift")?.elevator?.RestoreAtFloor(1);
                Aim(stage==0?office:new Vector3(-2.78f,.055f,3.11f),new Vector3(.25f,1.42f,10.74f));
                break;
            case "N1-REPORT":
            case "N1-END":
                if(lockable!=null)lockable.SetLocked(false);
                LookFromOffice(officeWindow);
                break;
            case "N1-VOICE":
                var voice=FindObjectsByType<NarrativeSignalZone>(FindObjectsSortMode.None)
                    .FirstOrDefault(zone=>zone.signal=="alley.voice.zone");
                if(voice!=null)
                {
                    var crossing=voice.GetComponent<Collider>().bounds;
                    var point=new Vector3(crossing.max.x+.65f,.045f,crossing.center.z);
                    Aim(point,new Vector3(crossing.center.x,1.60f,crossing.center.z));
                }
                break;
        }
    }

    void TrackFirstNightPreviewInteraction(StoryEventKind kind,string target)
    {
        if(IsDevelopmentPreview&&previewEvent=="N1-GUARD"&&kind==StoryEventKind.Interaction&&target!=null&&
            (target.StartsWith("inspect.guard-")||target is "inspect.unfinished-note" or "inspect.coffee-mug" or "inspect.employee-id"))
            state.signals.Add("n1.preview."+target);
    }
}

internal sealed partial class NightTwoScene
{
    internal void PrepareNightOneAlleyPreview(string id)
    {
        quietUntil=Time.time-.1f;
        if(id=="N1-CAT")
        {
            Mark("n1.shutter.scrape");
            PreviewAim(catCross+new Vector3(-.27f,.045f,-7.25f),catCross+Vector3.up*.48f);
        }
        else if(sushiShutter!=null)
        {
            Mark("n1.cat.done");
            PreviewAim(new Vector3(-.87f,.04f,sushiShutter.position.z-2.10f),sushiShutter.position);
        }
    }
}
#endif
