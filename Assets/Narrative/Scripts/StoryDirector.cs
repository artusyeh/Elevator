using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-400)]
public sealed partial class StoryDirector : MonoBehaviour
{
    public static StoryDirector Active {get;private set;}
    public static event Action Changed;
    public NightDefinition definition;
    [NonSerialized]public NightState state;
    public NarrativePresentation Presentation {get;private set;}
    public DialoguePlayer Dialogue {get;private set;}
    readonly PhonePhotoAlbum sessionPhotos=new();
#if UNITY_EDITOR
    readonly PhonePhotoAlbum previewPhotos=new();
    public PhonePhotoAlbum PhonePhotos=>IsDevelopmentPreview?previewPhotos:sessionPhotos;
#else
    public PhonePhotoAlbum PhonePhotos=>sessionPhotos;
#endif
    public bool IsApartmentShowcase {get;private set;}
    bool chapterShortcutRun;
#if UNITY_EDITOR
    public bool IsDevelopmentPreview {get;private set;}
    public bool DevelopmentContinuesStory {get;private set;}
    string previewEvent;
    bool previewPending;
    int previewStage;
    float previewCorruption;
    public string DevelopmentEvent=>nightFourScene?.EventId??nightThreeScene?.EventId??previewEvent;
    public string DevelopmentStage=>previewEvent==HasshakuDevelopmentPreview.PursuitEventId?HasshakuDevelopmentPreview.Status:
        DevelopmentCheckStage??(state?.night==1?FirstNightPreviewStage:
        lateNightScene?.Stage??nightFiveScene?.Stage??nightFourScene?.Stage??nightThreeScene?.Stage??nightTwoScene?.DevelopmentStage??"Waiting for the player");
    public string DevelopmentRule=>horror?.ActiveId;
    public bool DevelopmentViolation=>state!=null&&state.signals.Any(id=>id.EndsWith(".violation",StringComparison.Ordinal)||id=="n2.steps.turned");
    public bool DevelopmentComplete=>state!=null&&(state.completed||
        (Has(previewEvent)||previewEvent=="PHOTO-EVIDENCE"&&PhonePhotos.Count>0||
         state.night==1&&FirstNightPreviewComplete||nightFourScene?.PreviewComplete(previewEvent)==true||
         nightThreeScene?.PreviewComplete(previewEvent)==true||nightTwoScene?.PreviewComplete(previewEvent)==true||
         nightFiveScene?.PreviewComplete(previewEvent)==true||lateNightScene?.PreviewComplete(previewEvent)==true||
         lateNightAlley?.PreviewComplete(previewEvent)==true||DevelopmentCheckComplete));
    public string DevelopmentThreatMode=>lateNightScene?.ThreatMode;
    internal int FinalePreviewStage=>IsDevelopmentPreview&&previewEvent=="N7-END"?previewStage:0;
    public void SetDevelopmentThreat(string mode,float range,float speed)=>lateNightScene?.SetPreviewThreat(mode,range,speed);
    EntityPatrol DevelopmentPatrol=>lateNightScene?.DevelopmentPatrol??
        FindFirstObjectByType<HasshakuDevelopmentPreview>()?.Pursuit;
    public string DevelopmentMonsterInspection=>DevelopmentPatrol is { } ai?
        $"Night {state.night} · {(ai.FinalHunt?"Final hunt":"Ordinary roaming")}\n"+
        $"State: {ai.Activity} · Locomotion: {ai.Movement}\n"+
        $"Floor: {Mathf.RoundToInt(ai.Position.y/2.9f)+1} · Position: {ai.Position:F2}\n"+
        $"Patrol destination: {ai.PatrolDestination:F2} · Route points: {ai.PatrolRoute.Length}\n"+
        $"Sees Aki: {ai.SeesPlayer} · Last known: {ai.LastKnownPosition:F2}\n"+
        $"Pursuit: {ai.PursuitSeconds:F1}s · Completed stair transitions: {ai.CompletedFloorTransitions}\n"+
        $"Remaining transitions: {(ai.TransitionLimit==int.MaxValue?"Unlimited":ai.RemainingFloorTransitions.ToString())}\n"+
        $"Patrol / pursuit: {ai.PatrolSpeed:F2} / {ai.PursuitSpeed:F2} m/s\n"+
        $"Elevator passenger: {ai.RidingElevator} · Stair flight: {ai.OnStairFlight}\n"+
        $"Surface route: {ai.ActiveTraversal??"None"} · Capture reach: {ai.CaptureReach:F2} m":
        "No persistent physical monster in this phase.";
    public float[] GetDevelopmentPursuitTuning()=>IsDevelopmentPreview&&DevelopmentPatrol is { } active?
        new[]{active.DetectionRange,active.MovementScale,active.Acceleration,active.Anticipation,
              active.CaptureReach,active.SearchSeconds,active.StairChaseSpeed}:null;
    public void SetDevelopmentPursuitTuning(float range,float speed,float acceleration,float anticipation,float reach,float search,float stairs)
    {
        if(!IsDevelopmentPreview||DevelopmentPatrol is not { } active)return;
        (active.DetectionRange,active.MovementScale,active.Acceleration,active.Anticipation,active.CaptureReach,
         active.SearchSeconds,active.StairChaseSpeed)=(range,speed,acceleration,anticipation,reach,search,stairs);
    }
#endif
    public static DialogueControls DialogueRestrictions => Active != null && Active.Dialogue != null
        ? Active.Dialogue.Restrictions : DialogueControls.None;
    public bool Opening {get;private set;}
    public bool Running=>state!=null&&!state.completed;
    public string CurrentId=>Running&&state.index<definition.beats.Length?definition.beats[state.index].id:"complete";
    public bool Working=>Running&&!Opening&&CurrentId==definition.workBeatId;
    public bool WorkInteractionsAvailable=>Working||Running&&!Opening&&state.night>=5&&CurrentId=="report";
    internal void PrepareFinalPursuitDeparture(string destination,Vector3 offset)
    {
        if(state?.night==7&&destination=="Alley"&&Has("n7.escape.ready"))
            lateNightScene?.PrepareDeparture(offset);
    }
    public bool OrdinaryElevatorAvailable=>Running&&!Opening&&runningSequences.Count==0&&
        state.pendingWorkEncounters.Count==0&&horror?.Active!=true&&!FatalSequenceActive;
    public bool OfficeEncounterAvailable=>WorkInteractionsAvailable&&OrdinaryElevatorAvailable&&!Dialogue.HasMandatory;
    internal bool LateEncounterBusy=>nightFiveScene?.SequenceActive==true||lateNightScene?.SequenceActive==true;
    internal bool LateCallbackActive=>lateCallbacks?.BlocksOtherEncounters==true;
    internal bool CanStagePhysicalApparition=>lateNightScene?.CanStagePhysicalApparition!=false;
    internal bool MonsterAwayFrom(int floor)=>lateNightScene?.PatrolAwayFrom(floor)!=false;
    internal bool NakamuraWindowClear=>lateNightScene?.NakamuraWindowClear==true;
    public int FinishedWorkCount => definition?.management?.assignments?.Count(task=>
        task.requirements.Length>0&&state!=null&&NarrativeWork.Finished(state,task.id))??0;
    public bool WorkTaskAvailable(string id)=>Working&&work.TaskAvailable(id);
    public DateTime Clock=>definition.CalendarDate.AddSeconds(state.seconds);
    public static DateTime CurrentClock => Active != null && Active.state != null
        ? Active.Clock
        : NightDefinition.CampaignStart.AddHours(22);
    public string ClockText=>Clock.ToString("HH:mm");
    public string ManagementNoticeTitle=>state!=null&&state.hasManagementNotice?state.managementNoticeTitle:definition.managementNoticeTitle;
    public string ManagementNotice=>state!=null&&state.hasManagementNotice?state.managementNotice:definition.managementNotice;
    public string ShiftStatus=>state!=null&&(state.completed||Has("leave.allowed")||Has("shift.completed"))?"Completed":state!=null&&(state.completedSteps.Contains("begin")||Has("shift.active"))?"Active":"Awaiting sign-in";
    public void SetManagementNotice(string title,string body){if(state==null)return;state.hasManagementNotice=true;state.managementNoticeTitle=title??"";state.managementNotice=body??"";Changed?.Invoke();}
    public bool AllowLeave=>state==null||state.completed||Has("leave.allowed");
    internal bool AcceptsVisitorHandover=>state?.night is 2 or 3 or 4;
    internal bool ReportStatusAvailable=>Running&&
        (CurrentId is "return" or "returnkey" or "telephone" or "closeout"||
        Working&&definition.management.assignments.All(task=>!task.requiredForCloseout||NarrativeWork.Finished(state,task.id)));
    bool advancing,restoring,waitingForBeatPause,savePending;
    [Min(10)]public float idleReminderSeconds=60;
    float inactivity,reminderCooldown;
    Vector3 lastPlayerPosition;
    long eventCounter;
    struct RecentEvent{public long serial;public StoryEventKind kind;public string target,value;}
    readonly List<RecentEvent> recentEvents=new List<RecentEvent>();
    readonly Dictionary<string,NarrativeBinding> bindings=new Dictionary<string,NarrativeBinding>();
    string resumeScene;
    bool skipOpeningRequested;
    bool closingChapter;
    readonly HashSet<string> runningSequences=new HashSet<string>();
    NarrativeWork work;
    readonly PursuitStairs.BackwardRule backwardStairs=new();
    readonly EarlyElevatorRules earlyElevatorRules=new();
    OfficeLiftEncounter officeLift;
    HorrorRuntime horror;
    NightTwoScene nightTwoScene;
    NightFourScene nightFourScene;
    NightFiveScene nightFiveScene;
    LateNightScene lateNightScene;
    LateNightCallbacks lateCallbacks;
    EnvironmentalStorytelling environmentalStory;
    MicroHorror microHorror;
    CloseRangeScares closeScares;
    readonly CloseRangeScares.History closeScareHistory=new();
    internal void CloseScare(CloseRangeScares.Shot shot,Vector3? at=null,GameObject model=null,bool impactAlreadyPlaying=false)
    {if(closeScares!=null)closeScares.Authored(shot,at,model,impactAlreadyPlaying);}
    internal void CloseScarePhoto(){if(closeScares!=null)closeScares.Photo();}
    internal void MonsterLighting(Vector3 presence)=>microHorror?.MonsterProximity(presence);
    LateNightAlley lateNightAlley;
    DepartureHorror departureHorror;
    internal enum CampaignPhase { Arriving, Working, Departing, Emergency, Ending }
    internal CampaignPhase TravelPhase=>FinalEndingActive?CampaignPhase.Ending:
        state?.night==7&&Has("n7.escape.started")?CampaignPhase.Emergency:
        CurrentId is "leave" or "home"?CampaignPhase.Departing:
        CurrentId is "arrival" or "begin"?CampaignPhase.Arriving:CampaignPhase.Working;
    NightThreeScene nightThreeScene;
    internal string ActiveRuleId=>horror?.ActiveId;
    internal static bool CutCctvFeed(CctvMonitor monitor,bool execute)=>
        Active?.nightThreeScene?.CutFeed(monitor,execute)==true||Active?.lateNightScene?.CutFeed(monitor,execute)==true;
    internal static void BeforeRegisterInspection(VisitorRegisterBook book)=>Active?.nightThreeScene?.OnRegisterInspection(book);
    public bool ReportMaintenanceDiscrepancy()=>nightThreeScene?.ReportDiscrepancy()==true;
    public bool ReviewMaintenanceDiscrepancy()=>nightThreeScene?.ReviewDiscrepancy()==true;
    public bool ReportSuspiciousRequest()=>nightFourScene?.ReportSuspiciousRequest()==true;
    public bool CanFileDisappearanceIncident=>nightFourScene?.IncidentReportAvailable==true;
    public bool FileDisappearanceIncident()=>nightFourScene?.FileDisappearanceIncident()==true;
    internal bool RuleEncounterActive=>horror?.Active==true;
    public bool FatalSequenceActive=>horror?.Dying==true;
    internal bool FinalEndingActive=>state?.night==7&&CurrentId=="home"&&Has("n7.outdoor.escaped");
    internal void StopLateEncountersForDeath()
    {
        if(nightFiveScene!=null)nightFiveScene.gameObject.SetActive(false);
        if(lateNightScene!=null)lateNightScene.gameObject.SetActive(false);
        if(lateCallbacks!=null)lateCallbacks.gameObject.SetActive(false);
    }
    internal void LethalViolation(string variantId,string returnPoint=null,string attackMotion=null,Vector3? attacker=null)
        =>horror.LethalViolation(variantId,returnPoint,attackMotion,attacker);
    internal void ModerateViolation(string variantId=null,string returnPoint=null)
        =>horror.AddCorruption(HorrorPenalty.Moderate,variantId,returnPoint);
    internal void MinorViolation()=>horror.MinorViolation();
    internal bool HorrorEffectsSuspended=>Dialogue.HasMandatory||Presentation.Busy||
        runningSequences.Count>0||officeLift.InProgress||DialogueSuspended||
        InteractionScanner.Active?.cutscenePlaying==true;
    internal bool HorrorWindowAvailable=>Running&&!Opening&&!restoring&&!FinalEndingActive&&!GameTransitions.Busy&&
        !GameShell.Paused&&!HorrorEffectsSuspended&&state.pendingWorkEncounters.Count==0&&
        nightTwoScene?.ScarePlaying!=true&&nightThreeScene?.RunningSequence!=true;
    internal bool MicroHorrorAvailable=>HorrorWindowAvailable&&!RuleEncounterActive&&!FatalSequenceActive&&
        departureHorror?.Active!=true&&!(state.night==7&&Has("n7.escape.started"))&&
        !LateCallbackActive&&Dialogue.CurrentId==null&&nightFourScene?.RunningSequence!=true&&nightFiveScene?.SequenceActive!=true&&lateNightScene?.SequenceActive!=true;
    string temporaryCheckpoint;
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
        EnsureRuntime();
    }
    public static StoryDirector EnsureRuntime()
    {
        if(Active!=null)return Active;
        var prefab=Resources.Load<GameObject>("Narrative/Narrative Runtime");
        return prefab!=null?Instantiate(prefab).GetComponent<StoryDirector>():null;
    }
    void Awake()
    {
        if(Active!=null&&Active!=this){Destroy(gameObject);return;}
        Active=this;DontDestroyOnLoad(gameObject);
        Presentation=GetComponentInChildren<NarrativePresentation>(true);
        Dialogue=gameObject.AddComponent<DialoguePlayer>();
        Dialogue.Initialize(Presentation.subtitle);
        work=new NarrativeWork(this);
        officeLift=new OfficeLiftEncounter(this);
        horror=new HorrorRuntime(this);
        if(GetComponent<PlayerFearAudio>()==null)gameObject.AddComponent<PlayerFearAudio>();
    }
    void OnEnable(){SceneManager.sceneLoaded+=Loaded;InteractionScanner.Interacted+=Interacted;BuildingKeys.Changed+=KeysChanged;ChairSeat.OccupancyChanged+=SeatChanged;ElevatorController.Arrived+=LiftArrived;PhoneBattery.DockChanged+=PhoneDockChanged;}
    void OnDisable(){SceneManager.sceneLoaded-=Loaded;InteractionScanner.Interacted-=Interacted;BuildingKeys.Changed-=KeysChanged;ChairSeat.OccupancyChanged-=SeatChanged;ElevatorController.Arrived-=LiftArrived;PhoneBattery.DockChanged-=PhoneDockChanged;if(Active==this)Active=null;}
    void OnDestroy()
    {
        DiscardTemporaryCheckpoint();
        sessionPhotos.Clear();
#if UNITY_EDITOR
        previewPhotos.Clear();
#endif
    }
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
#if UNITY_EDITOR
        previewEvent=null;
        previewPending=false;
        if(IsDevelopmentPreview){previewPhotos.Clear();BeginNight(requested,loadArrival);return;}
