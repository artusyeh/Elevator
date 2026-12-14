using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
public sealed class PhoneManagement : MonoBehaviour
{
    public PhoneManagementData data;
    public Text[] taskStatuses,requestStatuses;
    public GameObject taskList,taskDetail;
    public Text detailTitle,detailBody;
    Button discrepancyButton;
    ScrollRect descriptionScroll;
    int selectedTask=-1;
    static readonly Dictionary<string,PhoneManagementData.TaskStatus> taskState=new Dictionary<string,PhoneManagementData.TaskStatus>();
    static readonly Dictionary<string,string> requestState=new Dictionary<string,string>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetSession(){taskState.Clear();requestState.Clear();}
    public PhoneManagementData.TaskStatus GetTaskStatus(string id){PhoneManagementData.TaskStatus value;var story=StoryDirector.Active;if(story!=null&&story.state!=null&&System.Enum.TryParse(StoryDirector.Value(story.state.tasks,id,""),out value))return value;if(taskState.TryGetValue(id,out value))return value;foreach(var task in data.assignments)if(task.id==id)return task.status;return PhoneManagementData.TaskStatus.Assigned;}
    public bool SetTaskStatus(string id,PhoneManagementData.TaskStatus value){foreach(var task in data.assignments)if(task.id==id){if(StoryDirector.Active!=null&&StoryDirector.Active.state!=null)StoryDirector.Active.SetTask(id,value);else taskState[id]=value;Refresh();return true;}return false;}
    public bool SetMaintenanceStatus(string reference,string status){foreach(var request in data.requests)if(request.reference==reference){if(StoryDirector.Active!=null&&StoryDirector.Active.state!=null)StoryDirector.Active.SetMaintenance(reference,status);else requestState[reference]=status;Refresh();return true;}return false;}
    public static string StatusLabel(PhoneManagementData.TaskStatus status)=>status==PhoneManagementData.TaskStatus.InProgress?"In Progress":status.ToString();
    public void Refresh()
    {
        var bridge=GetComponent<PhoneNarrativeBridge>();if(bridge!=null&&bridge.StoryActive){bridge.RefreshManagement();return;}
        if(data==null)return;
        for(int i=0;i<data.assignments.Length&&i<taskStatuses.Length;i++)taskStatuses[i].text=StatusLabel(GetTaskStatus(data.assignments[i].id));
        for(int i=0;i<data.requests.Length&&i<requestStatuses.Length;i++){string value;requestStatuses[i].text=requestState.TryGetValue(data.requests[i].reference,out value)?value:data.requests[i].status;}
    }
    public void ShowTask(int index)
    {
        if(data==null||index<0||index>=data.assignments.Length)return;
        selectedTask=index;
        taskList.SetActive(false);taskDetail.SetActive(true);
        if(data.assignments[index].id=="n3.records")StoryDirector.Active?.ReviewMaintenanceDiscrepancy();
        RefreshOpenTask();
        if(descriptionScroll!=null)descriptionScroll.verticalNormalizedPosition=1;
    }

