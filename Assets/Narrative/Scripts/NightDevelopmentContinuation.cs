#if UNITY_EDITOR
using System;
using System.Linq;

public sealed partial class StoryDirector
{
    void PrepareDevelopmentContinuation(string id,int stage)
    {
        if(string.IsNullOrEmpty(id))return;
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
