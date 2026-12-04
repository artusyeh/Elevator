using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public sealed partial class NightDevelopmentWindow : EditorWindow
{
    int night=1,index;
    bool generalTools;
    string testMessage="Please check the entrance when you get a moment.";
    float battery=100;
    string horrorStatus;
    Vector2 scroll;
    const string PendingNight = "Elevator.StoryDevelopment.PendingNight";

    [InitializeOnLoadMethod]
    static void RegisterChapterLaunch()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetInt(PendingNight,0)>0)
                EditorApplication.delayCall+=LaunchPendingNight;
        };
    }

    static void LaunchPendingNight()
    {
        int selected=SessionState.GetInt(PendingNight,0);
        SessionState.EraseInt(PendingNight);
        if(selected==0||!Application.isPlaying)return;
        if(StoryDirector.EnsureRuntime()?.StartDevelopmentPreview(selected,null,0,0,"arrival",continueStory:true)!=true)
            Debug.LogWarning("Could not start the Night "+selected+" development preview.");
    }

    void StartSelectedNight()
    {
        if(Application.isPlaying)
        {
            LoadChapterPosition("arrival");
            return;
        }
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        SessionState.SetInt(PendingNight,night);
        EditorApplication.EnterPlaymode();
    }
    [MenuItem("Horror Game/Narrative/Story Development")]
    static void ShowWindow(){GetWindow<NightDevelopmentWindow>("Story Development");}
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
        EditorGUILayout.LabelField("Night authoring / development only",EditorStyles.boldLabel);
        int tab=GUILayout.Toolbar(generalTools?4:night-1,new[]{"Night 1","Night 2","Night 3","Night 4","General Tools"});
        generalTools=tab==4;
        if(!generalTools&&tab+1!=night){night=tab+1;eventIndex=eventStage=index=0;}
        var director=StoryDirector.Active;
        if(!generalTools)
        {
            using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
                if(GUILayout.Button("Start Night "+night))StartSelectedNight();
        }
        if(!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to select and replay a chapter encounter.",MessageType.Info);
            if(GUILayout.Button("Enter Play Mode"))EditorApplication.isPlaying=true;
            return;
        }
        if(!generalTools){DrawEventBrowser(director);return;}
        if(director==null){EditorGUILayout.HelpBox("Story runtime is not loaded.",MessageType.Warning);return;}
        EditorGUILayout.LabelField("Current",director.state==null?"Starting…":"Night "+director.state.night+" · "+director.CurrentId+" · "+director.ClockText);
        if(GUILayout.Button("Start / reset selected night"))director.StartDevelopmentPreview(night,null,0,0,"arrival",continueStory:true);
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