    internal void RefreshOpenTask()
    {
        int index=selectedTask;
        if(taskDetail==null||!taskDetail.activeSelf||data==null||index<0||index>=data.assignments.Length)return;
        var task=data.assignments[index];
        var story=StoryDirector.Active;
        if(story?.state!=null&&NarrativeWork.Finished(story.state,task.id)&&
           !MaintenancePhotography.Pending(story).Any(item=>item.Task==task.id))
        {
            ShowList();
            return;
        }
        SetupDescriptionScroll();
        detailTitle.text=task.title;
        detailBody.text=task.location+"\n\n"+StatusLabel(GetTaskStatus(task.id))+"\n\n"+task.description;
        foreach(var evidence in MaintenancePhotography.For(story).Where(item=>item.Task==task.id))
        {
            bool attached=story.Has(evidence.Signal);
            detailBody.text+="\n\n"+(attached?"Photo attached: ":evidence.Required?"Photo required: ":"Optional photo: ")+evidence.Label+".";
            if(!attached&&!string.IsNullOrEmpty(evidence.Instructions))detailBody.text+="\n"+evidence.Instructions;
        }
        var report=System.Array.Find(data.requests??System.Array.Empty<PhoneManagementData.Request>(),item=>item.reference==task.reportReference);
        if(report!=null)detailBody.text+="\n\n"+report.reference+"  ·  "+report.time+"\n"+task.reportSource+"\n"+report.title;
        if(story?.state!=null&&!NarrativeWork.Finished(story.state,task.id))
        {
            var remaining=NarrativeWork.RemainingChecks(story.state,task)
                .Select(check=>CheckLabel(check,story.state,task.description)).Where(label=>!string.IsNullOrEmpty(label))
                .Distinct().ToArray();
            if(task.id.EndsWith(".patrol")&&story.state.night<=4)
            {
                var itinerary=story.state.night==1?new[]{2,4}:Enumerable.Range(2,5);
                remaining=itinerary.Where(floor=>!story.Has("n"+story.state.night+".patrol."+floor))
                    .Select(PatrolInstruction).ToArray();
            }
            else if(task.id=="n5.vacant")
            {
                remaining=story.Has("n5.502.bag.checked")?new[]{"Step back into the fifth-floor hallway and wait by Room 502."}:
                    story.Has("n5.502.opened")?new[]{"Go inside and press E to examine the bag."}:
                    new[]{"Press E at Room 502 on 5F to open it.","Go inside and examine what was left there."};
            }
            if(remaining.Length>0)detailBody.text+="\n\nStill to do\n"+string.Join("\n",remaining.Select(label=>"• "+label));
            if(task.id=="n4.clean")
            {
                string[] materials={"Entrance charm","Window papers","Salt line"};
                var left=materials.Where((_,i)=>!story.Has("n4.protection."+i));
                detailBody.text+="\n\nStill in place — "+string.Join(", ",left);
            }
        }
        string action=task.id switch
        {
            "n3.records"=>"Report discrepancy",
            "n4.clean"=>"Report suspicious request",
            "n4.report"=>"File incident report",
            _=>null
        };
        descriptionScroll.viewport.sizeDelta=new Vector2(680,action==null?588:525);
        detailBody.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(descriptionScroll.viewport.rect.height,detailBody.preferredHeight+12));
        if(action!=null&&discrepancyButton==null)
        {
            var template=GetComponent<PhoneNarrativeBridge>().beginButton;
            var button=Instantiate(template,taskDetail.transform,false);
            button.name="Report discrepancy";
            discrepancyButton=button.GetComponent<Button>();
            discrepancyButton.onClick=new Button.ButtonClickedEvent();
            var target=discrepancyButton;
            target.onClick.AddListener(ActivateTaskReport);
            var navigation=button.GetComponent<PhoneNavigationButton>();
            if(navigation!=null){navigation.enabled=false;Destroy(navigation);}
            var rect=(RectTransform)button.transform;
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
            rect.anchoredPosition=new Vector2(0,-332);
            rect.sizeDelta=new Vector2(620,64);
            var label=button.GetComponentInChildren<Text>(true);
            label.rectTransform.sizeDelta=new Vector2(600,58);
        }
        if(discrepancyButton==null)return;
        discrepancyButton.gameObject.SetActive(action!=null);
        if(action==null)return;
        discrepancyButton.gameObject.name=action;
        discrepancyButton.GetComponentInChildren<Text>(true).text=action;
        discrepancyButton.interactable=story?.Working==true&&(task.id switch
        {
            "n3.records"=>story.Has("n3.register.seen")&&!story.Has("n3.records.reported"),
            "n4.clean"=>story.Has("n4.call.done")&&!story.Has("n4.cleaned")&&!story.Has("n4.refused")&&!story.Has("n4.yuri.missing"),
            "n4.report"=>story.Has("n4.denial.done")&&!story.Has("n4.incident.filed"),
            _=>false
        });
    }

    void SetupDescriptionScroll()
    {
        if(descriptionScroll!=null)return;
        var viewport=new GameObject("Task description",typeof(RectTransform),typeof(RectMask2D),typeof(ScrollRect));
        var rect=(RectTransform)viewport.transform;
        rect.SetParent(taskDetail.transform,false);
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
        rect.pivot=new Vector2(.5f,1);
        rect.anchoredPosition=new Vector2(0,238);
        var body=detailBody.rectTransform;
        body.SetParent(rect,false);
        body.anchorMin=new Vector2(0,1);body.anchorMax=Vector2.one;
        body.pivot=new Vector2(.5f,1);body.anchoredPosition=Vector2.zero;body.sizeDelta=Vector2.zero;
        detailBody.raycastTarget=true;
        descriptionScroll=viewport.GetComponent<ScrollRect>();
        descriptionScroll.viewport=rect;
        descriptionScroll.content=body;
        descriptionScroll.horizontal=false;
        descriptionScroll.movementType=ScrollRect.MovementType.Clamped;
        descriptionScroll.scrollSensitivity=32;
    }

    void ActivateTaskReport()
    {
        var director=StoryDirector.Active;
        if(director==null||selectedTask<0||selectedTask>=data.assignments.Length)return;
        switch(data.assignments[selectedTask].id)
        {
            case "n3.records":director.ReportMaintenanceDiscrepancy();break;
            case "n4.clean":director.ReportSuspiciousRequest();break;
            case "n4.report":director.FileDisappearanceIncident();break;
        }
        RefreshOpenTask();
    }

    static string PatrolInstruction(int floor)=>
        $"Walk the {floor}F hallway from the apartment doors toward the stairwell landing with your phone put away.";

    static string CheckLabel(WorkRequirement check,NightState state,string taskInstructions)
    {
        string target=check.interaction.target;
        if(string.IsNullOrEmpty(target))return null;
        var parts=target.Split('.');
        if(parts.Length==3&&parts[1]=="patrol"&&int.TryParse(parts[2],out int floor))
            return PatrolInstruction(floor);
        if(target=="n5.lift.walked")
        {
            int boardingFloor=1;
            while(boardingFloor<5&&state.signals.Contains("n5.lift.stop."+(boardingFloor+1)))boardingFloor++;
            return $"Board the lift on {boardingFloor}F, press 6 on the cabin panel, and stay inside until you reach 6F.";
        }
        return target switch
        {
            "security.monitors"=>"Press E on a CCTV monitor at the security desk.",
            "CCTV Cameras"=>check.interaction.value=="off"?
                "Turn off the CCTV Cameras breaker in the utility room.":"Turn the CCTV Cameras breaker back on.",
            "inspect.door.203"=>"Inspect Room 203's door latch on 2F.",
            "inspect.light.2" or "n2.light2.checked"=>"Inspect the corridor light on 2F.",
            "inspect.light.4"=>"Inspect the buzzing corridor light on 4F.",
            "n2.latch.inspect"=>"Inspect the gate latch at Room 201 on 2F.",
            "n2.latch.fixed"=>"Use the screwdriver from the utility room to tighten the latch at 201.",
            "n2.salt.checked"=>"Inspect the salt on the floor outside Room 201.",
            "n2.charm.checked" or "n3.protection.201"=>"Inspect the paper charm beside Room 201.",
            "n2.note.taken"=>"Collect the note from Mrs. Sato at Room 201.",
            "n2.note.delivered"=>"Knock at Room 503 on 5F and hand the note to Yuri.",
            "n2.washer.checked"=>"Inspect the washing machine inside Room 306 on 3F.",
            "n2.washer.unplugged"=>"Pull the washer's plug from the wall outlet beside it.",
            "n3.404.first"=>"Knock at Room 404 on 4F and ask about the noise.",
            "n3.404.done"=>"Return to 404 and check on the residents again.",
            "n3.yuri.done"=>"Speak with Yuri in the elevator or knock at Room 503.",
            "n3.sato.done" or "n4.sato.done" or "n5.sato.done" or "n7.sato.done"=>"Knock at Room 201 on 2F and speak with Mrs. Sato.",
            "n4.yuri.done"=>"Knock at Room 503 on 5F and speak with Yuri.",
            "n3.protection.201.salt"=>"Inspect the salt on the floor outside Room 201.",
            "n3.protection.503"=>"Inspect the paper charm beside Room 503 on 5F.",
            "n3.cctv.burst"=>"Use a CCTV monitor at the security desk to check the signal.",
            "n3.cctv.white.done"=>"Review the fourth-floor corridor feed.",
            "n3.cctv.office.done"=>"Continue checking the monitor feeds at the security desk.",
            "n3.storage.packed"=>"Pack the former guard's belongings in the security office.",
            "n3.storage.carried"=>"Pick up the packed box.",
            "n3.storage.done"=>"Place the box inside the storage room, 602 on 6F.",
            "n3.register.seen"=>"Open the visitor register on the security desk.",
            "n3.records.reviewed"=>"Read the suspicious Room 502 entry in Apartment Management.",
            "n3.records.reported"=>"Select Report discrepancy in Apartment Management or use the slip on the desk.",
            "n4.leak.done"=>"Inspect the puddle by the security office entrance.",
            "n4.supply.done"=>"Inspect the incoming supply cabinet in the 1F utility room.",
            "n4.outage"=>"Board the lift on 1F and select a residential floor.",
            "n4.power.restored"=>"Take the stairs to B1 and reset the main breaker using the Maintenance key.",
            "n4.402.done"=>"Unlock Room 402 and inspect and fix the circuit box inside.",
            "n4.incident.filed"=>"File the incident report from the security office.",
            "n5.welfare.done"=>"Knock on Yuri's door at Room 503 on 5F.",
            "n5.salt.placed"=>"Lay the salt line across the security office entrance.",
            "n5.charm.placed"=>"Attach the paper charm beside the security office door.",
            "n5.basement.checked"=>"Check the main breaker in the B1 electrical room.",
            "n5.basement.inspected"=>"Inspect the two booster pumps in the B1 pump room.",
            "n5.basement.returned"=>"Return to 1F after inspecting and photographing the pumps.",
            "n5.doorway.physical"=>"Check the corridor just past Room 503 for the source of the voice.",
            "n5.storm.checked"=>"Inspect the fallen vending machine in the alley or read the note on the security desk.",
            "n6.patrol.checked"=>"On 5F, face Room 503's gate and press E when 'Inspect the corridor outside 503' appears.",
            "n6.office.checked"=>"Inspect the salt and paper charms outside the security office.",
            "n6.window.seen"=>"After checking the corridor outside 503, return to the office and check the reception window.",
            "n6.404.reveal"=>"Go inside Room 404 on 4F and investigate the scraping.",
            "n6.stairlight.checked"=>"Inspect the light at the 5F stairwell landing.",
            "n6.box.checked"=>"Inspect the former guard's box in Room 602 on 6F.",
            "n6.nakamura.departed"=>"Speak with Nakamura at reception and let him leave the building.",
            "n6.ito.false"=>"Check for the unregistered visitor at the fourth-floor lift landing.",
            "n6.cctv.done"=>"Review the footage at the security office CCTV desk.",
            "n7.landing.checked"=>"Inspect the damaged stair landing on 3F.",
            "n7.desk.checked"=>"Press E on a CCTV monitor at the security desk.",
            "n7.remote.checked"=>"Open Surveillance on your phone and view a live camera.",
            "n7.room601.voice"=>"Knock on Room 601 and listen from the hall.",
            "n7.404.checked"=>"Go inside Room 404 and inspect the ceiling damage.",
            "n7.502.checked"=>"Check the doorway of Room 502 on 5F.",
            "n7.601.checked"=>"Check the doorway of Room 601 on 6F.",
            // These are calculated from the checks already listed above.
            "n4.patrol.done" or "n5.502.payoff" or "n5.office.protected" or "n7.cctv.checked"=>null,
            _=>target.StartsWith("photo.evidence.",System.StringComparison.Ordinal)?null:taskInstructions
        };
    }
    public void ShowList(){selectedTask=-1;if(taskList!=null)taskList.SetActive(true);if(taskDetail!=null)taskDetail.SetActive(false);Refresh();}
}
