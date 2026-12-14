using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public sealed partial class NightDevelopmentWindow : EditorWindow
{
    int night=1,index;
    enum ToolPage { Chapter, Desk, Pursuit, Checkpoints, Deaths, Animation, Environment, General, Jumpscares, AkiReactions, RuleBoard }
    static readonly string[] Nights=Enumerable.Range(1,7).Select(n=>"Night "+n).ToArray();
    static readonly string[] Pages={"Chapter","Desk","Pursuit","Checkpoints","Deaths","Monster Animation","Environment","General","Jumpscares","Aki Reactions","Rule Board"};
    int scareIndex,scareSite,scareSound=1,scareMode;
    bool defaultScareDuration=true;
    float scareDuration=.32f,scareIntensity=1;
    PlayerFearAudio.Reaction akiReaction=PlayerFearAudio.Reaction.Jumpscare;
    PlayerFearAudio.Context akiContext;
    PlayerFearAudio.Channels akiChannels=PlayerFearAudio.Channels.All;
    int akiVariation,akiShot;
    bool akiPhone;
    bool alteredRuleBoard;
    ToolPage page;
    int retrySelection;
    string testMessage="Please check the entrance when you get a moment.";
    float battery=100;
    string horrorStatus;
    Vector2 scroll;
    const string PreviewRequest="Elevator.StoryDevelopment.Preview";
    static double launchDeadline;

    [InitializeOnLoadMethod]
    static void RegisterChapterLaunch()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetInt(PreviewRequest,0)>0)
            {
                launchDeadline=EditorApplication.timeSinceStartup+30;
                EditorApplication.update+=LaunchPendingNight;
            }
            if(state==PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update-=LaunchPendingNight;
                SessionState.EraseInt(PreviewRequest);
            }
        };
    }

    static void LaunchPendingNight()
    {
        int selected=SessionState.GetInt(PreviewRequest,0);
        if(selected==0||!Application.isPlaying){EditorApplication.update-=LaunchPendingNight;return;}
        if(GameTransitions.Busy&&EditorApplication.timeSinceStartup<launchDeadline)return;
        EditorApplication.update-=LaunchPendingNight;
        SessionState.EraseInt(PreviewRequest);
        string id=SessionState.GetString(PreviewRequest+".event","");
        if(!LaunchPreview(selected,string.IsNullOrEmpty(id)?null:id,SessionState.GetInt(PreviewRequest+".stage",0),
              SessionState.GetFloat(PreviewRequest+".corruption",0),SessionState.GetString(PreviewRequest+".beat","arrival"),
              SessionState.GetBool(PreviewRequest+".continue",true)))
            Debug.LogWarning("Could not start the Night "+selected+" development preview.");
    }

    void StartPreview(int chapter,string id,int stage,string beat,float corruption=0,bool continueStory=true)
    {
        if(Application.isPlaying)
        {
            browserStatus=LaunchPreview(chapter,id,stage,corruption,beat,continueStory)?"Development preview loaded.":
                "The scene is still loading or the selected chapter stage is unavailable.";
            return;
        }
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        SessionState.SetInt(PreviewRequest,chapter);
        SessionState.SetString(PreviewRequest+".event",id??"");
        SessionState.SetInt(PreviewRequest+".stage",stage);
        SessionState.SetFloat(PreviewRequest+".corruption",corruption);
        SessionState.SetString(PreviewRequest+".beat",beat);
        SessionState.SetBool(PreviewRequest+".continue",continueStory);
        EditorApplication.EnterPlaymode();
    }

    static bool LaunchPreview(int chapter,string id,int stage,float corruption,string beat,bool continueStory)
    {
        if(StoryDirector.EnsureRuntime()?.StartDevelopmentPreview(chapter,id,stage,corruption,beat,continueStory)!=true)return false;
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        return true;
    }
    [MenuItem("Horror Game/Narrative/Story Development")]
    static void ShowWindow(){GetWindow<NightDevelopmentWindow>("Story Development").minSize=new Vector2(410,300);}

    [MenuItem("Horror Game/Narrative/Preview Rule Board")]
    static void ShowRuleBoard()
    {
        var window = GetWindow<NightDevelopmentWindow>("Story Development");
        window.minSize = new Vector2(410, 300);
        window.page = ToolPage.RuleBoard;
        window.scroll = Vector2.zero;
        window.browserStatus = null;
        window.Repaint();
    }
    void OnGUI()
    {
        using(var view=new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll=view.scrollPosition;
            DrawControls();
        }
    }
    void DrawControls()
    {
        int selected=GUILayout.Toolbar(night-1,Nights)+1;
        if(selected!=night){night=selected;eventIndex=eventStage=index=chapterBeatIndex=0;eventSearch="";}
        page=(ToolPage)EditorGUILayout.Popup("Tools",(int)page,Pages);
        if (page == ToolPage.RuleBoard)
        {
            DrawRuleBoardTools();
            return;
        }
        using(new EditorGUILayout.HorizontalScope())
        using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
        {
            if(GUILayout.Button("Start Night "+night))StartPreview(night,null,0,"arrival");
            if(GUILayout.Button("Open work phase"))LoadChapterPosition("work");
        }
        var director=StoryDirector.Active;
        switch(page)
        {
            case ToolPage.Chapter: DrawEventBrowser(director);return;
            case ToolPage.Desk: DrawDeskTools(director);return;
            case ToolPage.Pursuit: DrawPursuitTools();return;
            case ToolPage.Checkpoints: DrawCheckpointTools(director);return;
            case ToolPage.Deaths: DrawDeathTools(director);return;
            case ToolPage.Animation: DrawMonsterAnimation();return;
            case ToolPage.Environment: DrawEnvironmentTools();return;
            case ToolPage.General: DrawGeneralTools(director);return;
            case ToolPage.Jumpscares: DrawJumpscareTools();return;
            case ToolPage.AkiReactions: DrawAkiReactions();return;
        }
    }

    void DrawRuleBoardTools()
    {
        if (night == 4)
            alteredRuleBoard = EditorGUILayout.Toggle("Altered rules", alteredRuleBoard);
        bool loading = Application.isPlaying ? GameTransitions.Busy : EditorApplication.isPlayingOrWillChangePlaymode;
        using (new EditorGUI.DisabledScope(loading))
        {
            if (GUILayout.Button("View board in game")) StartRuleBoardPreview();
        }
        if (!string.IsNullOrEmpty(browserStatus))
            EditorGUILayout.HelpBox(browserStatus, MessageType.Info);
    }

    void StartRuleBoardPreview()
    {
        int stage = night == 4 && alteredRuleBoard ? 1 : 0;
        StartPreview(night, StoryDirector.RuleBoardPreviewId, stage, night == 1 ? "handover.board" : "begin",
            continueStory: false);
    }

    void DrawAkiReactions()
    {
        akiReaction=(PlayerFearAudio.Reaction)EditorGUILayout.EnumPopup("Reaction",akiReaction);
        akiContext=(PlayerFearAudio.Context)EditorGUILayout.EnumPopup("Encounter",akiContext);
        akiChannels=(PlayerFearAudio.Channels)EditorGUILayout.EnumFlagsField("Preview channels",akiChannels);
        akiVariation=EditorGUILayout.Popup("Voice take",akiVariation,new[]{"Rotate takes","Take 1","Take 2","Take 3"});
        akiPhone=EditorGUILayout.Toggle("Raise phone",akiPhone);
        var choices=CloseRangeScares.Entries;
        akiShot=EditorGUILayout.Popup("Combine with",akiShot,choices.Select(item=>item.id+" · "+item.title).ToArray());
        using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Preview reaction"))
            {
                SaveReactionPreview();
                StartPreview(night,PlayerFearAudio.PreviewId,(int)akiReaction,"work",continueStory:false);
            }
            if(GUILayout.Button("Preview together"))
            {
                SaveReactionPreview();
                var shot=choices[akiShot];
                string prefix=CloseRangeScares.PreviewPrefix;
                SessionState.SetFloat(prefix+"duration",0);
                SessionState.SetFloat(prefix+"intensity",1);
                SessionState.SetInt(prefix+"sound",1);
                int stage=64|((int)akiReaction<<7)|(akiPhone||akiChannels==PlayerFearAudio.Channels.Phone?32:shot.full?16:0);
                StartPreview(night,prefix+shot.id,stage,shot.site==CloseRangeScares.Site.Alley?"arrival":"work",continueStory:false);
            }
            if(GUILayout.Button("Reset preview"))StartPreview(night,null,0,"work",continueStory:false);
        }
    }

    void SaveReactionPreview()
    {
        string id=PlayerFearAudio.PreviewId;
        SessionState.SetInt(id+".channels",(int)akiChannels);
        SessionState.SetInt(id+".context",(int)akiContext);
        SessionState.SetInt(id+".variation",akiVariation-1);
        SessionState.SetBool(id+".phone",akiPhone);
    }

    void DrawJumpscareTools()
    {
        var all=CloseRangeScares.Entries;
        var pool=CloseRangeScares.Pool(night);
        scareIndex=EditorGUILayout.Popup("Scare",scareIndex,all.Select(cue=>cue.id+" · "+cue.title).ToArray());
        var shot=all[scareIndex];
        bool authoredOnly=shot.cues.Length==1&&shot.cues[0]==CloseRangeScares.Cue.Authored||
            shot.shot==CloseRangeScares.Shot.Glass&&night is 2 or 3;
        EditorGUILayout.LabelField(pool.Contains(shot)?(authoredOnly?"Authored production cue":"Reactive pool"):"Preview only for this night");
        var sites=new[]{"Default"}.Concat(System.Enum.GetNames(typeof(CloseRangeScares.Site))).ToArray();
        scareSite=EditorGUILayout.Popup("Location",scareSite,sites);
        scareMode=EditorGUILayout.Popup("Presentation",scareMode,new[]{"First-person","Full-screen","Phone camera"});
        scareSound=EditorGUILayout.Popup("Audio",scareSound,new[]{"Muted","Encounter sound","Loud horror impact"});
        defaultScareDuration=EditorGUILayout.Toggle("Use authored duration",defaultScareDuration);
        if(!defaultScareDuration)scareDuration=EditorGUILayout.Slider("Duration (seconds)",scareDuration,.10f,.80f);
        scareIntensity=EditorGUILayout.Slider("Intensity",scareIntensity,.35f,1.4f);
        using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Preview / Replay"))StartScare(shot);
            if(GUILayout.Button("Random in this night"))
            {
                var random=pool[Random.Range(0,pool.Length)];
                scareIndex=System.Array.IndexOf(all,random);
                StartScare(random);
            }
            if(GUILayout.Button("Reset preview"))StartPreview(night,null,0,"work",continueStory:false);
        }
    }

    void StartScare(CloseRangeScares.Entry shot)
    {
        string prefix=CloseRangeScares.PreviewPrefix;
        SessionState.SetFloat(prefix+"duration",defaultScareDuration?0:scareDuration);
        SessionState.SetFloat(prefix+"intensity",scareIntensity);
        SessionState.SetInt(prefix+"sound",scareSound);
        bool alley=scareSite==1||scareSite==0&&shot.site==CloseRangeScares.Site.Alley;
        StartPreview(night,prefix+shot.id,scareSite|(scareMode==1?16:scareMode==2?32:0),alley?"arrival":"work",continueStory:false);
    }

    void DrawGeneralTools(StoryDirector director)
    {
        if(!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to select and replay a chapter encounter.",MessageType.Info);
            if(GUILayout.Button("Enter Play Mode"))EditorApplication.isPlaying=true;
            return;
        }
        if(director==null){EditorGUILayout.HelpBox("Story runtime is not loaded.",MessageType.Warning);return;}
        if(!director.IsDevelopmentPreview){EditorGUILayout.HelpBox("Start a development night to change runtime state.",MessageType.Info);return;}
        EditorGUILayout.LabelField("Current",director.state==null?"Starting…":"Night "+director.state.night+" · "+director.CurrentId+" · "+director.ClockText);
        if(director.Opening&&GUILayout.Button("Skip opening (development)"))director.SkipOpening();
        if(director.definition==null||director.state==null)return;
        index=EditorGUILayout.Popup("Step",Mathf.Clamp(index,0,director.definition.beats.Length-1),director.definition.beats.Select(b=>b.id+" — "+b.objective).ToArray());
        if(GUILayout.Button("Jump to selected step"))director.JumpToBeat(index);
        if(GUILayout.Button("Complete current objective (TEST ONLY)"))CompleteTestStep();
        if(GUILayout.Button("Recall current guidance"))director.RecallObjective();
        EditorGUILayout.BeginHorizontal();if(GUILayout.Button("Clock +15 min"))director.AdvanceClock(15);if(GUILayout.Button("Clock +1 hour"))director.AdvanceClock(60);EditorGUILayout.EndHorizontal();
        testMessage=EditorGUILayout.TextField("Supervisor text",testMessage);if(GUILayout.Button("Send test message"))director.Send("Supervisor",testMessage);
        battery=EditorGUILayout.Slider("Battery %",battery,0,100);if(GUILayout.Button("Apply battery")){var phone=Object.FindFirstObjectByType<PhoneBattery>();if(phone!=null)phone.SetCharge(battery);}
        if(GUILayout.Button("Save checkpoint"))director.SaveCheckpoint();if(GUILayout.Button("Load checkpoint"))director.LoadCheckpoint();
        if(GUILayout.Button("Test NPC waypoint movement"))SpawnTestActor();
        DrawHorrorTools(director);
        var reception=Object.FindFirstObjectByType<OfficeDeskDuty>();
        if(reception==null)return;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Desk duty tests",EditorStyles.boldLabel);
        if(!director.Working)
        {
            EditorGUILayout.HelpBox("Start the shift and finish Regulations to test reception during ordinary work.",MessageType.Info);
            return;
        }
        var visitors=reception.GetComponent<DeskNpcEncounter>();
        if(visitors!=null)
        {
            if(visitors.Current!=null)EditorGUILayout.LabelField("Visitor",visitors.Current.id+" · "+visitors.Current.phase);
            if(!string.IsNullOrEmpty(visitors.QueuedId))EditorGUILayout.LabelField("Queued visitor",visitors.QueuedId);
            using(new EditorGUI.DisabledScope(visitors.Current!=null||!string.IsNullOrEmpty(visitors.QueuedId)||reception.Waiting!=null))
            {
                if(GUILayout.Button("Queue Mr. Nakamura"))visitors.Queue("nakamura");
                if(GUILayout.Button("Queue Ito (Room 404)"))visitors.Queue("ito");
            }
        }
        EditorGUILayout.Space();
        if(GUILayout.Button("Test bell and register without NPC"))reception.Arrive(reception.demoDelivery);
        if(GUILayout.Button("Test resident complaint without NPC"))reception.Arrive(reception.demoResident);
        if(GUILayout.Button("Mark test delivery departed"))reception.Depart(reception.demoDelivery.id);
    }

    void DrawCheckpointTools(StoryDirector director)
    {
        EditorGUILayout.LabelField("Retry checkpoints",EditorStyles.boldLabel);
        if(director?.state==null)
        {
            EditorGUILayout.HelpBox("Start a night or encounter preview to inspect its retry history.",MessageType.Info);
            return;
        }
        EditorGUILayout.LabelField("Running night",director.state.night.ToString());
        string[] history=director.DevelopmentRetryHistory;
        if(history.Length==0)EditorGUILayout.HelpBox("No safe checkpoint has been recorded.",MessageType.Info);
        using(new EditorGUI.DisabledScope(!director.IsDevelopmentPreview||GameTransitions.Busy))
        {
            if(GUILayout.Button("Preview death and retry"))director.PreviewDeathSequence(null,null);
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUI.DisabledScope(!director.DeathSequencePlaying))
                    if(GUILayout.Button("Skip death cinematic"))director.SkipDeathSequence();
                using(new EditorGUI.DisabledScope(!director.FatalSequenceActive||director.DeathSequencePlaying))
                    if(GUILayout.Button("Try Again"))director.RetryDeathSequence();
            }
            if(history.Length!=0)
            {
                retrySelection=EditorGUILayout.Popup("Checkpoint",Mathf.Clamp(retrySelection,0,history.Length-1),
                    history.Select(item=>item.Split('\n')[0]).ToArray());
                EditorGUILayout.LabelField(history[retrySelection],EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(director.DevelopmentRetryDetails(retrySelection),EditorStyles.wordWrappedLabel);
                if(GUILayout.Button("Restore selected checkpoint"))director.RestoreDevelopmentRetry(retrySelection);
            }
        }
        if(!director.IsDevelopmentPreview)EditorGUILayout.LabelField("Start a development preview to test restoration.");
        if(!string.IsNullOrEmpty(director.DevelopmentRetryResult))
            EditorGUILayout.LabelField(director.DevelopmentRetryResult,EditorStyles.wordWrappedLabel);
    }

    void DrawDeskTools(StoryDirector director)
    {
        EditorGUILayout.LabelField("Security office · animation and interaction checks",EditorStyles.boldLabel);
        using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
        {
            if(GUILayout.Button("Chair · start standing"))StartPreview(night,"DESK-CHECK",0,"work");
            if(GUILayout.Button("Chair · start seated"))StartPreview(night,"DESK-CHECK",1,"work");
            if(GUILayout.Button("Visitor register and reception controls"))StartPreview(night,"DESK-CHECK",2,"work");
            if(GUILayout.Button("Radio and CCTV from the desk"))StartPreview(night,"DESK-CHECK",3,"work");
            if(night<=6&&GUILayout.Button(night==6?"Nakamura · Room 601 departure and farewell":"Nakamura · arrival and conversation"))
                StartPreview(night,night==6?"N6-NAKAMURA":"DESK-NAKAMURA",0,"work");
            if((night is 1 or 2 or 4 or 5)&&GUILayout.Button("Ito · entrance, sign-in, delivery and departure"))
                StartPreview(night,night==5?"N5-ITO":"DESK-ITO",0,"work");
            if(night==5&&GUILayout.Button("Ito · reception farewell and sign-out"))StartPreview(5,"N5-ITO",1,"work");
        }
        EditorGUILayout.HelpBox("Use the actual chair, visitor register, reception receiver, radio and monitors in the Game view. Space stands up from the chair.",MessageType.Info);
        if(director?.state?.night!=night||!director.IsDevelopmentPreview)return;
        var chair=director.Binding("security.chair")?.chair;
        var events=Object.FindFirstObjectByType<DeskNpcEncounter>();
        var duty=events?.desk;
        if(chair!=null)EditorGUILayout.LabelField("Aki",chair.IsOccupied?"Seated":"Standing");
        if(events?.Current!=null)EditorGUILayout.LabelField("Visitor",events.Current.id+" · "+events.Current.phase);
        if(!string.IsNullOrEmpty(events?.QueuedId))EditorGUILayout.LabelField("Queued visitor",events.QueuedId);
        if(duty!=null)
        {
            EditorGUILayout.LabelField("Reception",duty.CanAnswer?"Ready to answer":duty.CanSignIn?"Ready to sign in":duty.CanSignOut?"Ready to sign out":"Waiting");
            EditorGUILayout.LabelField("Register rows",director.state.officeDesk.signedIn.Count.ToString());
        }
    }

    void DrawPursuitTools()
    {
        EditorGUILayout.LabelField("Monster AI and Chase",EditorStyles.boldLabel);
        if(Application.isPlaying&&StoryDirector.Active!=null)
            EditorGUILayout.HelpBox(StoryDirector.Active.DevelopmentMonsterInspection,MessageType.None);
        using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
        {
            if(GUILayout.Button("Night 5 · basement approach"))StartPreview(5,"N5-BASEMENT",0,"work");
            if(GUILayout.Button("Night 5 · active basement chase"))StartPreview(5,"N5-BASEMENT",1,"work");
            if(GUILayout.Button("Night 6 · corridor patrol"))StartPreview(6,"N6-ROAM",0,"work");
            if(GUILayout.Button("Night 6 · active corridor pursuit"))StartPreview(6,"N6-ROAM",2,"work");
            if(GUILayout.Button("Night 6 · investigate a hiding place"))StartPreview(6,"N6-HIDE",0,"work");
            if(GUILayout.Button("Night 6 · search after losing Aki"))StartPreview(6,"N6-SEARCH",0,"work");
            if(GUILayout.Button("Night 6 · Room 404 pursuit"))StartPreview(6,"N6-404",0,"work");
            if(GUILayout.Button("Night 6 pursuit · ascending"))StartPursuit(0);
            if(GUILayout.Button("Night 6 pursuit · descending"))StartPursuit(1);
            if(GUILayout.Button("Night 7 ceiling pursuit · ascending"))StartPursuit(0,7);
            if(GUILayout.Button("Night 7 ceiling pursuit · descending"))StartPursuit(1,7);
            if(GUILayout.Button("Night 7 · office protection failure"))StartPreview(7,"N7-FAILURE",0,"emergency");
            if(GUILayout.Button("Night 7 · active escape"))StartPreview(7,"N7-ESCAPE",1,"emergency");
            if(GUILayout.Button("Night 7 · Room 602 key retrieval"))StartPreview(7,"N7-ESCAPE",2,"emergency");
            if(GUILayout.Button("Night 7 · 6F lift interruption"))StartPreview(7,"N7-ESCAPE",3,"emergency");
            if(GUILayout.Button("Night 7 · 3F stair descent"))StartPreview(7,"N7-ESCAPE",4,"emergency");
            if(GUILayout.Button("Night 7 · entrance release and outdoor pursuit"))StartPreview(7,"N7-ESCAPE",5,"emergency");
        }
        if(StoryDirector.Active?.IsDevelopmentPreview==true&&FindFirstObjectByType<AlleyStudy.AlleyWalker>() is { } walker)
        {
            EditorGUILayout.LabelField("Aki",$"{walker.DevelopmentSpeed:0.00} m/s · {walker.DevelopmentStamina:P0} stamina");
            walker.DevelopmentStamina=EditorGUILayout.Slider("Current stamina",walker.DevelopmentStamina,0,1);
            walker.developmentWalk=EditorGUILayout.Slider("Walk speed",walker.developmentWalk>0?walker.developmentWalk:walker.speed,1.5f,3);
            walker.developmentSprint=EditorGUILayout.Slider("Sprint speed",walker.developmentSprint,3.1f,6f);
            walker.developmentDuration=EditorGUILayout.Slider("Full stamina (seconds)",walker.developmentDuration,2,16);
            walker.developmentRecovery=EditorGUILayout.Slider("Recovery (seconds)",walker.developmentRecovery,3,20);
            var options=StoryDirector.Active.GetDevelopmentPursuitTuning();
            if(options!=null)
            {
                float range=EditorGUILayout.Slider("Detection range",options[0],3,14);
                float speed=EditorGUILayout.Slider("Pursuit speed multiplier",options[1],.65f,1.5f);
                float acceleration=EditorGUILayout.Slider("Acceleration",options[2],3,20);
                float anticipation=EditorGUILayout.Slider("Anticipation (seconds)",options[3],.1f,.8f);
                float reach=EditorGUILayout.Slider("Capture reach",options[4],.7f,1.5f);
                float search=EditorGUILayout.Slider("Search time (seconds)",options[5],15,45);
                float stairs=EditorGUILayout.Slider("Stair chase speed",options[6],2,5);
                StoryDirector.Active.SetDevelopmentPursuitTuning(range,speed,acceleration,anticipation,reach,search,stairs);
            }
        }
        DrawRuntimeStatus(StoryDirector.Active);
    }

    void StartPursuit(int stage,int night=6)=>StartPreview(night,HasshakuDevelopmentPreview.PursuitEventId,stage,"work",continueStory:false);

    void DrawEnvironmentTools()
    {
        EditorGUILayout.LabelField("Environmental storytelling",EditorStyles.boldLabel);
        using(new EditorGUI.DisabledScope(GameTransitions.Busy))
        {
            if(GUILayout.Button("Missing person poster"))Open("ENV-POSTER","arrival");
            if(GUILayout.Button("Phone history"))Open("CONTRACT-LANDLORD","arrival");
            if(night>=2&&GUILayout.Button("Yuri's notebook"))Open("ENV-YURI","work");
            if(GUILayout.Button("Room 601 doorway"))Open("ENV-601","work");
            if(night==3&&GUILayout.Button("Former guard's belongings"))Open("N3-15","work");
            if(night==6&&GUILayout.Button("Former guard's belongings in storage"))Open("N6-BOX","work");
            if(night is >=4 and <=6&&GUILayout.Button("Room 404"))Open("N"+night+"-404","work");
            if(night==5&&GUILayout.Button("Vacant Room 502"))Open("N5-502","work");
            if(night==4&&GUILayout.Button("Storm damage"))Open("N4-05","arrival",1);
        }

        void Open(string eventId,string beat,int stage=0)
        {
            StartPreview(night,eventId,stage,beat);
        }
    }
    void DrawHorrorTools(StoryDirector director)
    {
        var profile=HorrorPrototypeSetup.Load();
        if(profile==null)return;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Phase 6 prototypes",EditorStyles.boldLabel);
        if(director.state.night!=1)
        {
            EditorGUILayout.HelpBox("Load Night 1 to run the original Phase 6 prototypes.",MessageType.Info);
            return;
        }
        EditorGUILayout.HelpBox("Use a clear apartment corridor. Walk forward to finish Footsteps. Open the phone to test the passenger's clock anomaly. Open Room 000 and look inside, then retreat or step across its threshold.",MessageType.Info);
        if(GUILayout.Button("Select editable prototype profile"))Selection.activeObject=profile;
        using(new EditorGUI.DisabledScope(director.FatalSequenceActive))
        {
            EditorGUI.BeginChangeCheck();
            float value=EditorGUILayout.Slider("Corruption (development)",director.state.corruption,0,100);
            if(EditorGUI.EndChangeCheck())director.PreviewCorruption(profile,value);
            foreach(var id in new[]{"following-footsteps","disturbance","passenger-time","room-000"})
                if(GUILayout.Button(id switch{"following-footsteps"=>"Test following footsteps","disturbance"=>"Test major disturbance",
                    "passenger-time"=>"Test passenger's question",_=>"Arm Room 000"}))
                    horrorStatus=HorrorPrototypeSetup.Arm(director,profile,id)?"Encounter armed.":
                        "Start a clear Night 1 gameplay moment in Apartment before arming an encounter.";
            if(GUILayout.Button("Answer the passenger without checking"))
                director.Publish(StoryEventKind.Signal,"passenger.time.answered");
        }
        if(!string.IsNullOrEmpty(horrorStatus))EditorGUILayout.LabelField(horrorStatus,EditorStyles.wordWrappedLabel);
    }
    public static void CompleteTestStep()
    {
        var director=StoryDirector.Active;if(director==null||!director.Running)return;var step=director.definition.beats[director.state.index];foreach(var condition in step.conditions.ToArray())director.Publish(condition.kind,condition.target,condition.value);foreach(var signal in step.waitForSignals.ToArray())director.Emit(signal);
    }
    public static void SpawnTestActor()
    {
        var player=Object.FindFirstObjectByType<AlleyStudy.AlleyWalker>();if(player==null)return;
        var prefab=Resources.Load<GameObject>("Narrative/Resident Placeholder");if(prefab==null)return;var root=Object.Instantiate(prefab);root.name="Development NPC (not a Night 1 character)";root.transform.position=player.transform.position+player.transform.forward*1.7f;root.GetComponentInChildren<NarrativeActor>().Begin();
    }
    void OnInspectorUpdate(){Repaint();}
}
