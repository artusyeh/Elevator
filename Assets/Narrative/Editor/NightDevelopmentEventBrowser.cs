using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed partial class NightDevelopmentWindow
{
    sealed class EventEntry
    {
        public readonly string id,label,location,beat,requirements,rule;
        public readonly int penalty;
        public readonly string[] stages;
        public EventEntry(string id,string label,string requirements,string rule="",int penalty=0,string beat="work",params string[] stages)
        {
            this.id=id;this.label=label;this.requirements=requirements;this.rule=rule;this.penalty=penalty;this.beat=beat;
            location=beat=="arrival"?"Alley":"Apartment";
            this.stages=stages.Length>0?stages:new[]{"Before the encounter"};
        }
    }

    static readonly EventEntry[] SecondNight={
        new("N2-01","Cat encounter","Walk toward the side passage.","",0,"arrival"),
        new("N2-02","Bicycle bell","Walk past the parked bicycle.","",0,"arrival"),
        new("N2-03","Vending machine dispensing","Pass the existing vending machine.","",0,"arrival"),
        new("N2-04","Mrs. Sato and the loose charm","Inspect the paper charm at Room 201."),
        new("N2-05","Falling fire extinguisher","Walk along the 3F corridor past the cabinet."),
        new("N2-06","Yuri, the elevator and Room 502","Share the elevator with Yuri, or meet her at 503.","Ordinary phone use",0,"work",
            "Before Yuri boards","Inside the lift for the conversation","The ordinary time question"),
        new("N2-07","Initial washing machine impact","Inspect the washer through the open Room 305 doorway."),
        new("N2-08","Unplugged washer restart","Leave the doorway after unplugging the washer.","Leave the washer door closed",18,"work",
            "Normal maintenance","After unplugging","Before the restart"),
        new("N2-09","Following footsteps","Walk forward through the 4F corridor.","Maintain pace and avoid turning around",8),
        new("N2-10","Fluorescent light explosion","Walk under the center 5F light."),
        new("N2-11","Security office window impact","Remain in or move naturally around the security office.","",0,"closeout"),
        new("N2-12","Distant vocalization","The window impact has passed. Wait for the distant call.","",0,"closeout"),
        new("N2-13","A shadow in the photograph","Wait for the cat to hiss. The camera opens in the preview. Take a photo and compare it with the live view.","",0,"arrival"),
        new("N2-14","Disappearing notification","Walk forward into the 4F corridor. After the vibration, open the phone and check WhatsApp."),
        new("N2-LATCH","Room 201 latch repair","Inspect the latch and tighten it. The utility screwdriver is available."),
        new("N2-LIGHTS","Second-floor lighting inspection","Inspect the existing fixture halfway along 2F."),
        new("N2-PROTECTION","Salt and charm inspection","Check both the salt line and paper charm outside Room 201."),
        new("N2-NOTE","Mrs. Sato hands over the note","Talk to Mrs. Sato after the simulated earlier introduction. Pick up the folded note."),
        new("N2-DELIVER","Deliver the note to Yuri","Knock at 503 and hand over the folded note."),
        new("N2-END","Complete Night 2 closing sequence","Experience the office events, report, and walk home.","",0,"closeout")
    };

    static readonly EventEntry[] ThirdNight={
        new("N3-01","Sushi restaurant shutter impact","Walk past Minato Sushi.","",0,"arrival"),
        new("N3-02","First Hasshaku-sama sighting","Approach the alley junction and look naturally toward it.","",0,"arrival","Before the junction","Observation position"),
        new("N3-03","Empty side passage","Approach the now-empty junction.","",0,"arrival"),
        new("N3-04","Vending machine electrical burst","Pass the existing vending machine.","",0,"arrival"),
        new("N3-05","Yuri and her mother's voice","Speak with Yuri in the shared lift or knock at Room 503.","",0,"work","Before Yuri boards","Conversation at Room 503"),
        new("N3-06","Infant crying","Follow up at 404 or start at the corridor approach.","Leave the area without approaching the cry",18,"work","Knock at Room 404","Before the cry"),
        new("N3-07","Residential door impact","Walk toward the closed residential door on 3F."),
        new("N3-08","The passenger asking for time","Open the phone at the time question. Lower and reopen it to test the frozen 02:13 display.","Avoid raising the phone after the time question",18,"work","Before boarding","Inside the cabin before the question","Ready for the phone violation"),
        new("N3-09","Banging elevator","Wait at the 1F landing for the existing elevator to arrive.","Remain outside the cabin",30),
        new("N3-10","Mailbox impact","Walk past the lobby mailboxes."),
        new("N3-11","CCTV signal burst","Interact with a physical CRT monitor."),
        new("N3-12","Woman in white on CCTV","Interact with a physical CRT monitor. E switches channels; Z zooms the affected view.","Switch away promptly. Avoid zooming or returning",30),
        new("N3-13","Impossible office camera","Interact with a physical CRT monitor.","E switches off the affected feed",30),
        new("N3-14","Aki's visitor register and false maintenance record","Inspect the physical register, then report the discrepancy.","Leave Aki's departure field blank",18),
        new("N3-15","Former guard's belongings","Pack the existing props and put them on the shelf in 604.","",0,"work","Pack at the security desk","Enter Room 604 with the packed items"),
        new("N3-16","Mrs. Sato's warning","Speak to Mrs. Sato at Room 201.","",0,"work","Aki missed the alley figure","Aki saw the alley figure"),
        new("N3-17","Hasshaku-sama passes the office window","Remain in the office and let the lift arrive.","",0,"closeout","Before elevator movement","Before 1F arrival"),
        new("N3-18","Camera-only woman","Compare the live Camera App view with the corridor. Lower and raise the phone to see the position change."),
        new("N3-19","Vacant Room 502 notification","Patrol 5F near Room 503. Open Apartment Management → Maintenance and click the new Room 502 request."),
        new("N3-END","Complete Night 3 ending","Experience the office-window sequence, submit the report and walk home.","",0,"closeout")
    };

    int eventIndex,eventStage;
    float startingCorruption;
    bool showLegacyControls;
    string browserStatus;

    void DrawEventBrowser(StoryDirector director)
    {
        var events=night==2?SecondNight:ThirdNight;
        eventIndex=Mathf.Clamp(eventIndex,0,events.Length-1);
        int selected=EditorGUILayout.Popup("Encounter",eventIndex,events.Select(e=>e.id+" · "+e.label).ToArray());
        if(selected!=eventIndex){eventIndex=selected;eventStage=0;}
        var entry=events[eventIndex];
        eventStage=EditorGUILayout.Popup("Starting stage",Mathf.Clamp(eventStage,0,entry.stages.Length-1),entry.stages);
        startingCorruption=EditorGUILayout.Slider("Starting Corruption",startingCorruption,0,99);
        EditorGUILayout.LabelField("Scene",entry.location);
        EditorGUILayout.LabelField("Prerequisites",entry.requirements,EditorStyles.wordWrappedLabel);
        if(!string.IsNullOrEmpty(entry.rule))EditorGUILayout.LabelField("Rule",entry.rule,EditorStyles.wordWrappedLabel);
        EditorGUILayout.LabelField("Violation penalty",entry.penalty+" Corruption");
        using(new EditorGUI.DisabledScope(GameTransitions.Busy))
        {
            if(GUILayout.Button("Play Selected Encounter"))LoadEvent(entry);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Restart Encounter"))LoadEvent(entry);
                if(GUILayout.Button("Restore Encounter Setup"))LoadEvent(entry);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Stop Encounter"))LoadChapterPosition("work");
                if(GUILayout.Button("Return to Night Start"))LoadChapterPosition("arrival");
                if(GUILayout.Button("Return to Open Work Phase"))LoadChapterPosition("work");
            }
        }

        if(director?.state!=null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Playing",director.IsDevelopmentPreview?
                "Night "+director.state.night+" · "+(director.DevelopmentEvent??"Chapter start or open work"):
                "Ordinary game · Night "+director.state.night);
            EditorGUILayout.LabelField("Stage",director.DevelopmentStage);
            EditorGUILayout.LabelField("Current rule",director.DevelopmentRule??"None active");
            float amount=EditorGUILayout.Slider("Corruption (development)",director.state.corruption,0,100);
            if(director.IsDevelopmentPreview&&!Mathf.Approximately(amount,director.state.corruption))director.SetDevelopmentCorruption(amount);
            EditorGUILayout.LabelField("Violation detected",director.DevelopmentViolation?"Yes":"No");
            EditorGUILayout.LabelField("Completed",director.DevelopmentComplete?"Yes":"No");
        }
        if(!string.IsNullOrEmpty(browserStatus))EditorGUILayout.HelpBox(browserStatus,MessageType.Info);
        showLegacyControls=EditorGUILayout.Foldout(showLegacyControls,"Existing tools and Phase 6 prototypes",true);
        EditorGUILayout.Space();
    }

    void LoadEvent(EventEntry entry)
    {
        var director=StoryDirector.EnsureRuntime();
        if(director!=null&&director.StartDevelopmentPreview(night,entry.id,eventStage,startingCorruption,entry.beat))
        {
            browserStatus="Preview loaded with temporary chapter state. Click the Game view for first-person control.";
            EditorApplication.ExecuteMenuItem("Window/General/Game");
        }
        else browserStatus="The scene is still loading or the selected night content is unavailable.";
    }

    void LoadChapterPosition(string at)
    {
        var director=StoryDirector.EnsureRuntime();
        if(director!=null&&director.StartDevelopmentPreview(night,null,0,startingCorruption,at))
            browserStatus=at=="arrival"?"Temporary chapter start loaded.":"Encounter cleared. Open work phase loaded.";
    }
}
