#if UNITY_EDITOR
using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Asset/event-state regression checks. These do not certify scene reachability or replace playthroughs.
public static class NarrativeFlowChecks
{
    public static string Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Run flow checks outside Play mode.");
        var report=new StringBuilder("Narrative event-state diagnostics (not a production playthrough)\n");
        var root=new GameObject("Temporary narrative flow check"){hideFlags=HideFlags.HideAndDontSave};
        root.SetActive(false);
        var director=root.AddComponent<StoryDirector>();
        try
        {
            for(int night=1;night<=7;night++)
            {
                var source=AssetDatabase.LoadAssetAtPath<NightDefinition>($"Assets/Narrative/Resources/Narrative/Night {night}.asset");
                Require(source!=null&&source.management!=null,$"Night {night}: definition missing");
                var definition=UnityEngine.Object.Instantiate(source);
                var data=UnityEngine.Object.Instantiate(source.management);
                try
                {
                    definition.management=data;
                    definition.workEncounters=Array.Empty<WorkEncounter>();
                    director.definition=definition;
                    var jobs=data.assignments;
                    Require(jobs.Select(job=>job.id).Distinct().Count()==jobs.Length,$"Night {night}: duplicate task IDs");
                    foreach(var job in jobs)
                    {
                        Require(job.prerequisiteTasks.All(id=>jobs.Any(other=>other.id==id)),job.id+": missing prerequisite");
                        Require(job.requirements.Select(check=>check.id).Distinct().Count()==job.requirements.Length,job.id+": duplicate check IDs");
                        Require(!job.requiredForCloseout||job.requirements.Length>0,job.id+": required task has no checks");
                        // Tests supply events only. Scene effects and inventory acquisition need a real playthrough.
                        job.onCompletion=Array.Empty<NarrativeAction>();
                        job.requiredItems=Array.Empty<string>();
                        foreach(var check in job.requirements)check.actions=Array.Empty<NarrativeAction>();
                    }
                    var reached=new System.Collections.Generic.HashSet<string>();
                    while(true)
                    {
                        var ready=jobs.Where(job=>!reached.Contains(job.id)&&job.prerequisiteTasks.All(reached.Contains)).ToArray();
                        if(ready.Length==0)break;
                        foreach(var job in ready)reached.Add(job.id);
                    }
                    Require(reached.Count==jobs.Length,$"Night {night}: cyclic task prerequisites");
                    foreach(var job in jobs)
                    {
                        var state=new NightState{night=night};
                        bool initiallyVisible=job.prerequisiteTasks.Length==0&&string.IsNullOrEmpty(job.revealSignal);
                        Require(NarrativeWork.Revealed(state,job)==initiallyVisible,job.id+": incorrect initial visibility");
                        foreach(string id in job.prerequisiteTasks)
                            StoryDirector.SetValue(state.tasks,id,"Completed");
                        if(!string.IsNullOrEmpty(job.revealSignal))
                        {
                            Require(!NarrativeWork.Revealed(state,job),job.id+": revealed before introduction");
                            state.signals.Add(job.revealSignal);
                        }
                        Require(NarrativeWork.Revealed(state,job),job.id+": did not reveal after prerequisites");
                        StoryDirector.SetValue(state.tasks,job.id,"Completed");
                        state.signals.Clear();
                        Require(NarrativeWork.Revealed(state,job),job.id+": completed task disappears after restore");
                    }
                    for(int seed=0;seed<128;seed++)
                    {
                        var random=new System.Random(night*1000+seed);
                        director.state=new NightState{night=night};
                        foreach(var job in jobs.Where(job=>job.requirements.Length==0))
                            StoryDirector.SetValue(director.state.tasks,job.id,"Completed");
                        var work=new NarrativeWork(director);
                        int limit=jobs.Sum(job=>job.requirements.Length)+jobs.Length;
                        while(jobs.Any(job=>!NarrativeWork.Finished(director.state,job.id))&&limit-->0)
                        {
                            var ready=jobs.Where(job=>!NarrativeWork.Finished(director.state,job.id)&&
                                job.prerequisiteTasks.All(id=>NarrativeWork.Finished(director.state,id))).ToArray();
                            Require(ready.Length>0,$"Night {night}: blocked event-state order, seed {seed}");
                            var job=ready[random.Next(ready.Length)];
                            if(!string.IsNullOrEmpty(job.revealSignal)&&!director.Has(job.revealSignal))director.state.signals.Add(job.revealSignal);
                            var remaining=NarrativeWork.RemainingChecks(director.state,job).ToArray();
                            var check=remaining[job.checksInAnyOrder?random.Next(remaining.Length):0];
                            foreach(string signal in check.requiredSignals)
                                if(!director.Has(signal))director.state.signals.Add(signal);
                            if(check.interaction.kind==StoryEventKind.Signal&&!director.Has(check.interaction.target))
                                director.state.signals.Add(check.interaction.target);
                            work.Observe(check.interaction.kind,check.interaction.target,check.interaction.value);
                            int count=director.state.workChecks.Count;
                            work.Observe(check.interaction.kind,check.interaction.target,check.interaction.value);
                            Require(director.state.workChecks.Count==count,job.id+": duplicate event counted twice");
                        }
                        Require(jobs.All(job=>NarrativeWork.Finished(director.state,job.id)),
                            $"Night {night}: incomplete event-state order, seed {seed}");
                    }
                    director.state=new NightState{night=night};
                    foreach(var evidence in MaintenancePhotography.For(director))
                    {
                        Require(!string.IsNullOrWhiteSpace(evidence.Instructions),evidence.Task+": missing photo instructions");
                        Require(!evidence.Required||jobs.Any(job=>job.id==evidence.Task),evidence.Task+": photo has no assignment");
                    }
                    report.AppendLine($"Night {night}: {jobs.Length} assignments; dependency graph/visibility PASS; 128 event orders PASS; photo instructions PASS");
                }
                finally{UnityEngine.Object.DestroyImmediate(data);UnityEngine.Object.DestroyImmediate(definition);}
            }
            Require(MicroHorror.Cues.Select(cue=>cue.id).Distinct().Count()==MicroHorror.Cues.Length,"Duplicate environmental cue IDs");
            foreach(int night in new[]{5,6,7})
                foreach(var phase in new[]{MicroHorror.Phase.Arrival,MicroHorror.Phase.Work,MicroHorror.Phase.AfterTask,MicroHorror.Phase.Closeout})
                    Require(MicroHorror.Cues.Any(cue=>cue.night==night&&cue.phase==phase),$"Night {night}: missing {phase} cues");
            report.AppendLine("Late-night scare phase coverage and unique cue IDs PASS");
            report.AppendLine("896 event orders checked. Scene interactions, dialogue playback, death/retry and ending require production playthrough validation.");
            return report.ToString();
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    static void Require(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }
}
#endif
