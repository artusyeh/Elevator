using System;
using System.Collections.Generic;
using System.Linq;
using AlleyStudy;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class StoryDirector
{
    sealed class RetryRecord
    {
        internal string json,reason;
        internal int phase;
        internal bool encounter;
        internal NightState snapshot;
        internal PhonePhotoAlbum.RetryState photos;
    }

    const int RetryHistoryLimit=10;
    readonly List<RetryRecord> retryHistory=new();
    int retryPhase,observedSafeFloor=int.MinValue;
    bool observedSafeOffice;
    string requestedRetryReason,lastRetryResult,finalDescentRestart;
    float nextSafeRetryProbe;

    int CurrentRetryPhase => state?.night!=7?0:
        CurrentId is "leave" or "home"?2:Has("n7.protection.failed")?1:0;

    public void DiscardTemporaryCheckpoint()
    {
        foreach(var entry in retryHistory)entry.photos.Dispose();
        retryHistory.Clear();
        temporaryCheckpoint=null;
        requestedRetryReason=null;
        lastRetryResult=null;
        finalDescentRestart=null;
        retryPhase=0;
        observedSafeFloor=int.MinValue;
        observedSafeOffice=false;
        nextSafeRetryProbe=0;
        lastSafeRetryAt=0;
    }

    void RequestSafeRetry(string reason)
    {
        if(state!=null&&Running&&!IsApartmentShowcase&&!FatalSequenceActive)requestedRetryReason=reason;
    }

    void TickSafeRetry()
    {
        if(Time.unscaledTime<nextSafeRetryProbe||Opening||restoring||GameTransitions.Busy||GameShell.Paused||
           !Running||FatalSequenceActive||IsApartmentShowcase)return;
        nextSafeRetryProbe=Time.unscaledTime+.65f;
        var player=InteractionScanner.Active;
        if(player==null)return;
        bool office=player.gameObject.scene.name=="Apartment"&&!Has("n7.protection.failed")&&IsInArea("office.zone");
        int floor=player.gameObject.scene.name=="Apartment"?Mathf.RoundToInt(player.transform.position.y/2.9f):int.MinValue;
        bool landing=floor>=0&&floor!=int.MinValue&&Mathf.Abs(player.transform.position.x)<1.42f&&
            Mathf.Abs(player.transform.position.y-floor*2.9f)<.30f&&player.transform.position.z is >7.65f and <9.70f;
        if(!office)observedSafeOffice=false;
        if(!CanSaveSafeRetry(player))return;
        string reason=requestedRetryReason;
        if(office&&!observedSafeOffice)reason??="Protected security office";
        if(landing&&floor!=observedSafeFloor)reason??=$"Safe landing · {floor+1}F";
        if(reason==null)return;
        if(RecordRetry(reason,false)!=null)
        {
            requestedRetryReason=null;
            observedSafeOffice=office;
            if(landing)observedSafeFloor=floor;
        }
    }

    bool CanSaveSafeRetry(InteractionScanner player)
    {
        if(state?.night==7&&player.gameObject.scene.name=="Alley"&&!Has("n7.outdoor.escaped"))return false;
        if(RuleEncounterActive||runningSequences.Count!=0||Dialogue.HasMandatory||lateCallbacks?.Active==true||LateEncounterBusy||
           officeLift.InProgress||nightTwoScene?.ScarePlaying==true||nightThreeScene?.RunningSequence==true||
           nightFourScene?.RunningSequence==true||player.documentOpen||player.cutscenePlaying||player.menuOpen)return false;
        if(player.transform.position.y<-.45f&&player.gameObject.scene.name=="Apartment")return false;
        var lift=Binding("lift")?.elevator;
        if(lift!=null&&(lift.EmergencyHold||lift.Moving&&lift.IsInside(player.transform)))return false;
        return lateNightScene?.RetryPatrolSafe(player)!=false;
    }

    string RecordRetry(string reason,bool encounter,Vector3? position=null,Vector3? look=null,
        string[] objects=null,string spawn=null,RetryPatrolState savedPatrol=null,int? liftFloor=null)
    {
        if(!Running||Opening||restoring||FatalSequenceActive||IsApartmentShowcase)return null;
        var player=InteractionScanner.Active;
        if(player==null||player.gameObject.scene!=SceneManager.GetActiveScene())return null;
        state.stepId=CurrentId;
        SnapshotWorld();
        var copy=JsonUtility.FromJson<NightState>(JsonUtility.ToJson(state));
        if(copy.scene is not ("Apartment" or "Alley")||copy.corruption>=100)return null;
        var lift=Binding("lift")?.elevator??FindFirstObjectByType<ElevatorController>();
        if(lift!=null)
        {
            copy.elevatorFloor=lift.currentFloor;
            copy.retryElevatorDoors=lift.Moving?1:lift.DoorAmount;
            if(copy.playerInElevator&&(lift.Moving||lift.EmergencyHold||!lift.HasPower||
               reason is "n3.time" or "n3.white" or "n3.banging"))
            {
                if(!encounter||!lift.HasPower||lift.Landing(lift.currentFloor)==null)return null;
                var landing=lift.Landing(lift.currentFloor);
                position=landing.TransformPoint(new Vector3(0,.055f,-1.33f));
                look=landing.position+Vector3.up;
                copy.retryElevatorDoors=1;
            }
        }
        if(position==null&&Binding(spawn) is NarrativeBinding mark)
        {
            position=mark.transform.position;
            copy.playerRotation=mark.transform.eulerAngles;
            copy.eyeRotation=Vector3.zero;
        }
        if(position is Vector3 target)
        {
            copy.playerPosition=target;
            copy.playerInElevator=false;
            if(look is Vector3 focus)
            {
                var heading=Vector3.ProjectOnPlane(focus-target,Vector3.up);
                if(heading.sqrMagnitude>.01f)copy.playerRotation=Quaternion.LookRotation(heading).eulerAngles;
                copy.eyeRotation=Vector3.zero;
            }
        }
        if(liftFloor is int resetFloor)
        {
            copy.elevatorFloor=resetFloor;
            copy.retryElevatorDoors=1;
        }
        if(!ValidRetryGround(player,copy.playerPosition))return null;
        copy.validateRetryArrival=true;
        CaptureRetryConditions(copy,objects??Array.Empty<string>());
        var phone=player.GetComponentInChildren<PhoneControls>(true);
        copy.retryPhonePage=phone?.applications?.CurrentPage??PhoneApplications.Page.Home;
        copy.retryFlashlight=phone?.flashlight?.IsOn==true;
        copy.retryPatrol=savedPatrol??lateNightScene?.CaptureRetryPatrol(player);
        int phase=CurrentRetryPhase;
        var last=retryHistory.LastOrDefault();
        if(!encounter&&last!=null&&!last.encounter&&last.phase==phase&&last.reason==reason&&
           last.snapshot.scene==copy.scene&&last.snapshot.stepId==copy.stepId&&
           Time.unscaledTime-lastSafeRetryAt<2.5f&&
           last.snapshot.workChecks.Count==copy.workChecks.Count&&last.snapshot.keys.Count==copy.keys.Count&&
           last.snapshot.messages.Count==copy.messages.Count&&
           last.snapshot.signals.Count(signal=>signal.StartsWith("photo.evidence.",StringComparison.Ordinal))==
               copy.signals.Count(signal=>signal.StartsWith("photo.evidence.",StringComparison.Ordinal))&&
           Vector3.SqrMagnitude(last.snapshot.playerPosition-copy.playerPosition)<1.4f*1.4f)return null;
        var json=JsonUtility.ToJson(copy);
        retryHistory.Add(new RetryRecord{json=json,reason=reason,phase=phase,encounter=encounter,snapshot=copy,
            photos=new PhonePhotoAlbum.RetryState(PhonePhotos)});
        while(retryHistory.Count>RetryHistoryLimit)
        {
            int oldest=retryHistory.FindIndex(0,retryHistory.Count-1,item=>item.encounter&&item.json!=finalDescentRestart);
            if(oldest<0)oldest=retryHistory.FindIndex(0,retryHistory.Count-1,item=>item.json!=finalDescentRestart);
            ForgetRetry(oldest);
        }
        if(!encounter)
        {
            lastSafeRetryAt=Time.unscaledTime;
            temporaryCheckpoint=json;
            retryPhase=Mathf.Max(retryPhase,phase);
        }
        return json;
    }

    float lastSafeRetryAt;

    static bool ValidRetryGround(InteractionScanner player,Vector3 position)
    {
        if(!Finite(position))return false;
        var hits=Physics.RaycastAll(position+Vector3.up*.24f,Vector3.down,.74f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        if(!hits.Any(hit=>hit.normal.y>.45f&&!hit.transform.IsChildOf(player.transform)))return false;
        var body=player.GetComponent<CharacterController>();
        if(body==null)return true;
        float radius=body.radius*.83f;
        Vector3 centre=position+Vector3.up*body.center.y;
        float half=Mathf.Max(0,body.height*.5f-radius-.085f);
        return !Physics.OverlapCapsule(centre-Vector3.up*half,centre+Vector3.up*half,radius,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).Any(hit=>!hit.transform.IsChildOf(player.transform));
    }

    static bool Finite(Vector3 value)=>float.IsFinite(value.x)&&float.IsFinite(value.y)&&float.IsFinite(value.z);

    void ForgetRetry(int index)
    {
        var entry=retryHistory[index];
        if(temporaryCheckpoint==entry.json)temporaryCheckpoint=null;
        if(finalDescentRestart==entry.json)finalDescentRestart=null;
        entry.photos.Dispose();
        retryHistory.RemoveAt(index);
    }

    bool ReadRetry(string json,out NightState loaded,out NightDefinition savedNight)
    {
        loaded=null;savedNight=null;
        if(state==null||string.IsNullOrEmpty(json))return false;
        try{loaded=JsonUtility.FromJson<NightState>(json);}
        catch(ArgumentException){return false;}
        if(loaded==null||loaded.night!=state.night||loaded.completed||loaded.scene is not ("Apartment" or "Alley")||
           !Finite(loaded.playerPosition)||!Finite(loaded.playerRotation)||!Finite(loaded.eyeRotation)||
           !float.IsFinite(loaded.corruption)||loaded.corruption<0||loaded.corruption>=100)return false;
        if(loaded.night==7&&retryPhase>0&&(loaded.signals?.Contains("n7.protection.failed")!=true||
           retryPhase>1&&loaded.stepId is not ("leave" or "home")))return false;
        savedNight=GetNight(loaded.night);
        return savedNight!=null&&PrepareCheckpoint(loaded,savedNight);
    }

    internal void MarkEscapeRetry(string reason)
    {
        var player=InteractionScanner.Active;
        if(player!=null&&CanSaveSafeRetry(player)&&RecordRetry(reason,false)!=null)requestedRetryReason=null;
        else RequestSafeRetry(reason);
    }

    internal string CapturePursuitRetry()
    {
        if(state.night==7&&Has("n7.escape.key")&&!Has("n7.escape.ready")&&finalDescentRestart!=null)
            return finalDescentRestart;
        var player=InteractionScanner.Active;
        if(player==null||player.gameObject.scene.name!="Apartment")return null;
        for(int index=retryHistory.Count-1;index>=0;index--)
        {
            var anchor=retryHistory[index];
            var saved=anchor.snapshot;
            if(anchor.encounter||saved.scene!="Apartment"||saved.playerInElevator||
               saved.retryPatrol==null||Vector3.Distance(saved.playerPosition,saved.retryPatrol.position)<10)
                continue;
            // Keep work and escape milestones from this attempt while restoring
            // Aki and the patrol to a previously verified separation.
            var facing=Quaternion.Euler(saved.playerRotation)*Vector3.forward;
            var checkpoint=RecordRetry(anchor.reason,true,saved.playerPosition,saved.playerPosition+facing,
                savedPatrol:saved.retryPatrol);
            if(checkpoint!=null)return checkpoint;
        }
        return null;
    }

    internal void RememberFinalDescentStart(Vector3 roomPosition,Vector3 keyPosition)
    {
        var player=InteractionScanner.Active;
        if(player==null||state.night!=7||Has("n7.escape.key"))return;
        var patrol=lateNightScene?.CaptureRetryPatrol(player);
        if(patrol==null||Vector3.Distance(patrol.position,roomPosition)<10)
        {
            patrol=retryHistory.LastOrDefault(entry=>entry.snapshot.scene=="Apartment"&&
                entry.snapshot.retryPatrol is { } nearby&&Vector3.Distance(nearby.position,roomPosition)>=10)
                ?.snapshot.retryPatrol;
        }
        // Capture before mutating any pickup or descent flags. A capture on
        // the way down repeats the pickup and the 6F-to-3F lift interruption.
        string checkpoint=RecordRetry("Room 602 · before the override key",true,
            roomPosition,keyPosition,savedPatrol:patrol,liftFloor:6);
        if(checkpoint!=null)finalDescentRestart=checkpoint;
    }

    internal void MarkOfficeCctvRetry()
    {
        var player=InteractionScanner.Active;
        if(player==null||!IsInArea("office.zone")||Has("n7.protection.failed")||
           lateNightScene?.RetryPatrolSafe(player)==false)return;
        if(RecordRetry("Before the security office CCTV anomaly",false)!=null)requestedRetryReason=null;
    }

    static void CaptureRetryDoors(NightState copy)
    {
        copy.retryDoors.Clear();
        void Save(Component door,string kind,bool locked,bool open)
        {
            if(door.gameObject.scene.name!=copy.scene)return;
            copy.retryDoors.Add(new RetryDoorState{kind=kind,name=door.name,position=door.transform.position,locked=locked,open=open});
        }
        foreach(var door in FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None))Save(door,"door",door.locked,door.open);
        foreach(var door in FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None))Save(door,"room",door.locked,false);
        foreach(var door in FindObjectsByType<RoomGateLatch>(FindObjectsSortMode.None))Save(door,"gate",door.locked,door.open);
        foreach(var door in FindObjectsByType<MaintenanceDoor>(FindObjectsSortMode.None))Save(door,"maintenance",false,door.open);
    }

    void ApplyRetryDoors()
    {
        if(state.retryDoors==null||state.retryDoors.Count==0)return;
        RetryDoorState Get(Component door,string kind)=>state.retryDoors.Find(saved=>saved.kind==kind&&saved.name==door.name&&
            (door.transform.position-saved.position).sqrMagnitude<.012f);
        foreach(var door in FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None))
            if(Get(door,"door") is RetryDoorState saved){door.SetLocked(saved.locked);door.open=saved.open;door.Tick(5);}
        foreach(var door in FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None))
            if(Get(door,"room") is RetryDoorState saved)door.locked=saved.locked;
        foreach(var door in FindObjectsByType<RoomGateLatch>(FindObjectsSortMode.None))
            if(Get(door,"gate") is RetryDoorState saved){door.locked=saved.locked;door.open=saved.open;door.Tick(5);}
        foreach(var door in FindObjectsByType<MaintenanceDoor>(FindObjectsSortMode.None))
            if(Get(door,"maintenance") is RetryDoorState saved)door.open=saved.open;
        Physics.SyncTransforms();
    }

    void ApplyRetryPlayerState()
    {
        var player=InteractionScanner.Active;
        if(player==null)return;
        var phone=player.GetComponentInChildren<PhoneControls>(true);
        if(phone!=null)
        {
            phone.SetOpen(false);
            phone.SetFlashlight(state.retryFlashlight);
            var page=state.retryPhonePage;
            // The player resumes in control. Reopening the phone must not expose a rule answer or an old dialogue modal.
            if(page is PhoneApplications.Page.Regulations or PhoneApplications.Page.Conversation)page=PhoneApplications.Page.Home;
            phone.applications?.Open(page);
        }
        lateNightScene?.RestoreRetryPatrol(state.retryPatrol);
    }

    System.Collections.IEnumerator RecoverBlockedRetry(string rejected)
    {
        var player=InteractionScanner.Active;
        if(player!=null)player.cutscenePlaying=true;
        while(GameTransitions.Busy)yield return null;
        for(int i=retryHistory.Count-1;i>=0;i--)
            if(retryHistory[i].json==rejected)ForgetRetry(i);
        if(temporaryCheckpoint==rejected)temporaryCheckpoint=null;
        restoring=false;
        if(!LoadHorrorCheckpoint(null,out _)&&player!=null)player.cutscenePlaying=false;
    }

