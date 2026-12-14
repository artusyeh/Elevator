#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

public sealed partial class StoryDirector
{
    public const string RuleBoardPreviewId = "ENV-RULE-BOARD";

    void PrepareRuleBoardPreview()
    {
        if (FindFirstObjectByType<ShiftWhiteboard>() is not { } board) return;
        if (state.night == 4 && previewStage == 1) DevelopmentFlag("n4.board.altered");

        Dialogue.Clear();
        Presentation.Objective("", "");
        var face = board.transform;
        Vector3 feet = face.position - face.forward * 1.05f - Vector3.up * 1.50f;
        NightTwoScene.PreviewAim(feet, face.position, board);
    }

    string DevelopmentCheckStage=>previewEvent switch
    {
        "DESK-CHECK"=>Binding("security.chair")?.chair?.IsOccupied==true?"Seated at the desk":"Standing at the desk",
        "DESK-NAKAMURA" or "DESK-ITO"=>FindFirstObjectByType<DeskNpcEncounter>()?.Current?.phase.ToString()??"Waiting at reception",
        "WORK-PATROL"=>"Patrol the residential floors",
        "SHIFT-REPORT"=>"File the shift report from the office",
        "N5-RESIDENTS"=>"Open the Residents app",
        _=>null
    };

    bool DevelopmentCheckComplete=>previewEvent switch
    {
        "DESK-NAKAMURA"=>state.officeDesk.handled.Contains("nakamura"),
        "DESK-ITO"=>state.officeDesk.signedIn.Any(visit=>visit.id=="ito"&&visit.left),
        "WORK-PATROL"=>NarrativeWork.Finished(state,$"n{state.night}.patrol"),
        "SHIFT-REPORT"=>state.completedSteps.Contains("report"),
        "N5-RESIDENTS"=>InteractionScanner.Active?.GetComponentInChildren<PhoneControls>(true)?.applications?.CurrentPage==PhoneApplications.Page.Residents,
        _=>false
    };

    bool PrepareDevelopmentCheck(string id,int stage)
    {
        var player=InteractionScanner.Active;
        if(player==null||player.gameObject.scene.name!="Apartment")return false;
        switch(id)
        {
            case "DESK-CHECK":
            case "DESK-NAKAMURA":
            case "DESK-ITO":
            case "SHIFT-REPORT":
                var chair=Binding("security.chair")?.chair;
                var desk=FindFirstObjectByType<DeskNpcEncounter>();
                Vector3 feet=id is "DESK-NAKAMURA" or "DESK-ITO"?new(-4.05f,.05f,3.1f):new(-4.8f,.05f,4.3f);
                Vector3 target=(stage==2?desk?.desk?.register?.transform.position:null)??
                    (stage==3?FindFirstObjectByType<CctvMonitor>()?.transform.position:null)??
                    chair?.transform.position??feet+Vector3.forward;
                NightTwoScene.PreviewAim(feet,target);
                if(id=="DESK-CHECK"&&stage is 1 or 3)chair?.Interact(player);
                if(id=="DESK-NAKAMURA")desk?.Queue("nakamura");
                if(id=="DESK-ITO")desk?.Queue("ito");
                return true;
            case "WORK-PATROL":
                BuildingKeys.Collect("Stairwell");
                if(state.night==4)nightFourScene?.PreparePreview(id,stage);
                else NightTwoScene.PreviewAim(new Vector3(0,2.94f,5.75f),new Vector3(0,4.40f,8.65f));
                return true;
            case "N5-RESIDENTS":
                DevelopmentFlag("n5.welfare.done");
                NightTwoScene.PreviewAim(new Vector3(0,11.64f,4.7f),new Vector3(-1.77f,12.7f,5.48f));
                player.GetComponentInChildren<PhoneControls>(true)?.SetOpen(true);
                return true;
            default: return false;
        }
    }

