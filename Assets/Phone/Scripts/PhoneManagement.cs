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
            if(task.id.EndsWith(".patrol")&&story.state.night<=4)
            {
                var itinerary=story.state.night==1?new[]{2,4}:Enumerable.Range(2,5);
                var floors=itinerary.Where(floor=>!story.Has("n"+story.state.night+".patrol."+floor)).ToArray();
                if(floors.Length>0)detailBody.text+="\n\nFloors remaining — "+string.Join(", ",floors.Select(floor=>floor+"F"));
            }
            else if(task.requirements.Length>1)
            {
                var remaining=NarrativeWork.RemainingChecks(story.state,task)
                    .Where(check=>check.interaction.target!="n7.cctv.checked"&&
                        !check.interaction.target.StartsWith("photo.evidence.",System.StringComparison.Ordinal))
                    .Select(CheckLabel).ToArray();
                if(remaining.Length>0)detailBody.text+="\n\nStill to do\n"+string.Join("\n",remaining.Select(label=>"• "+label));
            }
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

    static string CheckLabel(WorkRequirement check)=>check.interaction.target switch
    {
        "n6.office.checked"=>"Inspect the salt and paper charms outside the security office",
        "n6.window.seen"=>"Check the reception window after the upper-corridor inspection",
        "security.monitors"=>"Inspect the CCTV monitor",
        "CCTV Cameras"=>check.interaction.value=="off"?"Switch CCTV power off":"Restore CCTV power",
        "n2.latch.inspect"=>"Inspect the latch at Room 201",
        "n2.latch.fixed"=>"Tighten the latch using the utility-room screwdriver",
        "n2.salt.checked"=>"Inspect the salt line",
        "n2.charm.checked"=>"Inspect the paper charm",
        "n2.note.taken"=>"Collect Mrs. Sato's note",
        "n2.note.delivered"=>"Deliver the note to Yuri",
        "n2.washer.checked"=>"Inspect the washing machine",
        "n2.washer.unplugged"=>"Unplug the machine at its socket",
        "n3.404.first"=>"Speak to Room 404",
        "n3.404.done"=>"Check the corridor and follow up with 404",
        "n3.sato.done" or "n4.sato.done"=>"Speak with Mrs. Sato at 201",
        "n4.yuri.done"=>"Speak with Yuri at 503",
        "n3.protection.201"=>"Inspect the paper charm at 201",
        "n3.protection.201.salt"=>"Inspect the salt line at 201",
        "n3.protection.503"=>"Inspect the paper at 503",
        "n3.cctv.burst"=>"Inspect the recorder's signal fault",
        "n3.cctv.white.done"=>"Review the 4F corridor camera",
        "n3.cctv.office.done"=>"Investigate the unlisted camera angle",
        "n7.desk.checked"=>"Operate a monitor at the desk",
        "n7.remote.checked"=>"View a live camera in the Surveillance app",
        "n3.storage.packed"=>"Pack the former guard's belongings",
        "n3.storage.carried"=>"Pick up the packed box",
        "n3.storage.done"=>"Leave the box inside Room 602",
        "n3.register.seen"=>"Read the physical visitor register",
        "n3.records.reviewed"=>"Review the maintenance discrepancy on the phone",
        "n3.records.reported"=>"Select Report discrepancy",
        "n5.basement.checked"=>"Check the main breaker in B1",
        "n5.basement.inspected"=>"Inspect the twin booster pumps",
        "n5.basement.returned"=>"Return to 1F",
        _=>check.id.Replace('-',' ')
    };
    public void ShowList(){selectedTask=-1;if(taskList!=null)taskList.SetActive(true);if(taskDetail!=null)taskDetail.SetActive(false);Refresh();}
}