#if UNITY_EDITOR
    public string[] DevelopmentRetryHistory=>retryHistory.AsEnumerable().Reverse().Select(entry=>
    {
        bool valid=ReadRetry(entry.json,out _,out _);
        var snapshot=entry.snapshot;
        int complete=GetNight(snapshot.night)?.management?.assignments.Count(item=>
            NarrativeWork.Finished(snapshot,item.id))??0;
        string current=horror?.ActiveRetry??temporaryCheckpoint;
        return $"{(entry.json==current?"Current · ":"")}{entry.reason} · {snapshot.scene} {snapshot.playerPosition:F2}\n"+
            $"{snapshot.stepId} · {complete} completed assignments · corruption {snapshot.corruption:F1} · "+
            $"{(snapshot.retryPatrol==null?"no active patrol":((EntityPatrol.Mode)snapshot.retryPatrol.mode).ToString())} · {(valid?"eligible":"unavailable")}";
    }).ToArray();
    public string DevelopmentRetryResult=>lastRetryResult;
    public string DevelopmentRetryDetails(int index)
    {
        if(index<0||index>=retryHistory.Count)return "";
        var entry=retryHistory[retryHistory.Count-1-index];
        var saved=entry.snapshot;
        var tasks=GetNight(saved.night)?.management?.assignments;
        string work=tasks==null?"":string.Join("\n",tasks.Select(task=>task.title+" · "+
            Value(saved.tasks,task.id,task.status.ToString())));
        string threat=saved.retryPatrol==null?"Patrol is absent or restarts at its authored entrance.":
            $"Patrol at {saved.retryPatrol.position:F2}, waypoint {saved.retryPatrol.waypoint+1}.";
        return $"{(entry.encounter?"Encounter replay":"Safe checkpoint")} · Lift stop {saved.elevatorFloor}\n{threat}\n{work}";
    }
    public bool RestoreDevelopmentRetry(int index) => IsDevelopmentPreview&&index>=0&&index<retryHistory.Count&&
        RestoreCheckpoint(retryHistory[retryHistory.Count-1-index].json,LoadingStyle.Seam);
#endif
}