    void PrepareDevelopmentContinuation(string id,int stage)
    {
        if(!Working)
        {
            int workIndex=Array.FindIndex(definition.beats,beat=>beat.id==definition.workBeatId);
            if(workIndex>=0&&state.index>workIndex)
                foreach(var task in definition.management.assignments.Where(task=>NarrativeWork.Finished(state,task.id)))
                    foreach(var check in task.requirements)
                        if(check.interaction.kind==StoryEventKind.Signal)DevelopmentFlag(check.interaction.target);
            RestoreDevelopmentConditions();
            SaveCheckpoint();
            Changed?.Invoke();
            return;
        }
        if(string.IsNullOrEmpty(id))return;
        string[] earlier=Array.Empty<string>();
        if(state.night==1)
        {
            var order=new[]{"cctv","door.203","light.2","light.4"};
            int count=id switch{"N1-LATCH"=>1,"N1-LIGHT2"=>2,"N1-LIGHT4" or "N1-SLAM"=>3,
                "N1-NAKAMURA"=>1,"N1-ITO"=>2,_=>0};
            earlier=order.Take(count).ToArray();
            if(id=="N1-ITO"&&!state.officeDesk.handled.Contains("nakamura"))state.officeDesk.handled.Add("nakamura");
            if(count>=3)
                foreach(string visitor in new[]{"nakamura","ito"})if(!state.officeDesk.handled.Contains(visitor))state.officeDesk.handled.Add(visitor);
        }
        else if(state.night==2)
        {
            var order=new[]{"n2.latch","n2.lights","n2.protection","n2.laundry","n2.patrol"};
            int count=id switch{
                "N2-LIGHTS"=>1,"N2-04" or "N2-PROTECTION"=>2,
                "N2-05" or "N2-06" or "N2-YURI" or "N2-07" or "N2-08"=>3,
                "N2-09" or "N2-10" or "N2-14"=>4,"N2-NOTE" or "N2-DELIVER"=>5,_=>0};
            earlier=order.Take(count).ToArray();
            if(count>0){DevelopmentFlag("n2.sato.met");DevelopmentFlag("n2.sato.first.finished");}
            if(count>=3)DevelopmentFlag("n2.cabinet.done");
            if(count>=4)
            {
                DevelopmentFlag("n2.washer.unplugged");
                DevelopmentFlag("n2.washer.restarted");
                DevelopmentFlag("n2.laundry.finished");
                DevelopmentFlag("horror.complete.n2.laundry");
                DevelopmentFlag("horror.finished.n2.laundry");
            }
            if(id=="N2-DELIVER")CompleteDevelopmentTask("n2.note",1);
        }
        else if(state.night==3)
        {
            var order=new[]{"n3.yuri","n3.noise","n3.protection","n3.patrol","n3.cctv","n3.records"};
            int count=id switch{"N3-06"=>1,"N3-07" or "N3-08" or "N3-09" or "N3-18" or "N3-19"=>2,
                "N3-10"=>3,"N3-11" or "N3-12" or "N3-13"=>4,"N3-14"=>5,"N3-15"=>6,_=>0};
            earlier=order.Take(count).ToArray();
            if(count>=2)DevelopmentFlag("horror.complete.n3.infant");
            if(id=="N3-16")
            {
                earlier=new[]{"n3.yuri","n3.noise","n3.patrol","n3.cctv","n3.records","n3.storage"};
                DevelopmentFlag("n3.protection.201");DevelopmentFlag("n3.protection.201.salt");DevelopmentFlag("n3.protection.503");
            }
            if(id is "N3-12" or "N3-13")
                CompleteDevelopmentTask("n3.cctv",id=="N3-12"?1:2);
        }
        foreach(string task in earlier)CompleteDevelopmentTask(task);
        // Existing encounter setups also author partial milestones, particularly during Night 4.
        foreach(var task in definition.management.assignments)
        {
            foreach(var check in task.requirements)
                if(check.interaction.kind==StoryEventKind.Signal&&Has(check.interaction.target))
                {
                    string key=task.id+"/"+check.id;
                    if(!state.workChecks.Contains(key))state.workChecks.Add(key);
                }
            if(task.requirements.Length>0&&task.requirements.All(check=>state.workChecks.Contains(task.id+"/"+check.id)))
                SetValue(state.tasks,task.id,task.completionStatus.ToString());
            else if(task.requirements.Any(check=>state.workChecks.Contains(task.id+"/"+check.id)))
                SetValue(state.tasks,task.id,PhoneManagementData.TaskStatus.InProgress.ToString());
        }
        if(earlier.Contains("cctv"))
        {
            DevelopmentFlag("cctv.fixed");
            if(!state.completedWorkEncounters.Contains("cctv-interference"))state.completedWorkEncounters.Add("cctv-interference");
        }
        if(earlier.Contains("n3.records"))DevelopmentFlag("horror.complete.n3.register");
        if(state.night==2)nightTwoScene?.ResumeDevelopmentStory();
        RestoreDevelopmentConditions();
        SaveCheckpoint();
        Changed?.Invoke();
    }

    void RestoreDevelopmentConditions()
    {
        foreach(string complete in state.signals.Where(signal=>signal.StartsWith("horror.complete.")).ToArray())
            DevelopmentFlag("horror.finished."+complete.Substring("horror.complete.".Length));
        var beat=definition.beats[state.index];
        for(int index=0;index<beat.conditions.Length;index++)
            if(beat.conditions[index].kind==StoryEventKind.Signal&&Has(beat.conditions[index].target))
            {
                string condition="condition."+index;
                if(!state.stepSignals.Contains(condition))state.stepSignals.Add(condition);
            }
        foreach(string signal in beat.waitForSignals)
            if(Has(signal)&&!state.stepSignals.Contains(signal))state.stepSignals.Add(signal);
    }

    void DevelopmentFlag(string id)
    {
        if(!string.IsNullOrEmpty(id)&&!state.signals.Contains(id))state.signals.Add(id);
    }

    void CompleteDevelopmentTask(string id,int? count=null)
    {
        var task=definition.management.assignments.FirstOrDefault(item=>item.id==id);
        if(task==null)return;
        int checks=count??task.requirements.Length;
        NarrativeWork.RestoreChecks(state,task,checks);
        foreach(var check in task.requirements.Take(checks))
            if(check.interaction.kind==StoryEventKind.Signal)DevelopmentFlag(check.interaction.target);
        if(checks==task.requirements.Length)ReplayPersistent(task.onCompletion);
    }
}

internal sealed partial class NightTwoScene
{
    internal void ResumeDevelopmentStory()=>yuriRetry=UnityEngine.Time.time+4;
}
#endif
