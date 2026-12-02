using System;
using System.Linq;
using UnityEngine;
using Status = PhoneManagementData.TaskStatus;

[Serializable]
public sealed class WorkRequirement
{
    public string id;
    public StoryCondition interaction;
    public string[] requiredSignals=Array.Empty<string>();
    public NarrativeAction[] actions=Array.Empty<NarrativeAction>();
}

[Serializable]
public sealed class WorkEncounter
{
    public string id;
    public StoryCondition trigger;
    public string[] prerequisiteTasks=Array.Empty<string>();
    public string[] requiredSignals=Array.Empty<string>();
    public string startArea;
    public PowerCircuit[] poweredCircuits=Array.Empty<PowerCircuit>();
    public int priority;
    public bool requiredForCloseout;
    [Min(0)] public float delay;
    public NarrativeSequence.Cue[] cues=Array.Empty<NarrativeSequence.Cue>();
}

// Ordinary work shares gameplay events with the linear story. Task criteria and queued
// encounters live in the checkpoint, while timing and sequence playback are transient.
internal sealed class NarrativeWork
{
    public const string EncounterPrefix="work/";

    readonly StoryDirector director;
    string delayedEncounter;
    float elapsed;

    public NarrativeWork(StoryDirector director) => this.director=director;

    NightState State => director.state;
    PhoneManagementData.Assignment[] Assignments => director.definition.management.assignments;
    WorkEncounter[] Encounters => director.definition.workEncounters;

    public static bool Finished(NightState state,string taskId)
    {
        var value=StoryDirector.Value(state.tasks,taskId,"");
        return value==nameof(Status.Completed)||value==nameof(Status.Reported);
    }

    public bool TaskAvailable(string id)
    {
        var task=Assignments.FirstOrDefault(item=>item.id==id);
        return task!=null&&!Finished(State,id)&&Eligible(task);
    }

    bool Eligible(PhoneManagementData.Assignment task) =>
        task.prerequisiteTasks.All(id=>Finished(State,id))&&task.requiredItems.All(BuildingKeys.IsCollected);

    public bool Observe(StoryEventKind kind,string target,string value)
    {
        bool changed=false;
        if(kind==StoryEventKind.SequenceCompleted&&target.StartsWith(EncounterPrefix,StringComparison.Ordinal))
        {
            string id=target.Substring(EncounterPrefix.Length);
            if(State.pendingWorkEncounters.Remove(id))
            {
                State.completedWorkEncounters.Add(id);
                changed=true;
            }
        }

        foreach(var task in Assignments)
        {
            if(task.requirements.Length==0||Finished(State,task.id)||!Eligible(task))continue;
            var next=task.requirements.FirstOrDefault(check=>!State.workChecks.Contains(CheckId(task.id,check.id))&&
                (!task.checksInAnyOrder||check.interaction.Matches(kind,target,value)&&check.requiredSignals.All(director.Has)));
            if(next==null||!next.interaction.Matches(kind,target,value)||!next.requiredSignals.All(director.Has))continue;

            State.workChecks.Add(CheckId(task.id,next.id));
            bool complete=task.requirements.All(check=>State.workChecks.Contains(CheckId(task.id,check.id)));
            StoryDirector.SetValue(State.tasks,task.id,(complete?task.completionStatus:Status.InProgress).ToString());
            director.Run(next.actions);
            if(complete)director.Run(task.onCompletion);
            changed=true;
        }

        foreach(var encounter in Encounters)
        {
            if(!encounter.trigger.Matches(kind,target,value)||State.pendingWorkEncounters.Contains(encounter.id)||
                State.completedWorkEncounters.Contains(encounter.id)||!encounter.prerequisiteTasks.All(id=>Finished(State,id))||
                !encounter.requiredSignals.All(director.Has))continue;
            State.pendingWorkEncounters.Add(encounter.id);
            changed=true;
        }
        return changed;
    }

    public void Tick(float seconds)
    {
        var encounter=Encounters.Where(item=>State.pendingWorkEncounters.Contains(item.id)&&
                item.poweredCircuits.All(BuildingPower.IsPowered)&&
                (string.IsNullOrEmpty(item.startArea)||director.IsInArea(item.startArea)))
            .OrderByDescending(item=>item.priority).FirstOrDefault();
        if(encounter==null||encounter.id!=delayedEncounter)
        {
            delayedEncounter=encounter?.id;
            elapsed=0;
        }
        if(encounter!=null)
        {
            elapsed+=seconds;
            if(elapsed<encounter.delay)return;
            delayedEncounter=null;
            director.StartWorkEncounter(EncounterPrefix+encounter.id,encounter.cues);
            return;
        }
        if(State.pendingWorkEncounters.Count==0&&Assignments.All(task=>!task.requiredForCloseout||Finished(State,task.id))&&
            Encounters.All(item=>!item.requiredForCloseout||State.completedWorkEncounters.Contains(item.id))&&
            (State.night!=1||!State.officeDesk.VisitorNeedsRegister))
            director.Emit(NightDefinition.WorkCompleteSignal);
    }

    public static void RestoreChecks(NightState state,PhoneManagementData.Assignment task,int count)
    {
        foreach(var check in task.requirements.Take(count))
            state.workChecks.Add(CheckId(task.id,check.id));
        if(count>0)
            StoryDirector.SetValue(state.tasks,task.id,(count>=task.requirements.Length?task.completionStatus:Status.InProgress).ToString());
    }

    static string CheckId(string taskId,string requirementId)=>taskId+"/"+requirementId;
}
