using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-400)]
public sealed class StoryDirector : MonoBehaviour
{
    public static StoryDirector Active {get;private set;}
    public static event Action Changed;
    public NightDefinition definition;
    [NonSerialized]public NightState state;
    public NarrativePresentation Presentation {get;private set;}
    public DialoguePlayer Dialogue {get;private set;}
    public bool IsApartmentShowcase {get;private set;}
    public static DialogueControls DialogueRestrictions => Active != null && Active.Dialogue != null
        ? Active.Dialogue.Restrictions : DialogueControls.None;
    public bool Opening {get;private set;}
    public bool Running=>state!=null&&!state.completed;
    public string CurrentId=>Running&&state.index<definition.beats.Length?definition.beats[state.index].id:"complete";
    public DateTime Clock=>DateTime.ParseExact(definition.date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture).AddSeconds(state.seconds);
    public string ClockText=>Clock.ToString("HH:mm");
    public string ManagementNoticeTitle=>state!=null&&state.hasManagementNotice?state.managementNoticeTitle:definition.managementNoticeTitle;
    public string ManagementNotice=>state!=null&&state.hasManagementNotice?state.managementNotice:definition.managementNotice;
    public string ShiftStatus=>state!=null&&(state.completed||Has("leave.allowed")||Has("shift.completed"))?"Completed":state!=null&&(state.completedSteps.Contains("begin")||Has("shift.active"))?"Active":"Awaiting sign-in";
    public void SetManagementNotice(string title,string body){if(state==null)return;state.hasManagementNotice=true;state.managementNoticeTitle=title??"";state.managementNotice=body??"";Changed?.Invoke();}
    public bool AllowLeave=>state==null||state.completed||Has("leave.allowed");
    bool advancing,restoring,waitingForBeatPause;
    [Min(10)]public float idleReminderSeconds=60;
    float inactivity,reminderCooldown;
    Vector3 lastPlayerPosition;
    long eventCounter;
    struct RecentEvent{public long serial;public StoryEventKind kind;public string target,value;}
    readonly List<RecentEvent> recentEvents=new List<RecentEvent>();
    readonly Dictionary<string,NarrativeBinding> bindings=new Dictionary<string,NarrativeBinding>();
    string resumeScene;
    bool skipOpeningRequested;
    readonly HashSet<string> runningSequences=new HashSet<string>();
    float nextUiClock;
    public static string CheckpointPath {
        get {
#if UNITY_EDITOR
            string directory=Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY");
            return string.IsNullOrWhiteSpace(directory)
                ? Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/NarrativeCheckpoints/Night.json"))
                : Path.Combine(directory,"Night.json");
#else
            return Path.Combine(Application.persistentDataPath,"Night.json");
#endif
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){Active=null;Changed=null;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Boot()
    {
        var scene=SceneManager.GetActiveScene().name;if(scene!="Alley"&&scene!="Apartment"||Active!=null)return;
        var prefab=Resources.Load<GameObject>("Narrative/Narrative Runtime");if(prefab!=null)Instantiate(prefab);
    }
    void Awake()
    {
        if(Active!=null&&Active!=this){Destroy(gameObject);return;}
        Active=this;DontDestroyOnLoad(gameObject);
        Presentation=GetComponentInChildren<NarrativePresentation>(true);
        Dialogue=gameObject.AddComponent<DialoguePlayer>();
        Dialogue.Initialize(Presentation.subtitle);
    }
    void OnEnable(){SceneManager.sceneLoaded+=Loaded;InteractionScanner.Interacted+=Interacted;BuildingKeys.Changed+=KeysChanged;ChairSeat.OccupancyChanged+=SeatChanged;ElevatorController.Arrived+=LiftArrived;PhoneBattery.DockChanged+=PhoneDockChanged;}
    void OnDisable(){SceneManager.sceneLoaded-=Loaded;InteractionScanner.Interacted-=Interacted;BuildingKeys.Changed-=KeysChanged;ChairSeat.OccupancyChanged-=SeatChanged;ElevatorController.Arrived-=LiftArrived;PhoneBattery.DockChanged-=PhoneDockChanged;if(Active==this)Active=null;}
    void Start()
    {
        if(state!=null&&state.signals!=null)return;
#if ELEVATOR_APARTMENT_SHOWCASE
        StartApartmentShowcase();
#else
        StartNight(1,false);
#endif
    }
#if UNITY_EDITOR || ELEVATOR_APARTMENT_SHOWCASE
    public void StartApartmentShowcase()
    {
        if(SceneManager.GetActiveScene().name!="Apartment")
            throw new InvalidOperationException("The apartment preview must start in Apartment.");
        IsApartmentShowcase=true;
        BeginNight(ApartmentShowcase.Create(GetNight(1)),false);
        var entrance=GameObject.Find("Apartment").transform.Find("Entrance Spawn");
        Warp(entrance.position,Vector3.zero,Vector3.zero);
        Debug.Log("Apartment presentation started at the lobby entrance.");
    }
#endif
    public void StartNight(int number,bool loadArrival=true)
    {
        var requested=GetNight(number);
        if(requested==null){Debug.LogWarning("Night "+number+" has no authored definition.");return;}
        BeginNight(requested,loadArrival);
    }
    static NightDefinition GetNight(int number)=>number>=1&&number<=7?Resources.Load<NightDefinition>("Narrative/Night "+number):null;
    bool PlaysOpeningHere=>IsApartmentShowcase||SceneManager.GetActiveScene().name=="Alley";
    void BeginNight(NightDefinition requested,bool loadArrival,PhoneStoryMessage[] carriedMessages=null)
    {
        StopAllCoroutines();runningSequences.Clear();waitingForBeatPause=false;skipOpeningRequested=false;Opening=false;restoring=true;
        definition=requested;
        state=new NightState{night=requested.nightNumber,seconds=definition.startSeconds,battery=definition.startingBattery};
        foreach(var message in (carriedMessages??Array.Empty<PhoneStoryMessage>()).Concat(definition.history??Array.Empty<PhoneStoryMessage>()))
            state.messages.Add(new PhoneStoryMessage{id=message.id,contact=message.contact,time=message.time,body=message.body,outgoing=message.outgoing,read=message.read});
        BuildingKeys.Restore(new string[0]);BuildingPower.RestoreState(new NarrativeValue[0],true);CctvSystem.RestoreSelections(new NarrativeValue[0]);
        var phone=FindFirstObjectByType<PhoneBattery>();if(phone!=null)phone.ResetForNight(definition.startingBattery);
        Presentation.ResetView();restoring=false;Rebind();
        if(loadArrival){Opening=true;Presentation.blackout.gameObject.SetActive(true);Presentation.blackout.alpha=1;resumeScene="start";SceneManager.LoadScene("Alley");}
        else{Opening=PlaysOpeningHere;if(Opening){Presentation.blackout.gameObject.SetActive(true);Presentation.blackout.alpha=1;var scanner=InteractionScanner.Active;if(scanner!=null)scanner.cutscenePlaying=true;}StartCoroutine(BeginOpening());}
    }
    IEnumerator BeginOpening()
    {
        yield return null;Opening=PlaysOpeningHere;
        if(Opening&&!skipOpeningRequested)yield return Presentation.Opening(definition);skipOpeningRequested=false;Presentation.blackout.alpha=0;Presentation.blackout.gameObject.SetActive(false);var scanner=InteractionScanner.Active;if(scanner!=null)scanner.cutscenePlaying=false;
        Opening=false;EnterBeat();AfterOpening();
    }
    void Loaded(Scene scene,LoadSceneMode mode)
    {
        if(state==null)return;Dialogue.DropOptional();PhoneInstaller.Install();Rebind();
        if(resumeScene=="start"){resumeScene=null;var scanner=InteractionScanner.Active;if(scanner!=null)scanner.cutscenePlaying=true;StartCoroutine(BeginOpening());return;}
        ApplyWorld();
        if(resumeScene=="checkpoint"||resumeScene=="jump")
        {
            bool jumping=resumeScene=="jump";if(jumping){var spawn=Binding(definition.beats[state.index].spawnBinding);if(spawn!=null){state.playerPosition=spawn.transform.position;state.playerRotation=spawn.transform.eulerAngles;state.eyeRotation=Vector3.zero;}state.playerInElevator=false;}
            restoring=true;BuildingKeys.Restore(state.keys);BuildingPower.RestoreState(state.circuits,state.mainPower);CctvSystem.RestoreSelections(state.cctv);
            var phone=FindFirstObjectByType<PhoneBattery>();if(phone!=null)phone.RestoreStoryState(state.battery,state.dockId);
            var lift=FindFirstObjectByType<ElevatorController>();if(lift!=null)lift.RestoreAtFloor(state.elevatorFloor);
            Warp(state.playerInElevator&&lift!=null?lift.cabin.TransformPoint(state.playerCabinLocal):state.playerPosition,state.playerRotation,state.eyeRotation);restoring=false;resumeScene=null;
            if(CurrentId=="telephone"){var telephone=FindFirstObjectByType<NarrativeTelephone>();if(telephone!=null)telephone.Ring();}
            if(state.completed){FinishNight();return;}
            if(jumping){EnterBeat();Evaluate();}else{RecallObjective();Run(definition.beats[state.index].enter.Where(a=>a.kind==NarrativeActionKind.Sound||a.kind==NarrativeActionKind.Fade||a.kind==NarrativeActionKind.Dialogue&&definition.dialogue?.Find(a.target)?.mandatory==true).ToArray());Evaluate();}
        }
        StartCoroutine(AfterArrival(scene.name));
    }
    IEnumerator AfterArrival(string scene){yield return null;Signal("scene."+scene);Publish(StoryEventKind.AreaEntered,scene);KeysChanged();Changed?.Invoke();}
    public void Rebind(){bindings.Clear();foreach(var item in FindObjectsByType<NarrativeBinding>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(!string.IsNullOrEmpty(item.id))bindings[item.id]=item;}
    public NarrativeBinding Binding(string id){NarrativeBinding item;return !string.IsNullOrEmpty(id)&&bindings.TryGetValue(id,out item)?item:null;}
    bool DialogueSuspended => Time.timeScale<=0 || Presentation.Reading ||
        InteractionScanner.Active!=null && InteractionScanner.Active.menuOpen;
    void Update(){Dialogue.SetSuspended(DialogueSuspended);Tick(Time.unscaledDeltaTime);}
    void AfterOpening()
    {
        string scene=SceneManager.GetActiveScene().name;
        Signal("scene."+scene);
        Publish(StoryEventKind.AreaEntered,scene);
    }
    public void Tick(float seconds)
    {
        if(!Running||Opening||restoring||Time.timeScale<=0)return;var scan=InteractionScanner.Active;if(scan!=null&&(scan.menuOpen||scan.cutscenePlaying||scan.documentOpen))return;
        state.beatSeconds+=Mathf.Max(0,seconds);inactivity+=seconds;reminderCooldown=Mathf.Max(0,reminderCooldown-seconds);
        var keyboard=UnityEngine.InputSystem.Keyboard.current;var mouse=UnityEngine.InputSystem.Mouse.current;
        if(scan!=null){if(Vector3.Distance(scan.transform.position,lastPlayerPosition)>.05f)inactivity=0;lastPlayerPosition=scan.transform.position;}
        if(mouse!=null&&(mouse.leftButton.wasPressedThisFrame||mouse.rightButton.wasPressedThisFrame)||keyboard!=null&&keyboard.anyKey.wasPressedThisFrame)inactivity=0;
        if(inactivity>=idleReminderSeconds)Remind();
        if(Time.unscaledTime>=nextUiClock){nextUiClock=Time.unscaledTime+1;Changed?.Invoke();}
        if(waitingForBeatPause&&(scan==null||!scan.phoneOpen))
        {
            state.completionPauseElapsed+=Mathf.Max(0,seconds);
            if(state.completionPauseElapsed>=definition.beats[state.index].completionPause)Evaluate();
        }
    }
    public bool Has(string signal)=>state!=null&&state.signals.Contains(signal);
    public static void Signal(string id){if(Active!=null)Active.Emit(id);}
    public static void DoorInteraction(Component door, bool? opened, string reason=null, string id=null)
    {
        if(Active==null)return;
        if(string.IsNullOrEmpty(id))
        {
            var binding=door.GetComponent<NarrativeBinding>();
            id=binding!=null?binding.id:door.name;
        }
        Active.Publish(opened.HasValue
            ? opened.Value?StoryEventKind.DoorOpened:StoryEventKind.DoorClosed
            : StoryEventKind.IncorrectInteraction,id,reason);
    }
    public void Emit(string id)
    {
        if(restoring||state==null||Opening||string.IsNullOrEmpty(id))return;
        bool added=!state.signals.Contains(id);if(added)state.signals.Add(id);
        if(id==definition.approachSignal&&CurrentId=="arrival"&&!Has("supervisor.approach"))
        {
            state.signals.Add("supervisor.approach");
            foreach(var message in definition.approachMessages)Send(message.contact,message.body,message.outgoing,message.id);
        }
        Publish(StoryEventKind.Signal,id);if(added)Changed?.Invoke();
    }
    public void Publish(StoryEventKind kind,string target,string value="")
    {
        if(!Running||Opening||restoring)return;eventCounter++;recentEvents.Add(new RecentEvent{serial=eventCounter,kind=kind,target=target,value=value});if(recentEvents.Count>128)recentEvents.RemoveAt(0);
        var beat=definition.beats[state.index];for(int i=0;i<beat.conditions.Length;i++)if(beat.conditions[i].Matches(kind,target,value)&&!state.stepSignals.Contains("condition."+i)){state.stepSignals.Add("condition."+i);inactivity=0;}
        if(kind==StoryEventKind.Signal&&beat.waitForSignals.Contains(target)&&!state.stepSignals.Contains(target)){state.stepSignals.Add(target);inactivity=0;}
        RouteDialogue(kind,target,value,beat.id);
        Evaluate();
    }
    public void RecallObjective(){if(Running){var beat=definition.beats[state.index];Presentation.Objective(beat.objective,beat.guidance);}}
    public void Remind()
    {
        if(!Running||reminderCooldown>0)return;
        reminderCooldown=20;inactivity=0;
        if(!Dialogue.Has("reminder."+CurrentId)) PlayDialogue("reminder."+CurrentId);
        RecallObjective();
    }
    void RouteDialogue(StoryEventKind kind, string target, string value, string step)
    {
        if(definition.dialogue==null)return;
        foreach(var route in definition.dialogue.routes)
        {
            var trigger=route?.trigger;
            if(trigger==null || (!string.IsNullOrEmpty(route.step)&&route.step!=step) || trigger.kind!=kind ||
                (!string.IsNullOrEmpty(trigger.target)&&trigger.target!=target) ||
                (!string.IsNullOrEmpty(trigger.value)&&trigger.value!=value) || Dialogue.Has(route.dialogueId)) continue;
            PlayDialogue(route.dialogueId);
        }
    }
    public bool PlayDialogue(string id, Action finished=null) => QueueDialogue(definition?.dialogue?.Find(id),finished);
    public bool CanStartDialogue(string id)
    {
        var entry=definition?.dialogue?.Find(id);
        return entry!=null && Running && !Dialogue.Has(id) && (!entry.oneTime || !state.heardDialogue.Contains(id));
    }

    bool QueueDialogue(DialogueEntry entry, Action finished)
    {
        if(entry==null || state==null || state.completed)return false;
        var night=state;
        if(entry.oneTime && night.heardDialogue.Contains(entry.id))return false;
        return Dialogue.Enqueue(entry,()=>{
            if(state!=night)return;
            if(entry.oneTime && !night.heardDialogue.Contains(entry.id))night.heardDialogue.Add(entry.id);
            finished?.Invoke();
        });
    }
    public void PlayLegacyDialogue(string speaker,string text,float seconds,string completionId=null)
    {
        var entry=new DialogueEntry {
            id=string.IsNullOrEmpty(completionId)?"legacy."+text:completionId,
            mandatory=!string.IsNullOrEmpty(completionId),
            priority=string.IsNullOrEmpty(completionId)?0:20,
            lines=new[]{new DialogueLine{speaker=speaker,text=text,seconds=seconds}}
        };
        QueueDialogue(entry,string.IsNullOrEmpty(completionId)?null:()=>Publish(StoryEventKind.DialogueCompleted,completionId));
    }
    void RunDialogueAction(NarrativeAction action)
    {
        Action complete=null;
        if(!string.IsNullOrEmpty(action.completionId))
            complete=()=>Publish(StoryEventKind.DialogueCompleted,action.completionId);
        if(PlayDialogue(action.target,complete))return;
        if(definition.dialogue?.Find(action.target)==null)Debug.LogWarning("Unknown dialogue: "+action.target);
        // An already heard one-time entry or an empty edited line must not strand the story.
        complete?.Invoke();
    }
    void Evaluate()
    {
        if(advancing||!Running||Opening||restoring)return;advancing=true;
        try
        {
            int guard=definition.beats.Length+1;
            while(Running&&guard-->0)
            {
                var beat=definition.beats[state.index];if(beat.holdForContinuation||beat.waitForSignals.Any(s=>!state.stepSignals.Contains(s))||Enumerable.Range(0,beat.conditions.Length).Any(i=>!state.stepSignals.Contains("condition."+i)))break;
                if(state.completedSteps.Contains(beat.id))break;
                if(state.completionPauseElapsed<beat.completionPause){waitingForBeatPause=true;break;}
                waitingForBeatPause=false;state.completedSteps.Add(beat.id);Run(beat.exit);
                int next=string.IsNullOrEmpty(beat.nextStepId)?state.index+1:Array.FindIndex(definition.beats,b=>b.id==beat.nextStepId);
                if(next<=state.index){Debug.LogError("Story steps must lead forward in the authored linear sequence: "+beat.id);break;}state.index=next;state.beatSeconds=0;
                if(state.index>=definition.beats.Length){state.completed=true;state.seconds=Mathf.Max(state.seconds,30*3600);FinishNight();break;}
                EnterBeat();if(beat.checkpointOnComplete)SaveCheckpoint();
            }
        }
        finally{advancing=false;}
    }
    void FinishNight()
    {
        if(IsApartmentShowcase)
        {
            Presentation.Finish();
            Presentation.Restrict(true);
            Changed?.Invoke();
            return;
        }
        var next=GetNight(state.night+1);
        if(next!=null)
        {
            SaveCheckpoint();
            BeginNight(next,true,state.messages.ToArray());
            return;
        }
        Presentation.Finish();
        SaveCheckpoint();
        Changed?.Invoke();
    }
    void EnterBeat()
    {
        waitingForBeatPause=false;state.completionPauseElapsed=0;
        state.stepSignals.Clear();var beat=definition.beats[state.index];inactivity=0;
        Run(beat.enter);if(!string.IsNullOrEmpty(beat.supervisorMessage))Send("Supervisor",beat.supervisorMessage);if(!string.IsNullOrEmpty(beat.protagonistDialogue))Presentation.Say("Aki",beat.protagonistDialogue,5);
        if(beat.scriptedSequence!=null)StartCoroutine(PlaySequence(beat.scriptedSequence));RecallObjective();
        for(int i=0;i<beat.conditions.Length;i++){var condition=beat.conditions[i];if(condition.checkCurrentStateOnEnter&&StateMatches(condition))state.stepSignals.Add("condition."+i);}
        if(beat.checkpointOnBegin)SaveCheckpoint();Changed?.Invoke();
    }
    public void Run(NarrativeAction[] actions){if(actions!=null)foreach(var action in actions)Execute(action);}
    public void Execute(NarrativeAction action)
    {
        switch(action.kind)
        {
            case NarrativeActionKind.Message:Send(string.IsNullOrEmpty(action.target)?"Supervisor":action.target,action.text,false,action.completionId);break;
            case NarrativeActionKind.Subtitle:Presentation.Say(action.target,action.text,action.number>0?action.number:4,action.completionId);break;
            case NarrativeActionKind.Dialogue:if(!restoring)RunDialogueAction(action);break;
            case NarrativeActionKind.SetTime:state.seconds=Mathf.Max(state.seconds,action.number);break;
            case NarrativeActionKind.AdvanceTime:state.seconds+=Mathf.Max(0,action.number)*60;break;
            case NarrativeActionKind.TaskStatus:SetValue(state.tasks,action.target,action.text);break;
            case NarrativeActionKind.MaintenanceStatus:SetValue(state.requests,action.target,action.text);break;
            case NarrativeActionKind.Record:AddRecord(action.target,action.text);break;
            case NarrativeActionKind.ManagementNotice:SetManagementNotice(action.target,action.text);break;
            case NarrativeActionKind.SetFlag:if(action.value){if(!Has(action.target))state.signals.Add(action.target);}else state.signals.Remove(action.target);break;
            case NarrativeActionKind.SetCircuit:BuildingPower.SetCircuit(action.circuit,action.value);break;
            case NarrativeActionKind.LightingMood:foreach(var mood in FindObjectsByType<LightingMoodController>(FindObjectsSortMode.None))if(mood.CurrentMood!=(action.value?LightingMoodController.Mood.Horror:LightingMoodController.Mood.Normal))mood.SetHorror(action.value);break;
            case NarrativeActionKind.Sequence:if(action.sequence!=null)StartCoroutine(PlaySequence(action.sequence));break;
            case NarrativeActionKind.Battery:var phone=FindFirstObjectByType<PhoneBattery>();if(phone!=null)phone.SetCharge(action.number);break;
            case NarrativeActionKind.RestrictPlayer:Presentation.Restrict(action.value);break;
            case NarrativeActionKind.Scene:SaveCheckpoint();SceneManager.LoadScene(action.text);break;
            case NarrativeActionKind.Fade:StartCoroutine(FadeAndSignal(action));break;
            case NarrativeActionKind.PhoneCall:Presentation.Say(action.target,action.text,action.number>0?action.number:5,action.completionId);Presentation.Notify("Call · "+action.target);break;
            default:
                var binding=Binding(action.target);if(binding!=null)binding.Apply(action.kind,action.value,action.number,action.text,action.audio,action.completionId);
                if(action.kind==NarrativeActionKind.DoorLock||action.kind==NarrativeActionKind.DoorOpen||action.kind==NarrativeActionKind.SetActive||action.kind==NarrativeActionKind.LightIntensity||action.kind==NarrativeActionKind.Weather||action.kind==NarrativeActionKind.LightFault||action.kind==NarrativeActionKind.CameraFault)
                {state.world.RemoveAll(w=>w.binding==action.target&&w.kind==action.kind);state.world.Add(new NarrativeWorldValue{binding=action.target,kind=action.kind,text=action.text,number=action.number,value=action.value});}
                break;
        }
    }
    IEnumerator PlaySequence(NarrativeSequence sequence)
    {
        if(!runningSequences.Add(sequence.sequenceId))yield break;
        try
        {
            foreach(var cue in sequence.cues)
            {
                if(cue.delay>0)yield return new WaitForSeconds(cue.delay);
                long before=eventCounter;
                Run(cue.actions);
                if(!cue.waitForCompletion)continue;
                float waiting=0;
                while(!(cue.completion.checkCurrentStateOnEnter&&StateMatches(cue.completion)) &&
                    !recentEvents.Any(e=>e.serial>before&&cue.completion.Matches(e.kind,e.target,e.value)))
                {
                    if(cue.completion.kind!=StoryEventKind.DialogueCompleted || !DialogueSuspended)
                        waiting+=Time.unscaledDeltaTime;
                    if(waiting>cue.timeout){Debug.LogWarning("Sequence timed out: "+sequence.sequenceId);yield break;}
                    yield return null;
                }
            }
            Publish(StoryEventKind.SequenceCompleted,sequence.sequenceId);
        }
        finally{runningSequences.Remove(sequence.sequenceId);Presentation.Restrict(false);foreach(var seat in FindObjectsByType<ChairSeat>(FindObjectsSortMode.None))seat.standingLocked=false;}
    }
    IEnumerator FadeAndSignal(NarrativeAction action){yield return Presentation.Fade(action.value?1:0,Mathf.Max(.1f,action.number));if(!string.IsNullOrEmpty(action.completionId))Publish(StoryEventKind.Signal,action.completionId);}
    bool StateMatches(StoryCondition condition)
    {
        if(condition.kind==StoryEventKind.ItemCollected)return BuildingKeys.IsCollected(condition.target);
        if(condition.kind==StoryEventKind.ItemReturned)return !BuildingKeys.IsCollected(condition.target)&&Has("returned."+condition.target);
        if(condition.kind==StoryEventKind.CircuitChanged){var circuit=BuildingPower.Active!=null?BuildingPower.Active.circuits.FirstOrDefault(c=>c!=null&&c.id==condition.target):null;return circuit!=null&&BuildingPower.IsEnabled(circuit)==(condition.value=="on");}
        if(condition.kind==StoryEventKind.Signal&&condition.target=="phone.docked")return PhoneBattery.IsDocked;
        if(condition.kind==StoryEventKind.Signal&&condition.target=="phone.collected")return !PhoneBattery.IsDocked&&Has("phone.was.docked");
        var lift=FindFirstObjectByType<ElevatorController>();
        if(lift!=null){if(condition.kind==StoryEventKind.ElevatorArrived)return !lift.Moving&&lift.currentFloor.ToString()==condition.target;if(condition.kind==StoryEventKind.Signal&&condition.target=="elevator.opened")return !lift.Moving&&lift.DoorAmount>.999f;if(condition.kind==StoryEventKind.Signal&&condition.target=="elevator.closed")return lift.DoorAmount<.001f;}
        return false;
    }
    void SeatChanged(ChairSeat seat,bool occupied){Publish(occupied?StoryEventKind.Sitting:StoryEventKind.Standing,"security.chair");}
    void LiftArrived(int floor){Publish(StoryEventKind.ElevatorArrived,floor.ToString());}
    void PhoneDockChanged(bool docked){if(state==null||restoring)return;if(docked&&!Has("phone.was.docked"))state.signals.Add("phone.was.docked");Publish(StoryEventKind.Signal,docked?"phone.docked":"phone.collected");}
    public void TestSequence(NarrativeSequence sequence){if(sequence!=null)StartCoroutine(PlaySequence(sequence));}
    public static void SetValue(List<NarrativeValue> values,string id,string value){var item=values.Find(v=>v.id==id);if(item==null)values.Add(new NarrativeValue{id=id,value=value});else item.value=value;}
    public static string Value(List<NarrativeValue> values,string id,string fallback){var item=values.Find(v=>v.id==id);return item==null?fallback:item.value;}
    public void SetTask(string id,PhoneManagementData.TaskStatus status){SetValue(state.tasks,id,status.ToString());Changed?.Invoke();}
    public void SetMaintenance(string id,string status){SetValue(state.requests,id,status);Changed?.Invoke();}
    public void AddRecord(string title,string description){state.records.Add(new PhoneManagementData.Record{time=ClockText,title=title,location="Security office",description=description});}
    public void Send(string contact,string body,bool outgoing=false,string messageId=null)
    {
        var message=new PhoneStoryMessage{id=messageId??"message."+state.messages.Count,contact=contact,time=Clock.ToString("yyyy-MM-dd HH:mm"),body=body,outgoing=outgoing,read=outgoing};
        state.messages.Add(message);
        if(!outgoing)Presentation.NotifyMessage(message);
        Changed?.Invoke();
    }
    public bool TryBeginShift()
    {
        if(!Running||Opening||CurrentId!="begin")return false;
        var scanner=InteractionScanner.Active;
        var office=Binding("office.zone")?.GetComponent<BoxCollider>();
        var door=Binding("office.door")?.door;
        if(scanner==null||office==null||!office.bounds.Contains(scanner.transform.position+Vector3.up*.5f)||
            !BuildingKeys.IsCollected("Management")||door==null||door.locked)
        {
            Presentation.Notify("Unlock the security office and sign in inside.");
            return false;
        }
        Signal("shift.begin");
        return CurrentId!="begin";
    }
    public void ReadMessages(string contact){foreach(var message in state.messages.ToArray())if(message.contact==contact&&!message.read){message.read=true;Publish(StoryEventKind.MessageRead,message.id??contact);}Publish(StoryEventKind.MessageRead,contact);}
    public bool TrySubmitReport(string body)
    {
        if(CurrentId!="report"){Presentation.Notify("The shift is not ready to close yet.");return false;}
        var scan=InteractionScanner.Active;var office=Binding("office.zone");
        if(scan==null||office==null||!office.GetComponent<BoxCollider>().bounds.Contains(scan.transform.position+Vector3.up*.5f)){Presentation.Notify("Submit the report from the security office.");return false;}
        if(string.IsNullOrWhiteSpace(body)||body.Trim().Length<12){Presentation.Notify("Please write a short account of your shift.");return false;}
        state.report=body.Trim();AddRecord("Nightly report submitted",state.report);Signal("report.submitted");SaveCheckpoint();return true;
    }
    public bool CanTravel(string destination)
    {
        if(destination=="Alley"&&!AllowLeave){Publish(StoryEventKind.IncorrectInteraction,"shift.exit","working");Remind();return false;}
        if(destination=="Alley"&&PhoneBattery.IsDocked){Presentation.Notify("My phone is still on the desk charger.");return false;}
        if(IsApartmentShowcase)
        {
            if(destination=="Alley"&&CurrentId=="leave")Signal("preview.depart");
            return false;
        }
        return true;
    }
    void KeysChanged(){if(state==null||restoring)return;}
    void Interacted(IInteractionTarget target)
    {
        if(target is CctvMonitor||target is CctvControl)Emit("cctv.inspected");
        if(target is CctvMonitor||target is CctvControl)Publish(StoryEventKind.CctvViewed,"security.monitors");
        var viewed=target as CctvMonitor;var control=target as CctvControl;if(viewed==null&&control!=null)viewed=control.monitor;if(viewed!=null&&viewed.system!=null){var channel=viewed.system.channels[Mathf.Clamp(viewed.ChannelIndex,0,viewed.system.channels.Length-1)];Publish(StoryEventKind.CctvViewed,"camera."+channel.cameraNumber);}
        var key=target as KeyPickup;if(key!=null){bool collected=BuildingKeys.IsCollected(key.keyId);if(!collected&&!Has("returned."+key.keyId))state.signals.Add("returned."+key.keyId);Publish(collected?StoryEventKind.ItemCollected:StoryEventKind.ItemReturned,key.keyId);}
        var door=target as StairAccessDoor;if(door!=null&&!door.locked){var binding=door.GetComponent<NarrativeBinding>();Publish(StoryEventKind.DoorUnlocked,binding!=null?binding.id:door.requiredKeyId);}
        var room=target as RoomAccessLock;var handle=target as RoomDoorHandle;if(room==null&&handle!=null)room=handle.roomLock;if(room!=null&&!room.locked)Publish(StoryEventKind.DoorUnlocked,room.roomNumber);
        var gate=target as RoomGateLatch;if(gate!=null&&!gate.locked)Publish(StoryEventKind.DoorUnlocked,gate.requiredKeyId+".gate");
        var power=target as PowerSwitch;if(power!=null&&power.circuit!=null){Publish(StoryEventKind.CircuitChanged,power.circuit.id,BuildingPower.IsPowered(power.circuit)?"on":"off");if(CurrentId.StartsWith("maintenance.")&&power.circuit.id!="Fourth Floor"||CurrentId.StartsWith("camera.")&&power.circuit.id!="CCTV Cameras")Remind();}
        var component=target as Component;if(component!=null){var binding=component.GetComponent<NarrativeBinding>();Publish(StoryEventKind.Interaction,binding!=null?binding.id:component.name);}
    }
    void ApplyWorld()
    {
        foreach(var value in state.world){var binding=Binding(value.binding);if(binding!=null)binding.Apply(value.kind,value.value,value.number,value.text);}
        foreach(var value in state.doors){var binding=Binding(value.binding);if(binding!=null&&binding.door!=null){binding.door.locked=value.locked;binding.door.open=value.open;binding.door.Tick(5);}}
        foreach(var value in state.actors){var binding=Binding(value.binding);if(binding!=null&&binding.actor!=null)binding.actor.Restore(value.position,value.waypoint,value.walking);}
    }
    public void SnapshotWorld()
    {
        if(state==null)return;state.scene=SceneManager.GetActiveScene().name;
        var player=FindFirstObjectByType<AlleyStudy.AlleyWalker>();if(player!=null){state.playerPosition=player.transform.position;state.playerRotation=player.transform.eulerAngles;state.eyeRotation=player.eyes.transform.localEulerAngles;}
        if(player!=null&&player.seated){var seat=FindObjectsByType<ChairSeat>(FindObjectsSortMode.None).FirstOrDefault(s=>s.IsOccupied);if(seat!=null&&seat.standPosition!=null)state.playerPosition=seat.standPosition.position;}
        var lift=FindFirstObjectByType<ElevatorController>();if(lift!=null){state.elevatorFloor=lift.Moving?lift.TargetFloor:lift.currentFloor;var local=player!=null?lift.cabin.InverseTransformPoint(player.transform.position):Vector3.one*100;state.playerInElevator=Mathf.Abs(local.x)<.73f&&local.z>.10f&&local.z<1.6f&&local.y>-.2f&&local.y<2.25f;state.playerCabinLocal=local;}
        state.keys=BuildingKeys.Collected.ToList();state.circuits=BuildingPower.CaptureState().ToList();state.mainPower=BuildingPower.MainSupply;state.cctv=CctvSystem.CaptureSelections().ToList();
        var phone=FindFirstObjectByType<PhoneBattery>();if(phone!=null){state.battery=phone.Charge;state.dockId=PhoneBattery.DockId;}
        foreach(var binding in bindings.Values)
        {
            if(binding==null)continue;
            if(binding.door!=null){state.doors.RemoveAll(v=>v.binding==binding.id);state.doors.Add(new NarrativeDoorState{binding=binding.id,locked=binding.door.locked,open=binding.door.open});}
            if(binding.actor!=null){state.actors.RemoveAll(v=>v.binding==binding.id);state.actors.Add(new NarrativeActorState{binding=binding.id,position=binding.actor.transform.position,waypoint=binding.actor.Waypoint,walking=binding.actor.Walking});}
        }
    }
    public void SaveCheckpoint(){if(IsApartmentShowcase||state==null||Opening||restoring)return;state.stepId=CurrentId;SnapshotWorld();Directory.CreateDirectory(Path.GetDirectoryName(CheckpointPath));File.WriteAllText(CheckpointPath,JsonUtility.ToJson(state,true));}
    public bool LoadCheckpoint()
    {
        if(IsApartmentShowcase||!File.Exists(CheckpointPath))return false;var loaded=JsonUtility.FromJson<NightState>(File.ReadAllText(CheckpointPath));
        if(loaded==null||loaded.version<1||loaded.version>2||loaded.night<1||loaded.night>7)return false;
        var savedDefinition=Resources.Load<NightDefinition>("Narrative/Night "+loaded.night);
        if(savedDefinition==null||!ResolveCheckpointStep(loaded,savedDefinition))return false;
        definition=savedDefinition;
        if(!loaded.completed&&definition.beats[loaded.index].id=="empty"){int sit=Array.FindIndex(definition.beats,b=>b.id=="sit");loaded.index=sit;loaded.completedSteps.Remove("sit");loaded.stepSignals.Clear();loaded.completionPauseElapsed=0;loaded.playerInElevator=false;loaded.playerPosition=new Vector3(-4.3f,.05f,4.8f);}
        StopAllCoroutines();runningSequences.Clear();waitingForBeatPause=false;Opening=false;Presentation.ResetView();state=loaded;resumeScene="checkpoint";SceneManager.LoadScene(state.scene);return true;
    }
    static bool ResolveCheckpointStep(NightState saved,NightDefinition night)
    {
        if(saved.version==1 && saved.night==1)
        {
            int oldIndex=saved.index;
            if(oldIndex==3)
                saved.world.RemoveAll(value=>value.kind==NarrativeActionKind.CameraFault&&value.binding=="camera.fault");
            if(oldIndex>=8&&oldIndex<=12)
            {
                ResumeFourthFloorInspection(saved,night);
                if(oldIndex>=10)SetValue(saved.circuits,"Fourth Floor","on");
            }
            else if(oldIndex>=13)
            {
                saved.index=oldIndex-3;
                if(!saved.completedSteps.Contains("leave4"))saved.completedSteps.Add("leave4");
            }
            saved.completedSteps.RemoveAll(id=>id=="maintenance.off"||id=="maintenance.on"||id=="verify4");
        }
        else if(!saved.completed&&saved.night==1&&saved.stepId=="patrol3")
            ResumeFourthFloorInspection(saved,night);
        else if(!saved.completed&&!string.IsNullOrEmpty(saved.stepId))
            saved.index=Array.FindIndex(night.beats,beat=>beat.id==saved.stepId);
        if(saved.index<0||saved.index>=night.beats.Length&&!saved.completed)return false;
        if(saved.night==1)saved.completedSteps.Remove("patrol3");
        saved.version=2;
        return true;
    }
    static void ResumeFourthFloorInspection(NightState saved,NightDefinition night)
    {
        saved.stepId="patrol4";
        saved.index=Array.FindIndex(night.beats,beat=>beat.id==saved.stepId);
        saved.stepSignals.Clear();
        saved.completedSteps.Remove(saved.stepId);
        saved.completionPauseElapsed=0;
        saved.world.RemoveAll(value=>value.kind==NarrativeActionKind.LightFault&&value.binding=="light.fault");
        saved.world.Add(new NarrativeWorldValue{binding="light.fault",kind=NarrativeActionKind.LightFault,value=true});
        SetValue(saved.tasks,"services","InProgress");
    }
    public void JumpToBeat(int index)
    {
        if(index<0||index>=definition.beats.Length)return;StopAllCoroutines();runningSequences.Clear();waitingForBeatPause=false;Opening=false;Presentation.ResetView();restoring=true;state=new NightState{seconds=definition.startSeconds,night=definition.nightNumber,battery=definition.startingBattery};
        foreach(var message in definition.history)state.messages.Add(new PhoneStoryMessage{id=message.id,contact=message.contact,time=message.time,body=message.body,outgoing=message.outgoing,read=message.read});
        BuildingKeys.Restore(new string[0]);BuildingPower.RestoreState(new NarrativeValue[0],true);CctvSystem.RestoreSelections(new NarrativeValue[0]);
        for(int i=0;i<index;i++){ReplayPersistent(definition.beats[i].enter);ReplayPersistent(definition.beats[i].exit);state.completedSteps.Add(definition.beats[i].id);}
        int keys=Array.FindIndex(definition.beats,b=>b.id=="keys"),returned=Array.FindIndex(definition.beats,b=>b.id=="returnkey"),charge=Array.FindIndex(definition.beats,b=>b.id=="charge"),collect=Array.FindIndex(definition.beats,b=>b.id=="collect");
        if(index>1)state.keys.Add("Management");if(index>keys&&index<=returned)state.keys.Add("Stairwell");if(index>returned)state.signals.Add("returned.Stairwell");
        if(index>charge){state.signals.Add("phone.was.docked");if(index<=collect){var station=FindFirstObjectByType<PhoneChargingStation>();if(station!=null)state.dockId=station.stationId;}}
        state.circuits=BuildingPower.CaptureState().ToList();state.mainPower=BuildingPower.MainSupply;
        state.index=index;state.scene=definition.beats[index].scene;state.playerPosition=state.scene=="Alley"?new Vector3(0,.1f,2):new Vector3(0,.1f,5);state.playerRotation=Vector3.zero;state.eyeRotation=Vector3.zero;restoring=false;
        resumeScene="jump";SceneManager.LoadScene(state.scene);
    }
    void ReplayPersistent(NarrativeAction[] actions){foreach(var action in actions)if(action.kind!=NarrativeActionKind.Sequence&&action.kind!=NarrativeActionKind.Sound&&action.kind!=NarrativeActionKind.Fade&&action.kind!=NarrativeActionKind.Subtitle&&action.kind!=NarrativeActionKind.PhoneCall&&action.kind!=NarrativeActionKind.Elevator&&action.kind!=NarrativeActionKind.ElevatorDoors&&action.kind!=NarrativeActionKind.RingTelephone&&action.kind!=NarrativeActionKind.SeatLock&&action.kind!=NarrativeActionKind.RestrictPlayer&&action.kind!=NarrativeActionKind.MoveActor&&action.kind!=NarrativeActionKind.Animation&&action.kind!=NarrativeActionKind.Scene&&action.kind!=NarrativeActionKind.InvokeBinding)Execute(action);}
    public void AdvanceClock(float minutes){state.seconds+=Mathf.Max(0,minutes)*60;Changed?.Invoke();}
    public void SkipOpening(){if(!Opening)return;if(resumeScene=="start"){skipOpeningRequested=true;return;}StopAllCoroutines();Opening=false;Presentation.ResetView();EnterBeat();AfterOpening();}
    public static void Warp(Vector3 position,Vector3 rotation,Vector3 eyeRotation)
    {
        var player=FindFirstObjectByType<AlleyStudy.AlleyWalker>();if(player==null)return;var body=player.GetComponent<CharacterController>();body.enabled=false;player.transform.SetPositionAndRotation(position,Quaternion.Euler(rotation));player.eyes.transform.localRotation=Quaternion.Euler(eyeRotation);player.SyncLookPitch();body.enabled=true;
    }
}