#endif
#if UNITY_EDITOR || ELEVATOR_PLAYTEST_SHORTCUTS
        if(chapterShortcutRun){StartPlaytestNight(number,loadArrival);return;}
#endif
        GameProgress.TryRead(out var progress);
        if(number==1)sessionPhotos.Clear();
        BeginNight(requested,loadArrival,progress?.storyFlags,progress?.highestCompletedNight??0,
            phoneHistory:progress?.phoneHistory);
    }
#if UNITY_EDITOR || ELEVATOR_PLAYTEST_SHORTCUTS
    internal void StartPlaytestNight(int number,bool loadArrival=true)
    {
        var requested=GetNight(number);
        if(requested==null||GameTransitions.Busy)return;
        IsApartmentShowcase=false;
#if UNITY_EDITOR
        IsDevelopmentPreview=false;
        DevelopmentContinuesStory=false;
        previewEvent=null;
        previewPending=false;
#endif
        chapterShortcutRun=true;
        sessionPhotos.Clear();
        var handover=new List<string>();
        if(number>1)handover.Add("N1-LIGHT");
        if(number>3)handover.Add("n3.storage.602");
        BeginNight(requested,loadArrival,handover,number-1);
    }
#endif
    static NightDefinition GetNight(int number)=>number>=1&&number<=7?Resources.Load<NightDefinition>("Narrative/Night "+number):null;
    bool PlaysOpeningHere=>IsApartmentShowcase||SceneManager.GetActiveScene().name=="Alley";
    void BeginNight(NightDefinition requested,bool loadArrival,IEnumerable<string> carriedRequests=null,int highestCompletedNight=0,
        bool prepareOnly=false,IEnumerable<PhoneStoryMessage> phoneHistory=null)
    {
        horror.Reset();
        closeScareHistory.Reset();
        StopAllCoroutines();runningSequences.Clear();recentEvents.Clear();savePending=false;waitingForBeatPause=false;skipOpeningRequested=false;Opening=false;closingChapter=false;restoring=true;
        definition=requested;
        DiscardTemporaryCheckpoint();
        PhoneControls.ResetForChapter();
        LightingMoodController.ResetForChapter();
        work=new NarrativeWork(this);
        PhonePhotos.RestoreEvidence(_=>false);
        state=new NightState{night=requested.nightNumber,seconds=definition.startSeconds,battery=definition.startingBattery,highestCompletedNight=highestCompletedNight};
        if(carriedRequests!=null)state.previousReportRequests.AddRange(carriedRequests);
        SeedMessages(phoneHistory);
        BuildingKeys.Restore(new string[0]);BuildingPower.RestoreState(new NarrativeValue[0],true);CctvSystem.RestoreSelections(new NarrativeValue[0]);
        PhoneBattery.ResetForChapter(definition.startingBattery);
        Presentation.ResetView();restoring=false;Rebind();
        if(prepareOnly)return;
        if(!loadArrival)InstallNightEvents(SceneManager.GetActiveScene());
        if(loadArrival){Opening=true;Presentation.blackout.gameObject.SetActive(true);Presentation.blackout.alpha=1;resumeScene="start";GameTransitions.Load("Alley",LoadingStyle.Chapter,requested.nightNumber,highestCompletedNight);}
        else{Opening=PlaysOpeningHere;if(Opening){Presentation.blackout.gameObject.SetActive(true);Presentation.blackout.alpha=1;var scanner=InteractionScanner.Active;if(scanner!=null)scanner.cutscenePlaying=true;}StartCoroutine(BeginOpening());}
    }
    void SeedMessages(IEnumerable<PhoneStoryMessage> phoneHistory=null)
    {
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var authored=definition.history??Array.Empty<PhoneStoryMessage>();
        var original=GetNight(1)?.history??Array.Empty<PhoneStoryMessage>();
        var merged=(phoneHistory??Array.Empty<PhoneStoryMessage>()).Concat(original).Concat(authored)
            .Where(message=>message!=null&&ids.Add(message.id)).OrderBy(message=>message.time,StringComparer.Ordinal);
        foreach(var message in merged)
            state.messages.Add(new PhoneStoryMessage{id=message.id,contact=message.contact,time=message.time,body=message.body,
                outgoing=message.outgoing,read=message.read});
    }

    IEnumerator BeginOpening()
    {
        yield return null;Opening=PlaysOpeningHere;
        while(Opening&&GameTransitions.Busy)yield return null;
        if(Opening&&!skipOpeningRequested)yield return Presentation.Opening(definition);skipOpeningRequested=false;Presentation.blackout.alpha=0;Presentation.blackout.gameObject.SetActive(false);var scanner=InteractionScanner.Active;if(scanner!=null)scanner.cutscenePlaying=false;
        Opening=false;EnterBeat();AfterOpening();
    }
    void Loaded(Scene scene,LoadSceneMode mode)
    {
        bool retryArrival=resumeScene=="checkpoint";
        if(state==null)return;Dialogue.DropOptional();PhoneInstaller.Install();Rebind();
        if(mode!=LoadSceneMode.Additive)InstallNightEvents(scene);
        if(mode!=LoadSceneMode.Additive&&resumeScene==null&&horror.Active)horror.LeaveScene();
        if(resumeScene=="start"){resumeScene=null;var scanner=InteractionScanner.Active;if(scanner!=null)scanner.cutscenePlaying=true;StartCoroutine(BeginOpening());return;}
        ApplyWorld();
        if(resumeScene=="checkpoint"||resumeScene=="jump")
        {
            bool jumping=resumeScene=="jump";if(jumping){var spawn=Binding(definition.beats[state.index].spawnBinding);if(spawn!=null){state.playerPosition=spawn.transform.position;state.playerRotation=spawn.transform.eulerAngles;state.eyeRotation=Vector3.zero;}state.playerInElevator=false;}
            restoring=true;BuildingKeys.Restore(state.keys);BuildingPower.RestoreState(state.circuits,state.mainPower);CctvSystem.RestoreSelections(state.cctv);
            var phone=FindFirstObjectByType<PhoneBattery>();if(phone!=null)phone.RestoreStoryState(state.battery,state.dockId);
            var lift=FindFirstObjectByType<ElevatorController>();if(lift!=null)lift.RestoreAtFloor(state.elevatorFloor,state.retryElevatorDoors<0?1:state.retryElevatorDoors);
            ApplyHorrorSnapshot();
            ApplyRetryDoors();
            Vector3 destination=state.playerInElevator&&lift!=null?lift.cabin.TransformPoint(state.playerCabinLocal):state.playerPosition;
            if(!jumping&&state.validateRetryArrival&&InteractionScanner.Active is { } player&&!ValidRetryGround(player,destination))
            {
                resumeScene=null;
                StartCoroutine(RecoverBlockedRetry(temporaryCheckpoint));
                return;
            }
            Warp(destination,state.playerRotation,state.eyeRotation);
            if(!jumping)ApplyRetryPlayerState();
            restoring=false;resumeScene=null;
            if(CurrentId=="telephone"){var telephone=FindFirstObjectByType<NarrativeTelephone>();if(telephone!=null)telephone.Ring();}
            if(state.completed){FinishNight();return;}
            if(jumping){EnterBeat();Evaluate();}else{RecallObjective();Run(definition.beats[state.index].enter.Where(a=>a.kind==NarrativeActionKind.Sound||a.kind==NarrativeActionKind.Fade||a.kind==NarrativeActionKind.Dialogue&&definition.dialogue?.Find(a.target)?.mandatory==true).ToArray());Evaluate();}
        }
        StartCoroutine(AfterArrival(scene.name,retryArrival));
    }
    IEnumerator AfterArrival(string scene,bool retryArrival=false)
    {
        yield return null;
#if UNITY_EDITOR
        if(retryArrival&&IsDevelopmentPreview&&previewEvent==HasshakuDevelopmentPreview.PursuitEventId)
            HasshakuDevelopmentPreview.Bind(this,previewStage);
        if(IsDevelopmentPreview&&previewPending)
        {
            previewPending=false;
            state.corruption=previewCorruption;
            if(previewEvent=="CONTRACT-END")
            {
                if(state.night==4&&previewStage>0)
                    state.signals.Add(previewStage==1?"n4.cleaned":"n4.refused");
                if(state.night==5&&previewStage==1)state.signals.Add("n5.basement.ended");
                state.completed=true;
                FinishNight();
                yield break;
            }
            if(state.completedSteps.Contains("begin")&&scene=="Apartment")
            {
                if(Working&&!state.completedSteps.Contains("returnkey"))BuildingKeys.Collect("Stairwell");
                var office=Binding("office.door")?.door;
                if(office!=null)office.SetLocked(false);
            }
            if(previewEvent?.StartsWith("late.alley.",StringComparison.Ordinal)==true)lateNightAlley?.Preview(previewEvent);
            else if(previewEvent=="ENV-POSTER")environmentalStory?.PreviewPoster();
            else if(previewEvent=="ENV-YURI")environmentalStory?.PreviewJournal();
            else if(previewEvent=="ENV-601")environmentalStory?.PreviewRoom601();
            else if(previewEvent==RuleBoardPreviewId)PrepareRuleBoardPreview();
            else if(previewEvent is HasshakuDevelopmentPreview.EventId or HasshakuDevelopmentPreview.PursuitEventId)
                HasshakuDevelopmentPreview.Bind(this,previewStage);
            else if(previewEvent=="PHOTO-EVIDENCE")MaintenancePhotography.Preview(this,previewStage);
            else if(previewEvent==PlayerFearAudio.PreviewId)GetComponent<PlayerFearAudio>()?.ConfigurePreview(previewStage);
            else if(previewEvent?.StartsWith(CloseRangeScares.PreviewPrefix,StringComparison.Ordinal)==true)
            {
                if((previewStage&64)!=0)GetComponent<PlayerFearAudio>()?.ConfigurePreview(previewStage>>7,combined:true);
                closeScares?.Preview(previewEvent,previewStage);
            }
            else if(!string.IsNullOrEmpty(previewEvent)&&!PrepareDevelopmentCheck(previewEvent,previewStage)&&microHorror?.Preview(previewEvent)!=true)
            {
                if(state.night==1)PrepareFirstNightPreview(previewEvent,previewStage);
                else nightTwoScene?.PreparePreview(previewEvent,previewStage);
                nightThreeScene?.PreparePreview(previewEvent,previewStage);
                nightFourScene?.PreparePreview(previewEvent,previewStage);
                nightFiveScene?.PreparePreview(previewEvent,previewStage);
                lateNightScene?.PreparePreview(previewEvent,previewStage);
                lateCallbacks?.Preview(previewEvent,previewStage);
                if(DevelopmentContinuesStory)PrepareDevelopmentContinuation(previewEvent,previewStage);
            }
        }
#endif
        Signal("scene."+scene);Publish(StoryEventKind.AreaEntered,scene);KeysChanged();Changed?.Invoke();
    }
    public void Rebind(){bindings.Clear();foreach(var item in FindObjectsByType<NarrativeBinding>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(!string.IsNullOrEmpty(item.id))bindings[item.id]=item;}
    void InstallNightEvents(Scene scene)
    {
        if(environmentalStory!=null){environmentalStory.gameObject.SetActive(false);Destroy(environmentalStory.gameObject);}
        environmentalStory=EnvironmentalStorytelling.Install(this,scene);
        if(lateNightAlley!=null){lateNightAlley.gameObject.SetActive(false);Destroy(lateNightAlley.gameObject);}
        lateNightAlley=null;
        if(departureHorror!=null){departureHorror.gameObject.SetActive(false);Destroy(departureHorror.gameObject);}
        departureHorror=null;
        if(microHorror!=null){microHorror.gameObject.SetActive(false);Destroy(microHorror.gameObject);}
        microHorror=scene.name is "Apartment" or "Alley"?MicroHorror.Install(this,scene):null;
        if(closeScares!=null){closeScares.gameObject.SetActive(false);Destroy(closeScares.gameObject);}
        closeScares=scene.name is "Apartment" or "Alley"?CloseRangeScares.Install(this,scene,closeScareHistory):null;
        if(state.night==1&&scene.name=="Apartment"&&Binding("door.slam")?.sound is AudioSource slam)
        {
            slam.volume=1;
            slam.minDistance=4.5f;
            slam.maxDistance=18;
        }
        if(scene.name=="Alley")
        {
            FindFirstObjectByType<AlleyAtmosphere>()?.ApplyNight(state.night);
            AlleySoundscape.Install(scene,state.night);
            if(state.night>=5)lateNightAlley=LateNightAlley.Install(this,scene);
            if(state.night is >=3 and <=6)departureHorror=DepartureHorror.Install(this,scene);
        }
        if(nightTwoScene!=null)
        {
            nightTwoScene.gameObject.SetActive(false);
            Destroy(nightTwoScene.gameObject);
        }
        nightTwoScene=null;
        if((scene.name=="Alley"&&(state.night is 1 or 2))||(scene.name=="Apartment"&&state.night==2))
            nightTwoScene=NightTwoScene.Install(this,scene);
        if(nightThreeScene!=null)
        {
            nightThreeScene.gameObject.SetActive(false);
            Destroy(nightThreeScene.gameObject);
        }
        nightThreeScene=null;
        if(state.night==3&&(scene.name=="Alley"||scene.name=="Apartment"))
            nightThreeScene=NightThreeScene.Install(this,scene);
        if(nightFourScene!=null){nightFourScene.gameObject.SetActive(false);Destroy(nightFourScene.gameObject);}
        nightFourScene=null;
        if(state.night==4&&(scene.name=="Alley"||scene.name=="Apartment"))
            nightFourScene=NightFourScene.Install(this,scene);
        if(nightFiveScene!=null){nightFiveScene.gameObject.SetActive(false);Destroy(nightFiveScene.gameObject);}
        nightFiveScene=null;
        if(state.night==5&&(scene.name=="Alley"||scene.name=="Apartment"))
            nightFiveScene=NightFiveScene.Install(this,scene);
        if(lateNightScene!=null){lateNightScene.gameObject.SetActive(false);Destroy(lateNightScene.gameObject);}
        lateNightScene=null;
        if(state.night is 6 or 7 && scene.name is "Alley" or "Apartment")
            lateNightScene=LateNightScene.Install(this,scene);
        if(lateCallbacks!=null){lateCallbacks.gameObject.SetActive(false);Destroy(lateCallbacks.gameObject);}
        lateCallbacks=scene.name=="Apartment"&&state.night>=3?LateNightCallbacks.Install(this,scene):null;
        if(scene.name=="Apartment"&&state.night==1)BindForbiddenBelongings();
    }

    void BindForbiddenBelongings()
    {
        var mug=FindObjectsByType<NarrativeInteractable>(FindObjectsSortMode.None)
            .FirstOrDefault(item=>item.document?.documentId=="coffee-mug");
        if(mug==null||mug.transform.Find("Take the previous guard's mug")!=null)return;
        var target=new GameObject("Take the previous guard's mug");
        target.transform.SetParent(mug.transform,true);
        var renderer=mug.GetComponentInChildren<Renderer>();
        target.transform.position=renderer!=null?renderer.bounds.center+Vector3.up*(renderer.bounds.extents.y+.052f):
            mug.transform.position+Vector3.up*.14f;
        var box=target.AddComponent<BoxCollider>();
        box.isTrigger=true;
        box.size=new Vector3(.13f,.073f,.13f);
        var pickup=target.AddComponent<NightTwoInteraction>();
        pickup.Prompt=target.name;
        pickup.Available=()=>state?.night==1&&Working&&!Has("n1.belonging.taken")&&!FatalSequenceActive;
        pickup.Action=()=>{
            var retry=CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before taking the previous guard's mug");
            Emit("n1.belonging.taken");
            ModerateViolation("G05",retry);
            mug.gameObject.SetActive(false);
        };
        if(Has("n1.belonging.taken"))mug.gameObject.SetActive(false);
    }
    public NarrativeBinding Binding(string id){NarrativeBinding item;return !string.IsNullOrEmpty(id)&&bindings.TryGetValue(id,out item)?item:null;}
    bool DialogueSuspended => Time.timeScale<=0 || Presentation.Reading ||
        InteractionScanner.Active!=null && InteractionScanner.Active.menuOpen;
    void Update()
    {
        Dialogue.SetSuspended(DialogueSuspended);
        if(!restoring&&!FatalSequenceActive)
        {
            if(!horror.Active)officeLift.Tick(Time.deltaTime,runningSequences.Count>0||Dialogue.HasMandatory);
            horror.Tick(Time.deltaTime);
            if(state?.night is 1 or 2)
            {
#if UNITY_EDITOR
                if(!IsDevelopmentPreview||DevelopmentContinuesStory)
#endif
                    earlyElevatorRules.Tick(this,Time.deltaTime);
            }
        }
        Tick(Time.unscaledDeltaTime);
        TickSafeRetry();
    }
    void AfterOpening()
    {
        string scene=SceneManager.GetActiveScene().name;
        Signal("scene."+scene);
        Publish(StoryEventKind.AreaEntered,scene);
#if UNITY_EDITOR
        if(IsDevelopmentPreview&&previewEvent=="CONTRACT-LANDLORD")
        {
            var phone=FindFirstObjectByType<PhoneControls>();
            if(phone!=null)
            {
                phone.SetOpen(true);
                phone.GetComponent<PhoneNarrativeBridge>()?.OpenConversation(1);
            }
        }
#endif
    }
    public void Tick(float seconds)
    {
        if(!Running||Opening||restoring||FatalSequenceActive||Time.timeScale<=0)return;var scan=InteractionScanner.Active;if(scan!=null&&(scan.menuOpen||scan.cutscenePlaying||scan.documentOpen))return;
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
        work.TrackPatrol(scan);
        if(Working&&!horror.Active&&runningSequences.Count==0&&!Dialogue.HasMandatory&&!Presentation.Busy)
            work.Tick(Mathf.Max(0,seconds),allowEncounters:scan==null||!scan.phoneOpen);
    }

    internal static void ObservePlayerStairs(AlleyStudy.AlleyWalker walker,Vector3 from,Vector3 to)
    {
        var story=Active;
        if(story==null||story.state?.night is not (2 or 6)||!story.Running||story.Opening||story.restoring||
            story.FatalSequenceActive||GameShell.Paused||InteractionScanner.Active is not { } player||
            player.transform!=walker.transform)return;
#if UNITY_EDITOR
        if(story.IsDevelopmentPreview&&!story.DevelopmentContinuesStory&&story.previewEvent is not ("N2-BACKWARD" or "N6-STAIRS"))return;
#endif
        story.backwardStairs.Observe(story,player,from,to);
    }
    public bool Has(string signal)=>state!=null&&state.signals.Contains(signal);
    public static void Signal(string id){if(Active!=null)Active.Emit(id);}
    public static void ProtectionRemoved(string binding)=>Active?.Publish(StoryEventKind.ProtectionRemoved,binding);
    public static void DoorInteraction(Component door, bool? opened, string reason=null, string id=null)
    {
        if(!opened.HasValue)
        {
            var gate=door as RoomGateLatch;
            if(gate==null&&reason=="gate")gate=(door as RoomAccessLock)?.gate;
            if(gate!=null&&gate.locked)DoorInteractionAudio.Play(gate,DoorSound.GateLocked);
            else DoorInteractionAudio.Play(door,DoorSound.Locked);
        }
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
        if(!Running||Opening||restoring||FatalSequenceActive)return;
        if(state.night==1&&kind==StoryEventKind.SequenceCompleted&&target=="silent-call"&&CurrentId=="telephone")
            state.signals.Add(NarrativeTelephone.CallbackSignal);
#if UNITY_EDITOR
        TrackFirstNightPreviewInteraction(kind,target);
#endif
        horror.Observe(kind,target,value);
        if(FatalSequenceActive)return;
        if(closeScares!=null)closeScares.Observe(kind,target);
        eventCounter++;recentEvents.Add(new RecentEvent{serial=eventCounter,kind=kind,target=target,value=value});if(recentEvents.Count>128)recentEvents.RemoveAt(0);
        var beat=definition.beats[state.index];for(int i=0;i<beat.conditions.Length;i++)if(beat.conditions[i].Matches(kind,target,value)&&!state.stepSignals.Contains("condition."+i)){state.stepSignals.Add("condition."+i);inactivity=0;}
        if(kind==StoryEventKind.Signal&&beat.waitForSignals.Contains(target)&&!state.stepSignals.Contains(target)){state.stepSignals.Add(target);inactivity=0;}
        RouteDialogue(kind,target,value,beat.id);
        if(Working&&work.Observe(kind,target,value))
        {
            RequestSafeRetry("Assignment progress");
            Changed?.Invoke();
        }
        Evaluate();
    }
    public void RecallObjective()
    {
        if(!Running||nightFourScene?.ShowLiftObjective()==true)return;
        var beat=definition.beats[state.index];
        Presentation.Objective(beat.objective,beat.guidance);
    }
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
    internal bool PlayConversation(string id,Transform speaker,Action finished=null)=>QueueDialogue(definition?.dialogue?.Find(id),finished,speaker);
    internal bool PlayOfficeDialogue(DialogueEntry entry,Action finished,Transform speaker=null)=>QueueDialogue(entry,finished,speaker);
    public bool CanStartDialogue(string id)
    {
        var entry=definition?.dialogue?.Find(id);
        return entry!=null && Running && !Dialogue.Has(id) && (!entry.oneTime || !state.heardDialogue.Contains(id));
    }

    bool QueueDialogue(DialogueEntry entry, Action finished,Transform speaker=null)
    {
        if(entry==null || state==null || state.completed)return false;
        var night=state;
        if(entry.oneTime && night.heardDialogue.Contains(entry.id))return false;
        return Dialogue.Enqueue(entry,()=>{
            if(state!=night)return;
            if(entry.oneTime && !night.heardDialogue.Contains(entry.id))night.heardDialogue.Add(entry.id);
            finished?.Invoke();
            if(state==night&&entry.oneTime&&(entry.mandatory||speaker!=null))RequestSafeRetry("Conversation complete");
        },speaker);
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
        if(advancing||!Running||Opening||restoring||horror.Essential||FatalSequenceActive)return;advancing=true;
        try
        {
            int guard=definition.beats.Length+1;
            while(Running&&guard-->0)
            {
                var beat=definition.beats[state.index];if(beat.holdForContinuation||beat.waitForSignals.Any(s=>!state.stepSignals.Contains(s))||Enumerable.Range(0,beat.conditions.Length).Any(i=>!state.stepSignals.Contains("condition."+i)))break;
                if(beat.id==definition.workBeatId&&!work.CanClose)break;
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
        if(state.night<7&&definition.dialogue?.Find("closing") is { } closing)
        {
            if(!closingChapter)StartCoroutine(PlayClosing(closing));
            return;
        }
        SaveAndAdvanceNight();
    }

    IEnumerator PlayClosing(DialogueEntry closing)
    {
        closingChapter=true;
        var chapter=state;
        if(state.night==4&&definition.dialogue.Find(Has("n4.cleaned")?"closing.cleaned":Has("n4.refused")?"closing.refused":"closing") is { } branch)
            closing=branch;
        if(state.night==5&&Has("n5.basement.ended")&&definition.dialogue.Find("closing.basement") is { } pursued)
            closing=pursued;
        foreach(var message in definition.closingMessages??Array.Empty<PhoneStoryMessage>())
            if(!state.messages.Any(item=>item.id==message.id))Send(message.contact,message.body,message.outgoing,message.id,message.time);
        Presentation.NotifyTransientPhone("Security contract",$"Shift {chapter.night} of 7 completed",PhoneIcon.Symbol.Building);
        yield return Presentation.Closing(definition,closing);
        if(state!=chapter)yield break;
        closingChapter=false;
        SaveAndAdvanceNight();
    }

    void SaveAndAdvanceNight()
    {
#if UNITY_EDITOR
        if(IsDevelopmentPreview&&!DevelopmentContinuesStory)
        {
            Presentation.Finish();
            Changed?.Invoke();
            return;
        }
#endif
        state.highestCompletedNight=Mathf.Max(state.highestCompletedNight,state.night);
        var followUps=state.previousReportRequests??new List<string>();
        if(!string.IsNullOrWhiteSpace(state.report)&&state.requests.Any(request=>request.id=="N1-LIGHT"&&request.value=="Inspected")&&
            !followUps.Contains("N1-LIGHT"))followUps.Add("N1-LIGHT");
        if(state.night==2&&!string.IsNullOrWhiteSpace(state.report))
            foreach(var request in state.requests)
                if((request.id=="N2-306"||request.id=="N2-TUBE"||request.id=="N2-502")&&!followUps.Contains(request.id))
                    followUps.Add(request.id);
        if(state.night==3&&Has("n3.storage.done")&&!followUps.Contains("n3.storage.602"))
            followUps.Add("n3.storage.602");
        if(state.night==4)
            foreach(var flag in new[]{"n4.yuri.missing","n4.vending.damaged","n4.leak.reported","n4.cleaned","n4.refused"})
                if(Has(flag)&&!followUps.Contains(flag))followUps.Add(flag);
        foreach(var flag in new[]{"n5.ito.departed","n5.306.evidence","n5.404.evidence","n6.nakamura.departed","n6.nakamura.killed"})
            if(Has(flag)&&!followUps.Contains(flag))followUps.Add(flag);
        bool developmentRun=false;
#if UNITY_EDITOR
        developmentRun=IsDevelopmentPreview;
#endif
        if(!developmentRun&&!chapterShortcutRun&&!GameProgress.Finish(state.night,followUps,state.messages))
            Presentation.Notify("Chapter progress could not be saved.");
        var next=GetNight(state.night+1);
        if(next!=null)
        {
#if UNITY_EDITOR
            if(IsDevelopmentPreview){previewEvent=null;previewPending=false;}
#endif
            BeginNight(next,true,followUps,state.highestCompletedNight,phoneHistory:state.messages);
            return;
        }
        if(state.night>=2&&GameShell.Active!=null)
        {
            GameShell.Active.ReturnToTitle();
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
        RecallObjective();
        for(int i=0;i<beat.conditions.Length;i++){var condition=beat.conditions[i];if(condition.checkCurrentStateOnEnter&&StateMatches(condition))state.stepSignals.Add("condition."+i);}
        if(beat.checkpointOnBegin)SaveCheckpoint();
        if(beat.scriptedSequence!=null)StartCoroutine(PlaySequence(beat.scriptedSequence));
        Changed?.Invoke();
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
            case NarrativeActionKind.Scene:SaveCheckpoint();GameTransitions.Load(action.text,LoadingStyle.Seam);break;
            case NarrativeActionKind.Fade:StartCoroutine(FadeAndSignal(action));break;
            case NarrativeActionKind.PhoneCall:Presentation.Say(action.target,action.text,action.number>0?action.number:5,action.completionId);Presentation.Notify("Call · "+action.target);break;
            default:
                var binding=Binding(action.target);if(binding!=null)binding.Apply(action.kind,action.value,action.number,action.text,action.audio,action.completionId);
                if(action.kind==NarrativeActionKind.DoorLock||action.kind==NarrativeActionKind.DoorOpen||action.kind==NarrativeActionKind.SetActive||action.kind==NarrativeActionKind.LightIntensity||action.kind==NarrativeActionKind.Weather||action.kind==NarrativeActionKind.LightFault||action.kind==NarrativeActionKind.CameraFault)
                {state.world.RemoveAll(w=>w.binding==action.target&&w.kind==action.kind);state.world.Add(new NarrativeWorldValue{binding=action.target,kind=action.kind,text=action.text,number=action.number,value=action.value});}
                break;
        }
    }
    IEnumerator PlaySequence(NarrativeSequence sequence)=>PlaySequence(sequence.sequenceId,sequence.cues);
    internal void StartWorkEncounter(string id,NarrativeSequence.Cue[] cues)
    {
        SaveCheckpoint();
        StartCoroutine(PlaySequence(id,cues));
    }
    IEnumerator PlaySequence(string id,NarrativeSequence.Cue[] cues)
    {
        if(!runningSequences.Add(id))yield break;
        try
        {
            foreach(var cue in cues)
            {
                if(cue.delay>0)yield return new WaitForSeconds(cue.delay);
                long before=eventCounter;
                Run(cue.actions);
                if(!cue.waitForCompletion)continue;
                float waiting=0;
                while(!(cue.completion.checkCurrentStateOnEnter&&StateMatches(cue.completion)) &&
                    !recentEvents.Any(e=>e.serial>before&&cue.completion.Matches(e.kind,e.target,e.value)))
                {
                    if(Time.timeScale>0&&(cue.completion.kind!=StoryEventKind.DialogueCompleted || !DialogueSuspended))
                        waiting+=Time.unscaledDeltaTime;
                    if(waiting>cue.timeout){Debug.LogWarning("Sequence timed out: "+id);yield break;}
                    yield return null;
                }
            }
            Publish(StoryEventKind.SequenceCompleted,id);
        }
        finally{runningSequences.Remove(id);Presentation.Restrict(false);foreach(var seat in FindObjectsByType<ChairSeat>(FindObjectsSortMode.None))seat.standingLocked=false;if(savePending&&runningSequences.Count==0)SaveCheckpoint();}
    }
    IEnumerator FadeAndSignal(NarrativeAction action){yield return Presentation.Fade(action.value?1:0,Mathf.Max(.1f,action.number));if(!string.IsNullOrEmpty(action.completionId))Publish(StoryEventKind.Signal,action.completionId);}
    bool StateMatches(StoryCondition condition)
    {
        if(condition.kind==StoryEventKind.ItemCollected)return BuildingKeys.IsCollected(condition.target);
        if(condition.kind==StoryEventKind.ItemReturned)return !BuildingKeys.IsCollected(condition.target);
        if(condition.kind==StoryEventKind.AreaEntered)return IsInArea(condition.target);
        if(condition.kind==StoryEventKind.DoorUnlocked){var door=Binding(condition.target)?.door;return door!=null&&!door.locked;}
        if(condition.kind==StoryEventKind.CircuitChanged){var circuit=BuildingPower.Active!=null?BuildingPower.Active.circuits.FirstOrDefault(c=>c!=null&&c.id==condition.target):null;return circuit!=null&&BuildingPower.IsEnabled(circuit)==(condition.value=="on");}
        if(condition.kind==StoryEventKind.Signal&&condition.target=="phone.docked")return PhoneBattery.IsDocked;
        if(condition.kind==StoryEventKind.Signal&&condition.target=="phone.collected")return !PhoneBattery.IsDocked&&Has("phone.was.docked");
        var lift=FindFirstObjectByType<ElevatorController>();
        if(lift!=null){if(condition.kind==StoryEventKind.ElevatorArrived)return !lift.Moving&&lift.currentFloor.ToString()==condition.target;if(condition.kind==StoryEventKind.Signal&&condition.target=="elevator.opened")return !lift.Moving&&lift.DoorAmount>.999f;if(condition.kind==StoryEventKind.Signal&&condition.target=="elevator.closed")return lift.DoorAmount<.001f;}
        return false;
    }
    internal bool IsInArea(string id)
    {
        var player=InteractionScanner.Active;
        var binding=Binding(id);
        return player!=null&&binding!=null&&binding.GetComponent<NarrativeSignalZone>()?.Contains(player.transform)==true;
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
    public void Send(string contact,string body,bool outgoing=false,string messageId=null,string timestamp=null,bool notify=true)
    {
        var message=new PhoneStoryMessage{id=messageId??$"night.{state.night}.message.{state.messages.Count}",contact=contact,time=string.IsNullOrEmpty(timestamp)?Clock.ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture):timestamp,body=body,outgoing=outgoing,read=outgoing};
        state.messages.Add(message);
        if(!outgoing&&notify)Presentation.NotifyMessage(message);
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
        if(state.night==1)
        {
            Send("Supervisor","If you find damage or an electrical fault, take a photo with the phone camera.",messageId:"n1.photo.instruction");
            Send("Supervisor","Keep the photos on your phone. They go with the report when you finish the shift.",messageId:"n1.photo.report");
        }
        return CurrentId!="begin";
    }
    public void ReadMessages(string contact){foreach(var message in state.messages.ToArray())if(message.contact==contact&&!message.read){message.read=true;Publish(StoryEventKind.MessageRead,message.id??contact);}Publish(StoryEventKind.MessageRead,contact);}
    internal void EditMessage(string id,string body)
    {
        int index=state.messages.FindIndex(message=>message.id==id);
        if(index<0)return;
        if(body==null)state.messages.RemoveAt(index);
        else
        {
            var old=state.messages[index];
            state.messages[index]=new PhoneStoryMessage{id=old.id,contact=old.contact,time=old.time,body=body,outgoing=old.outgoing,read=old.read};
        }
        Changed?.Invoke();
    }
    public bool TrySubmitReport(string body)
    {
        string blocker=ShiftCloseoutBlocker();
        if(CurrentId!="report"||!string.IsNullOrEmpty(blocker))
        {Presentation.Notify(blocker??"The shift report is already filed.");return false;}
        if(!IsInArea("office.zone")){Presentation.Notify("Submit the report from the security office.");return false;}
        if(string.IsNullOrWhiteSpace(body)||body.Trim().Length<12){Presentation.Notify("Please write a short account of your shift.");return false;}
        state.report=body.Trim();
        if(AcceptsVisitorHandover)
        {
            var outstanding=state.officeDesk.signedIn.Where(row=>row.RequiresSignIn&&!row.left).Select(row=>row.name).ToArray();
            if(outstanding.Length>0)
                AddRecord("Visitor handover","Departure still to be confirmed: "+string.Join(", ",outstanding)+".");
        }
        var attached=PhonePhotos.EvidenceLabels();
        string filed=state.report;
        if(attached.Length>0)filed+="\n\nAttached photos: "+string.Join(", ",attached)+".";
        AddRecord("Nightly report submitted",filed);Signal("report.submitted");SaveCheckpoint();return true;
    }
    internal bool NeedsMaintenanceEvidence
    {
        get
        {
#if UNITY_EDITOR
            if(IsDevelopmentPreview&&!string.IsNullOrEmpty(previewEvent))return false;
#endif
            return !IsApartmentShowcase&&MaintenancePhotography.Pending(this).Any();
        }
    }
    internal void RecordMaintenanceEvidence(MaintenancePhotography.Evidence evidence)
    {
        if(Has(evidence.Signal))return;
        Emit(evidence.Signal);
        if(evidence.Task=="n2.latch"&&!Has("n2.latch.inspect"))Emit("n2.latch.inspect");
        RequestSafeRetry("Maintenance photograph");
        Presentation.Notify(evidence.Task switch
        {
            "n2.latch" => "Latch photo attached.",
            "n5.basement" when Has("n5.basement.checked")=>"Pump photo attached. Return to 1F.",
            "n5.basement"=>"Pump photo attached. Check the B1 main breaker, then return to 1F.",
            "n5.306"=>"Washer photo attached.",
            "n5.404"=>"Room 404 ceiling photo attached.",
            _=>"Maintenance evidence recorded."
        });
    }
    public bool CanTravel(string destination)
    {
        if(destination=="Alley"&&state?.night==7&&Has("n7.protection.failed")&&!Has("n7.escape.ready"))
        {
            Presentation.Notify(Has("n7.escape.key")?"Use the mechanical release beside the front gate.":
                "The entrance release has no power. Its override key is in the former guard's box in Room 602.");
            return false;
        }
        if(destination=="Alley"&&!AllowLeave)
        {
            Publish(StoryEventKind.IncorrectInteraction,"shift.exit","working");
            if(state.night>=5&&!Has("contract.left.early.reaction"))
            {
                Emit("contract.left.early.reaction");
                PlayLegacyDialogue("Aki","If I walk out now, I don't get paid.",2.8f);
            }
            Presentation.Notify(ShiftCloseoutBlocker()??"Submit the shift report in Building Services.");
            return false;
        }
        if(destination=="Alley"&&state!=null&&!state.completed&&!Has("n7.escape.started")&&BorrowedKeys().Length>0)
        {
            Presentation.Notify("Return to the office key board: "+string.Join(", ",BorrowedKeys())+".");
            return false;
        }
        if(destination=="Alley"&&state?.night!=1&&!Has("n7.escape.started")&&PhoneBattery.IsDocked){Presentation.Notify("My phone is still on the desk charger.");return false;}
        if(IsApartmentShowcase)
        {
            if(destination=="Alley"&&CurrentId=="leave")Signal("preview.depart");
            return false;
        }
        return true;
    }
    void KeysChanged(){if(state==null||restoring)return;}
    internal string[] BorrowedKeys()=>FindObjectsByType<KeyPickup>(FindObjectsInactive.Include,FindObjectsSortMode.None)
        .Where(key=>key.allowReturn&&key.gameObject.activeInHierarchy&&BuildingKeys.IsCollected(key.keyId))
        .Select(key=>key.keyId).Distinct().OrderBy(id=>id).ToArray();

    internal bool TrackFirstNightDoorKnock(Component surface)
    {
        if(state?.night!=1||!Running||Opening||FatalSequenceActive||IsApartmentShowcase||
            surface.gameObject.scene.name!="Apartment")return false;
        var door=surface.GetComponentsInParent<Transform>()
            .FirstOrDefault(part=>part.name=="Apartment Door"&&part.parent?.name=="Residential Corridor");
        if(door==null)return false;
        int number=DoorNumber(door);
        if(number<200||number>=700)return false;
        string signal="n1.door.knocked."+number;
        if(Has(signal))return false;

        var units=door.parent.Cast<Transform>()
            .Where(part=>part.name=="Apartment Door"&&part.gameObject.activeInHierarchy)
            .Select(DoorNumber).Where(unit=>unit/100==number/100).Distinct().ToArray();
        bool lastDoor=units.Length>1&&units.All(unit=>unit==number||Has("n1.door.knocked."+unit));
        var retry=lastDoor?CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the last door knock"):null;
        state.signals.Add(signal);
        if(!lastDoor)return false;
        state.signals.Add("n1.door.knock.violation");
        LethalViolation("C03",retry);
        return true;

        static int DoorNumber(Transform entry)
        {
            foreach(var plaque in entry.GetComponentsInChildren<TextMesh>())
                if(int.TryParse(plaque.text,out int unit)&&unit is >=200 and <700)return unit;
            return 0;
        }
    }

    public string ShiftCloseoutBlocker()
    {
        if(!Running)return null;
        if(Has("n7.escape.started"))return null;
        if(state.night==2&&ReportStatusAvailable&&Working)
        {
            if(NeedsMaintenanceEvidence)
                return "Photograph: "+string.Join(", ",MaintenancePhotography.Pending(this).Select(item=>item.Label))+".";
            if(!Has("horror.finished.n2.laundry"))
                return "Leave Room 306, lower your phone, and head back to the security office.";
        }
        var keys=BorrowedKeys();
        if(keys.Length>0)return "Return these keys to the office key board: "+string.Join(", ",keys)+".";
        var visitors=state.officeDesk.signedIn.Where(row=>row.RequiresSignIn&&!row.left).ToArray();
        if(visitors.Length>0&&!AcceptsVisitorHandover)return "Record the remaining visitor departures in the office register.";
        if(state.night==1&&Working&&state.officeDesk.VisitorNeedsRegister)return "Help the visitor waiting at reception.";
        var jobs=definition.management.assignments.Where(task=>task.requiredForCloseout&&!NarrativeWork.Finished(state,task.id)).ToArray();
        if(jobs.Length>0)
        {
            var visible=jobs.Where(task=>NarrativeWork.Revealed(state,task)).Select(task=>task.title).ToArray();
            if(visible.Length>0)return "Remaining work: "+string.Join(", ",visible)+".";
        }
        if(NeedsMaintenanceEvidence)return "Photograph: "+string.Join(", ",MaintenancePhotography.Pending(this).Select(item=>item.Label))+".";
        if(CurrentId=="telephone")return "Answer the desk telephone, then hang up if nobody responds.";
        if(Working&&ReportStatusAvailable&&state.night==1)
            return "Return to the security office to wrap up the shift.";
        if(CurrentId=="closeout")return "File the report from the first-floor security office.";
        return CurrentId is "report" or "leave"?null:"Continue "+definition.beats[state.index].title.ToLowerInvariant()+".";
    }
    void Interacted(IInteractionTarget target)
    {
        if(!Running||target==null)return;
        if(target is CctvMonitor||target is CctvControl)Emit("cctv.inspected");
        if(target is CctvMonitor||target is CctvControl)Publish(StoryEventKind.CctvViewed,"security.monitors");
        var viewed=target as CctvMonitor??(target as CctvControl)?.monitor;
        if(viewed?.system?.channels is {Length:>0} channels)
        {
            var channel=channels[Mathf.Clamp(viewed.ChannelIndex,0,channels.Length-1)];
            if(channel!=null)Publish(StoryEventKind.CctvViewed,"camera."+channel.cameraNumber);
        }
        var key=target as KeyPickup;
        if(key!=null)
        {
            string keyId=key.keyId;
            var interactionState=state;
            bool collected=BuildingKeys.IsCollected(keyId);
            if(!collected&&key.allowReturn&&!Has("returned."+keyId))interactionState.signals.Add("returned."+keyId);
            Publish(collected?StoryEventKind.ItemCollected:StoryEventKind.ItemReturned,keyId);
        }
        var door=target as StairAccessDoor;if(door!=null&&!door.locked){var binding=door.GetComponent<NarrativeBinding>();Publish(StoryEventKind.DoorUnlocked,binding!=null?binding.id:door.requiredKeyId);}
        var room=target as RoomAccessLock;var handle=target as RoomDoorHandle;if(room==null&&handle!=null)room=handle.roomLock;if(room!=null&&!room.locked)Publish(StoryEventKind.DoorUnlocked,room.roomNumber);
        var gate=target as RoomGateLatch;if(gate!=null&&!gate.locked)Publish(StoryEventKind.DoorUnlocked,gate.requiredKeyId+".gate");
        var power=target as PowerSwitch;if(power!=null&&power.circuit!=null){Publish(StoryEventKind.CircuitChanged,power.circuit.id,BuildingPower.IsPowered(power.circuit)?"on":"off");if(CurrentId?.StartsWith("maintenance.")==true&&power.circuit.id!="Fourth Floor"||CurrentId?.StartsWith("camera.")==true&&power.circuit.id!="CCTV Cameras")Remind();}
        var component=target as Component;if(component!=null){var binding=component.GetComponent<NarrativeBinding>();Publish(StoryEventKind.Interaction,binding!=null?binding.id:component.name);}
    }
    internal bool FormerGuardBelongingsStored=>state!=null&&state.night>3&&
        (state.highestCompletedNight>=3||state.previousReportRequests.Contains("n3.storage.602")||
         state.previousReportRequests.Contains("n3.storage.604"));

    void ApplyWorld()
    {
        foreach(var value in state.world){var binding=Binding(value.binding);if(binding!=null)binding.Apply(value.kind,value.value,value.number,value.text);}
        foreach(var value in state.doors){var binding=Binding(value.binding);if(binding!=null&&binding.door!=null){binding.door.locked=value.locked;binding.door.open=value.open;binding.door.Tick(5);}}
        foreach(var value in state.actors){var binding=Binding(value.binding);if(binding!=null&&binding.actor!=null)binding.actor.Restore(value.position,value.waypoint,value.walking);}
        if(FormerGuardBelongingsStored)
        {
            foreach(var item in FindObjectsByType<NarrativeInteractable>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(NightThreeScene.IsFormerGuardBelonging(item))item.gameObject.SetActive(false);
            var storage=GameObject.Find("Room 602");
            if(storage!=null&&storage.transform.Find("Former guard's packed belongings")==null)
                NightThreeScene.MakeStoredCarton(storage.transform,storage.transform);
        }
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
    public void SaveCheckpoint()
    {
        if(IsApartmentShowcase||state==null||Opening||restoring)return;
        if(runningSequences.Count>0){savePending=true;return;}
        savePending=false;
        RequestSafeRetry("Story progress · "+CurrentId);
    }
    public bool LoadCheckpoint()
    {
        if(IsApartmentShowcase||FatalSequenceActive)return false;
        return RestoreCheckpoint(temporaryCheckpoint,LoadingStyle.Seam);
    }
    internal bool LoadHorrorCheckpoint(string checkpoint,out bool restoredEncounter)
    {
        restoredEncounter=checkpoint!=null&&retryHistory.Exists(entry=>entry.json==checkpoint)&&
            RestoreCheckpoint(checkpoint,LoadingStyle.Brush);
        if(restoredEncounter)return true;
        for(int i=retryHistory.Count-1;i>=0;i--)
        {
            var entry=retryHistory[i];
            if(entry.encounter||entry.phase<retryPhase)continue;
            if(RestoreCheckpoint(entry.json,LoadingStyle.Brush))return true;
        }
        if(GameTransitions.Busy||state==null)return false;
        int night=state.night;
#if UNITY_EDITOR
        if(IsDevelopmentPreview)return StartDevelopmentPreview(night,previewEvent,previewStage,previewCorruption,CurrentId,DevelopmentContinuesStory);
#endif
        StartNight(night);
        lastRetryResult="Restarted the current night after all retry points were unavailable.";
        return true;
    }
    bool RestoreCheckpoint(string checkpoint,LoadingStyle loading)
    {
        if(GameTransitions.Busy||!ReadRetry(checkpoint,out var loaded,out var savedNight))return false;
        horror.Reset();
        Dialogue.Clear();
        int index=retryHistory.FindLastIndex(entry=>entry.json==checkpoint);
        if(index>=0)
        {
            var entry=retryHistory[index];
            entry.photos.Restore();
            lastRetryResult="Restored · "+entry.reason;
            for(int newer=retryHistory.Count-1;newer>index;newer--)ForgetRetry(newer);
        }
        else PhonePhotos.RestoreEvidence(loaded.signals.Contains);
        temporaryCheckpoint=checkpoint;
        requestedRetryReason=null;
        observedSafeOffice=false;
        observedSafeFloor=int.MinValue;
        definition=savedNight;
        restoring=true;
        StopAllCoroutines();runningSequences.Clear();recentEvents.Clear();savePending=false;waitingForBeatPause=false;Opening=false;Presentation.ResetView();state=loaded;work=new NarrativeWork(this);resumeScene="checkpoint";
        GameTransitions.Load(state.scene,loading);
        return true;
    }

    internal string CaptureHorrorCheckpoint(string safeSpawn,string[] objects,string reason="Before encounter",
        Vector3? position=null,Vector3? face=null)=>RecordRetry(reason,true,position,face,objects,safeSpawn);

    void CaptureRetryConditions(NightState copy,string[] objects)
    {
        CaptureRetryDoors(copy);
        var lighting=FindFirstObjectByType<LightingMoodController>();
        copy.captureHorrorLighting=lighting!=null;
        copy.horrorLighting=lighting!=null&&lighting.CurrentMood==LightingMoodController.Mood.Horror;
        copy.horrorObjects.Clear();
        foreach(var id in objects)
        {
            var binding=Binding(id);
            if(binding==null)continue;
            var target=binding.target!=null?binding.target:binding.gameObject;
            var room=target.GetComponent<RoomAccessLock>();
            var entrance=room?.entrance??binding.door??target.GetComponent<StairAccessDoor>();
            var gate=room?.gate??target.GetComponent<RoomGateLatch>();
            var maintenance=target.GetComponent<MaintenanceDoor>();
            copy.horrorObjects.Add(new HorrorObjectState {binding=id,active=target.activeSelf,
                position=target.transform.localPosition,rotation=target.transform.localRotation,
                locked=room?.locked??entrance?.locked??false,open=entrance?.open??maintenance?.open??false,
                gateLocked=gate?.locked??false,gateOpen=gate?.open??false});
        }
    }

    void ApplyHorrorSnapshot()
    {
        if(state.captureHorrorLighting)
            FindFirstObjectByType<LightingMoodController>()?.SetHorror(state.horrorLighting);
        foreach(var saved in state.horrorObjects)
        {
            var binding=Binding(saved.binding);
            if(binding==null)continue;
            var target=binding.target!=null?binding.target:binding.gameObject;
            target.transform.SetLocalPositionAndRotation(saved.position,saved.rotation);
            var room=target.GetComponent<RoomAccessLock>();
            var entrance=room?.entrance??binding.door??target.GetComponent<StairAccessDoor>();
            if(room!=null)room.locked=saved.locked;
            if(entrance!=null){entrance.locked=saved.locked;entrance.open=saved.open;entrance.Tick(5);}
            var gate=room?.gate??target.GetComponent<RoomGateLatch>();
            if(gate!=null){gate.locked=saved.gateLocked;gate.open=saved.gateOpen;gate.Tick(5);}
            var maintenance=target.GetComponent<MaintenanceDoor>();
            if(maintenance!=null)maintenance.open=saved.open;
            target.SetActive(saved.active);
        }
        state.horrorObjects.Clear();
        state.captureHorrorLighting=false;
    }

#if UNITY_EDITOR
    public bool StartDevelopmentPreview(int night,string eventId,int stage,float corruption,string beatId,bool continueStory=false)
    {
        if(GameTransitions.Busy)return false;
        var chapter=GetNight(night);
        if(chapter==null)return false;
        int index=Array.FindIndex(chapter.beats,b=>b.id==beatId);
        if(index<0)return false;
        IsApartmentShowcase=false;
        IsDevelopmentPreview=true;
        DevelopmentContinuesStory=continueStory;
        previewPhotos.Clear();
        previewEvent=eventId;
        previewPending=!string.IsNullOrEmpty(eventId)||beatId!="arrival";
        previewStage=stage;
        previewCorruption=Mathf.Clamp(corruption,0,99);
        if((string.IsNullOrEmpty(eventId)||eventId is "N1-ARRIVAL" or "CONTRACT-OPEN" or "CONTRACT-LANDLORD")&&beatId=="arrival")
        {
            previewPending=false;
            BeginNight(chapter,true,highestCompletedNight:night-1);
            if(eventId=="CONTRACT-LANDLORD")skipOpeningRequested=true;
            state.corruption=previewCorruption;
            return true;
        }
        BeginNight(chapter,false,highestCompletedNight:night-1,prepareOnly:true);
        JumpToBeat(index);
        state.corruption=previewCorruption;
        return true;
    }

    public void SetDevelopmentCorruption(float value)
    {
        if(state!=null&&!FatalSequenceActive)state.corruption=Mathf.Clamp(value,0,100);
    }

    public bool StartHorrorPrototype(HorrorProfile profile,string id,Action onEnd=null)=>horror.TryPreview(profile,id,onEnd);
    public bool PreviewDeathSequence(string id,DeathCamera? camera=null,string attack=null)=>horror.PreviewDeath(id,camera,attack);
    public string CurrentDeathSequence=>horror.SelectedDeath;
    public bool DeathSequencePlaying=>horror.DeathPlaying;
    public void SkipDeathSequence()=>horror.SkipDeath();
    public void RetryDeathSequence()=>horror.RetryDeath();
    public void PreviewCorruption(HorrorProfile profile,float value)
    {
        if(!Running||FatalSequenceActive)return;
        horror.SetPreview(profile);
        state.corruption=Mathf.Clamp(value,0,100);
    }
#endif
    internal int EndingStartStage
    {
        get
        {
#if UNITY_EDITOR
            return FinalePreviewStage;
#else
            return 0;
#endif
        }
    }
    internal static bool PrepareCheckpoint(NightState loaded,NightDefinition night)
    {
        loaded.officeDesk??=new OfficeDeskState();
        loaded.workChecks??=new List<string>();
        loaded.pendingWorkEncounters??=new List<string>();
        loaded.completedWorkEncounters??=new List<string>();
        loaded.horrorObjects??=new List<HorrorObjectState>();
        if(loaded.stepSignals==null||loaded.completedSteps==null||loaded.signals==null||loaded.tasks==null||
            loaded.keys==null||loaded.circuits==null||loaded.messages==null||loaded.world==null||loaded.doors==null||
            loaded.actors==null||loaded.cctv==null||loaded.requests==null||loaded.records==null)return false;
        loaded.heardDialogue??=new List<string>();
        loaded.previousReportRequests??=new List<string>();
        return ResolveCheckpointStep(loaded,night);
    }
    static bool ResolveCheckpointStep(NightState saved,NightDefinition night)
    {
        if(saved.version<3&&saved.night==1&&night.workBeatId=="work")
            MigrateNightOneWork(saved,night);
        if(!saved.completed&&night.unattendedOfficeLift&&(saved.stepId is "charge" or "sit" or "empty" or "collect"))
        {
            if(saved.stepId=="collect"&&!saved.signals.Contains(OfficeLiftEncounter.StartedSignal))
                saved.signals.Add(OfficeLiftEncounter.StartedSignal);
            bool missedCall=saved.stepId=="charge";
            saved.stepId=missedCall?"telephone":"report";
            saved.seconds=Mathf.Max(saved.seconds,missedCall?26*3600+13*60:29*3600+45*60);
            saved.stepSignals.Clear();
            saved.completionPauseElapsed=0;
        }
        if(!saved.completed&&!string.IsNullOrEmpty(saved.stepId))
            saved.index=Array.FindIndex(night.beats,beat=>beat.id==saved.stepId);
        if(saved.index<0||saved.index>=night.beats.Length&&!saved.completed)return false;
        saved.highestCompletedNight=Mathf.Clamp(Mathf.Max(saved.highestCompletedNight,saved.completed?saved.night:saved.night-1),0,saved.night);
        saved.version=3;
        return true;
    }

    static void MigrateNightOneWork(NightState saved,NightDefinition night)
    {
        string[] previousSteps={"arrival","handover.board","begin","rules","cctv","camera.off","camera.on","keys",
            "patrol2","patrol4","leave4","slam","return","returnkey","charge","telephone","sit","empty",
            "collect","report","leave","alley.trigger","alley.voice","home","fade"};
        string oldStep=saved.stepId;
        if(saved.version==1)
        {
            int oldIndex=saved.index;
            int mapped=oldIndex>=13?oldIndex-2:oldIndex>=8?9:oldIndex>0?oldIndex+1:0;
            if(mapped<previousSteps.Length)oldStep=previousSteps[mapped];
            if(oldIndex>=10&&oldIndex<=12)SetValue(saved.circuits,"Fourth Floor","on");
        }
        if(oldStep=="patrol3")oldStep="patrol4";
        saved.stepId=oldStep;
        int position=saved.completed?previousSteps.Length:Array.IndexOf(previousSteps,oldStep);
        if(position<4)return;

        foreach(var task in night.management.assignments)
        {
            int count=task.id switch
            {
                "cctv" => position>6?3:position==6?2:position==5||saved.stepSignals.Contains("condition.0")?1:0,
                "door.203" => position>8||position==8&&saved.stepSignals.Contains("condition.1")?1:0,
                "light.2" => position>8||position==8&&saved.stepSignals.Contains("condition.2")?1:0,
                "light.4" => position>9?1:0,
                _ => 0
            };
            NarrativeWork.RestoreChecks(saved,task,count);
        }
        SetValue(saved.tasks,"handover","Completed");
        saved.tasks.RemoveAll(value=>value.id=="services"||value.id=="corridors");
        if(position>=5)
        {
            saved.signals.Add("work.cctv.fault");
            saved.completedWorkEncounters.Add("cctv-interference");
        }
        else
        {
            saved.world.RemoveAll(value=>value.kind==NarrativeActionKind.CameraFault&&value.binding=="camera.fault");
            if(saved.stepSignals.Contains("condition.0"))saved.pendingWorkEncounters.Add("cctv-interference");
        }
        if(position>=12)
        {
            saved.completedWorkEncounters.Add("fourth-floor-slam");
            if(!saved.completedSteps.Contains(night.workBeatId))saved.completedSteps.Add(night.workBeatId);
            return;
        }
        if(position==11)saved.pendingWorkEncounters.Add("fourth-floor-slam");
        if(!saved.world.Any(value=>value.kind==NarrativeActionKind.LightFault&&value.binding=="light.fault"))
            saved.world.Add(new NarrativeWorldValue{binding="light.fault",kind=NarrativeActionKind.LightFault,value=true});
        saved.stepId=night.workBeatId;
        saved.stepSignals.Clear();
        saved.completionPauseElapsed=0;
    }
    public void JumpToBeat(int index)
    {
        if(index<0||index>=definition.beats.Length||FatalSequenceActive)return;DiscardTemporaryCheckpoint();horror.Reset();StopAllCoroutines();runningSequences.Clear();waitingForBeatPause=false;Opening=false;Presentation.ResetView();restoring=true;
        int completed=state?.highestCompletedNight??0;
        state=new NightState{seconds=definition.startSeconds,night=definition.nightNumber,battery=definition.startingBattery,highestCompletedNight=completed};work=new NarrativeWork(this);
        SeedMessages();
        BuildingKeys.Restore(new string[0]);BuildingPower.RestoreState(new NarrativeValue[0],true);CctvSystem.RestoreSelections(new NarrativeValue[0]);
        for(int i=0;i<index;i++){ReplayPersistent(definition.beats[i].enter);ReplayPersistent(definition.beats[i].exit);state.completedSteps.Add(definition.beats[i].id);}
        int working=Array.FindIndex(definition.beats,b=>b.id==definition.workBeatId),returned=Array.FindIndex(definition.beats,b=>b.id=="returnkey");
        int signIn=Array.FindIndex(definition.beats,b=>b.id=="begin");
        if(working>=0&&index>working)
        {
            foreach(var task in definition.management.assignments)
            {
                if(task.requirements.Length==0)continue;
                NarrativeWork.RestoreChecks(state,task,task.requirements.Length);
                ReplayPersistent(task.onCompletion);
            }
            state.completedWorkEncounters.AddRange(definition.workEncounters.Select(item=>item.id));
            if(index<=returned)state.keys.Add("Stairwell");
        }
        if(signIn>=0&&index>signIn)state.keys.Add("Management");
        if(returned>=0&&index>returned)state.signals.Add("returned.Stairwell");
        state.circuits=BuildingPower.CaptureState().ToList();state.mainPower=BuildingPower.MainSupply;
        state.index=index;state.scene=definition.beats[index].scene;state.playerPosition=state.scene=="Alley"?new Vector3(0,.1f,2):new Vector3(0,.1f,5);state.playerRotation=Vector3.zero;state.eyeRotation=Vector3.zero;restoring=false;
        resumeScene="jump";SceneManager.LoadScene(state.scene);
    }
    void ReplayPersistent(NarrativeAction[] actions){foreach(var action in actions)if(action.kind!=NarrativeActionKind.Sequence&&action.kind!=NarrativeActionKind.Sound&&action.kind!=NarrativeActionKind.Fade&&action.kind!=NarrativeActionKind.Subtitle&&action.kind!=NarrativeActionKind.PhoneCall&&action.kind!=NarrativeActionKind.Elevator&&action.kind!=NarrativeActionKind.ElevatorDoors&&action.kind!=NarrativeActionKind.RingTelephone&&action.kind!=NarrativeActionKind.SeatLock&&action.kind!=NarrativeActionKind.RestrictPlayer&&action.kind!=NarrativeActionKind.MoveActor&&action.kind!=NarrativeActionKind.Animation&&action.kind!=NarrativeActionKind.Scene&&action.kind!=NarrativeActionKind.InvokeBinding)Execute(action);}
    public void AdvanceClock(float minutes){state.seconds+=Mathf.Max(0,minutes)*60;Changed?.Invoke();}
    public void SkipOpening(){if(!Opening)return;if(resumeScene=="start"){skipOpeningRequested=true;return;}StopAllCoroutines();Opening=false;Presentation.ResetView();EnterBeat();AfterOpening();}
    public static void Warp(Vector3 position,Vector3 rotation,Vector3 eyeRotation)
    {
        var player=FindFirstObjectByType<AlleyStudy.AlleyWalker>();if(player==null)return;var body=player.GetComponent<CharacterController>();body.enabled=false;player.transform.SetPositionAndRotation(position,Quaternion.Euler(rotation));player.eyes.transform.localRotation=Quaternion.Euler(eyeRotation);player.ResetLiftGrounding();player.SyncLookPitch();body.enabled=true;Physics.SyncTransforms();
    }
}
