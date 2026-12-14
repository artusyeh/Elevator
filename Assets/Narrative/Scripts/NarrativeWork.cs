using System;
using System.Linq;
using System.Collections.Generic;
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
    Vector3 previousPatrolPosition;
    bool hasPatrolPosition;
    int lastEvidenceCount=-1;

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
        return task!=null&&!Finished(State,id)&&Eligible(task)&&Revealed(State,task);
    }

    internal static bool Revealed(NightState state,PhoneManagementData.Assignment task)=>
        Finished(state,task.id)||task.prerequisiteTasks.All(id=>Finished(state,id))&&
        (string.IsNullOrEmpty(task.revealSignal)||state.signals.Contains(task.revealSignal));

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
            foreach(var next in task.requirements)
            {
                if(State.workChecks.Contains(CheckId(task.id,next.id)))continue;
                bool observed=next.interaction.Matches(kind,target,value)||
                    task.checksInAnyOrder&&next.interaction.kind==StoryEventKind.Signal&&
                    director.Has(next.interaction.target);
                if(!observed||!next.requiredSignals.All(director.Has))
                {
                    if(task.checksInAnyOrder)continue;
                    break;
                }
                State.workChecks.Add(CheckId(task.id,next.id));
                bool complete=task.requirements.All(check=>State.workChecks.Contains(CheckId(task.id,check.id)));
                StoryDirector.SetValue(State.tasks,task.id,(complete?task.completionStatus:Status.InProgress).ToString());
                director.Run(next.actions);
                if(complete)director.Run(task.onCompletion);
                changed=true;
                if(!task.checksInAnyOrder)break;
            }
        }

        foreach(var encounter in Encounters)
        {
            bool triggered=encounter.trigger.Matches(kind,target,value)||
                encounter.trigger.kind==StoryEventKind.Signal&&director.Has(encounter.trigger.target);
            if(!triggered||State.pendingWorkEncounters.Contains(encounter.id)||
                State.completedWorkEncounters.Contains(encounter.id)||!encounter.prerequisiteTasks.All(id=>Finished(State,id))||
                !encounter.requiredSignals.All(director.Has))continue;
            State.pendingWorkEncounters.Add(encounter.id);
            changed=true;
        }
        return changed;
    }

    public void TrackPatrol(InteractionScanner scanner)
    {
        if(scanner==null||scanner.gameObject.scene.name!="Apartment")return;
        Vector3 position=scanner.transform.position;
        Vector3 previous=hasPatrolPosition?previousPatrolPosition:position;
        previousPatrolPosition=position;
        hasPatrolPosition=true;
        string prefix="n"+State.night+".patrol.";
        if(!director.Working||scanner.phoneOpen||scanner.menuOpen||scanner.cutscenePlaying||
            State.night==4&&!director.Has("n4.power.restored"))return;
        var delta=Vector3.ProjectOnPlane(position-previous,Vector3.up);
        if(delta.sqrMagnitude<.000001f||delta.sqrMagnitude>.36f||Mathf.Abs(position.y-previous.y)>.16f)return;
        int floor=1+Mathf.RoundToInt(position.y/2.9f);
        if(floor<2||floor>6||Mathf.Abs(position.y-(floor-1)*2.9f)>.4f||Mathf.Abs(position.x)>1.35f||
            director.Has(prefix+floor))return;
        if(State.night==1&&floor is not (2 or 4))return;
        int point=position.z is >=6.05f and <=7.40f?1:position.z is >=8.20f and <=9.60f?2:0;
        if(point==0)return;
        string check=prefix+floor+".checkpoint.";
        if(!director.Has(check+point))director.Emit(check+point);
        if(director.Has(check+1)&&director.Has(check+2))
        {
            director.Emit(prefix+floor);
            if(State.night==4&&Enumerable.Range(2,5).All(level=>director.Has(prefix+level)))
                director.Emit("n4.patrol.done");
        }
    }

    internal static IEnumerable<WorkRequirement> RemainingChecks(NightState state,PhoneManagementData.Assignment task)
        => task.requirements.Where(check=>!state.workChecks.Contains(CheckId(task.id,check.id)));

    bool OrdinaryWorkComplete=>Assignments.All(task=>!task.requiredForCloseout||Finished(State,task.id))&&
        Encounters.All(item=>!item.requiredForCloseout||State.completedWorkEncounters.Contains(item.id))&&
        (State.night!=1||!State.officeDesk.VisitorNeedsRegister)&&
        (director.AcceptsVisitorHandover||!State.officeDesk.signedIn.Any(row=>row.RequiresSignIn&&!row.left));
    public bool CanClose=>OrdinaryWorkComplete&&!director.NeedsMaintenanceEvidence;

    public void Tick(float seconds,bool allowEncounters)
    {
        // An ambient scare can be missed if Aki leaves 4F by a different route.
        // Keep the usual elevator and stair triggers, but never send her back for it.
        if(State.night==1&&Finished(State,"light.4")&&director.IsInArea("office.zone")&&
            !State.pendingWorkEncounters.Contains("fourth-floor-slam")&&
            !State.completedWorkEncounters.Contains("fourth-floor-slam"))
            State.completedWorkEncounters.Add("fourth-floor-slam");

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
            if(!allowEncounters)return;
            elapsed+=seconds;
            if(elapsed<encounter.delay)return;
            delayedEncounter=null;
            director.StartWorkEncounter(EncounterPrefix+encounter.id,encounter.cues);
            return;
        }
        if(!OrdinaryWorkComplete||director.Has(NightDefinition.WorkCompleteSignal))return;
        if(!director.NeedsMaintenanceEvidence)
        {
            director.Emit(NightDefinition.WorkCompleteSignal);
            return;
        }
        var missing=MaintenancePhotography.Pending(director).Select(item=>item.Label).ToArray();
        if(lastEvidenceCount==missing.Length)return;
        lastEvidenceCount=missing.Length;
        director.Presentation.Objective("Take the maintenance photos",string.Join(" · ",missing));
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
