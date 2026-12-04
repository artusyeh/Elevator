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
            location=beat is "arrival" or "alley.trigger" or "alley.voice" or "home"?"Alley":"Apartment";
            this.stages=stages.Length>0?stages:new[]{"Before the encounter"};
        }
    }

    static readonly EventEntry[] FirstNight={
        new("N1-ARRIVAL","Chapter opening and alley arrival","Play the opening and walk to Aoba Apartments.","",0,"arrival"),
        new("N1-CAT","Cat runs across the alley","Walk forward past the bins and side passage.","",0,"arrival"),
        new("N1-SHUTTER","Scrape behind the closed sushi shutter","Pass Minato Sushi and listen near the shutter.","",0,"arrival"),
        new("N1-BOARD","Physical handover board","Read the board by the mailboxes.","",0,"handover.board"),
        new("N1-SHIFT","Unlock the office and sign in","Find the office key, unlock the door and clock in on the phone.","",0,"begin"),
        new("N1-GUARD","Previous guard's belongings","Examine the jacket, mug, logbook or other personal effects."),
        new("N1-RULES","Read the Regulations","Open Apartment Management and finish the Regulations page.","",0,"rules"),
        new("N1-CCTV","CCTV signal failure","Interact with the CRT, let the feed fail, and cycle CCTV Cameras power.",
            "",0,"work","Before viewing the feed","Feed fault reproduced"),
        new("N1-LATCH","Room 203 latch","Inspect the actual Room 203 door latch."),
        new("N1-LIGHT2","Second-floor light check","Check the fixture in the 2F corridor."),
        new("N1-LIGHT4","Fourth-floor light fault","Approach the faulty corridor fixture and inspect it from the hallway."),
        new("N1-SLAM","The sound on the fourth floor","After checking the light, leave toward the stairs or lift."),
        new("N1-NAKAMURA","Nakamura returns home","Speak to Nakamura at reception. Residents do not sign in."),
        new("N1-ITO","Delivery visitor and register","Speak to Ito, sign him in at the desk, then document his departure."),
        new("N1-KEY","Return the stairwell key","Hang the existing key back on its hook.","",0,"returnkey"),
        new("N1-CALL","Silent desk call","Answer the ringing desk telephone.","",0,"telephone"),
        new("N1-LIFT","Uncalled empty elevator","Stay naturally near the office. The lift makes a real trip and opens empty.",
            "",0,"returnkey","Standing near the office","Waiting at the office window"),
        new("N1-REPORT","End-of-shift report","Submit the physical or phone incident report.","",0,"report"),
        new("N1-VOICE","Distant vocalization in the alley","Walk a few steps to the voice trigger and keep going.","",0,"alley.trigger"),
        new("N1-END","Complete Night 1 ending","Submit the shift report, leave the building and walk home.","",0,"report")
    };

    static readonly EventEntry[] SecondNight={
        new("N2-01","Cat encounter","Walk toward the side passage.","",0,"arrival"),
        new("N2-02","Bicycle bell","Walk past the parked bicycle.","",0,"arrival"),
        new("N2-03","Vending machine dispensing","Pass the existing vending machine.","",0,"arrival"),
        new("N2-SATO","First conversation with Mrs. Sato","Knock on Room 201. The shift and building access are already set up."),
        new("N2-04","Mrs. Sato and the loose charm","The latch is repaired. Inspect the paper charm at Room 201."),
        new("N2-05","Falling fire extinguisher","Walk along the 3F corridor past the cabinet."),
        new("N2-06","Yuri, the elevator and Room 502","Share the elevator with Yuri, or meet her at 503.","Ordinary phone use",0,"work",
            "Before Yuri boards","Inside the lift for the conversation","The ordinary time question"),
        new("N2-07","Initial washing machine impact","Inspect the washer through the open Room 306 doorway."),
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
        new("N3-15","Former guard's belongings","Pack and pick up the box at the desk. Borrow the 602 key and place the box inside the storage room.","",0,"work","Pack at the security desk","Enter Room 602 carrying the packed box"),
        new("N3-16","Mrs. Sato's warning","Speak to Mrs. Sato at Room 201.","",0,"work","Aki missed the alley figure","Aki saw the alley figure"),
        new("N3-17","Hasshaku-sama passes the office window","Remain in the office and let the lift arrive.","",0,"closeout","Before elevator movement","Before 1F arrival"),
        new("N3-18","Camera-only woman","Compare the live Camera App view with the corridor. Lower and raise the phone to see the position change."),
        new("N3-19","Vacant Room 502 notification","Patrol 5F near Room 503. Open Apartment Management → Maintenance and click the new Room 502 request."),
        new("N3-END","Complete Night 3 ending","Experience the office-window sequence, submit the report and walk home.","",0,"closeout")
    };

    int eventIndex,eventStage;
    float startingCorruption;
    string browserStatus;

    static readonly EventEntry[] FourthNight={
        new("N4-01","Heavy rain","Walk through the open street and under the sushi awning.","",0,"arrival"),
        new("N4-02","Lightning silhouette","Look into the existing side passage.","",0,"arrival"),
        new("N4-03","Puddle reflection","Frame the puddle in the Camera app and take a photograph.","",0,"arrival"),
        new("N4-04","Footsteps above the awning","Listen beneath Minato Sushi's awning.","",0,"arrival"),
        new("N4-05","Vending machine collapse","Approach the vending machine or inspect its damaged state.","",0,"arrival",
            "Before the collapse","Flicker and impact","Immediately after the collapse","Departure atmosphere"),
        new("N4-06","Electrical instability","Look around the utility panel and listen to the fluctuating power."),
        new("N4-07","Power failure and mirror","Take the lift or start farther into the outage.","Face the mirror",30,"work",
            "Before boarding","Ordinary lift movement","Just before power failure","Emergency lighting",
            "Abnormal reflection","Rule violation opportunity","Emergency recovery"),
        new("N4-08","Electrical cabinet impact","Approach the B1 distribution panel."),
        new("N4-09","Upward-facing footprints","Descend through the stairwell from the ground floor.","Return to the previous landing",30,"work",
            "Before entering the stairs","Before the footprints","Retreat opportunity","Continue-downward opportunity"),
        new("N4-10","Lights switching off","Walk through the residential corridor.","Stay in the light",18),
        new("N4-11","Po vocalization","Listen for the voice in the fifth-floor corridor.","Look down for six continuous seconds",18,"work",
            "Before the first vocalization","Before the look-down period","The figure passes nearby","Rule violation opportunity"),
        new("N4-12","Stairwell fire door","Watch or listen to the existing fire door, then reopen it."),
        new("N4-13","Security office leak","Inspect the pooled water at the office entrance."),
        new("N4-14","Yuri's final normal conversation","Press Q at Room 503 to speak to Yuri."),
        new("N4-15","Altered whiteboard","Read the physical whiteboard and compare it to the phone Regulations."),
        new("N4-16","2:13 AM maintenance call","Answer the office telephone or let it ring out."),
        new("N4-17","Infant crying and candle","Leave the corridor or interact to place a candle.","Leave the area",18),
        new("N4-18","Yuri's disappearance","Play through one of the paths into the blackout in 503.","",0,"work",
            "Final normal conversation","Altered whiteboard","Fraudulent call","Before touching the protection",
            "After removing the protection","Refusal setup","Before the disappearance","After the disappearance","Supervisor denial"),
        new("N4-P01","Changed supervisor message","Open the Supervisor conversation."),
        new("N4-P02","Yuri's disappearing message","Open Yuri's conversation and watch the message arrive and disappear."),
        new("N4-P03","Flashlight interference","Watch the beam flicker and recover."),
        new("N4-C01","Staircase Camera anomaly","View the landing through the phone camera and take a photograph."),
        new("N4-MAIN","Restore main power","Use the existing B1 Main Breaker."),
        new("N4-SUPPLY","Inspect the supply cabinet","Press E on the utility-room supply cabinet."),
        new("N4-402","Room 402 circuit maintenance","Collect the Room 402 key. Press E at the wired circuit box to inspect it, then E again to fix it."),
        new("N4-SATO","Mrs. Sato's warning","Press Q at Room 201 to speak to Mrs. Sato."),
        new("N4-CLEAN","Remove the protective materials","Physically remove the entrance charm, the window papers and the line of salt.","Leave them in place",18),
        new("N4-REFUSE","Refuse the cleaning request","Open Emergency cleaning in the phone Tasks list and select Report suspicious request."),
        new("N4-DENIAL","Supervisor denial and incident report","Listen to the supervisor, then open Incident report in the phone Tasks list."),
        new("N4-END","Complete Night 4 ending","Finish the follow-up, submit the report and walk home in the rain.")
    };

    void DrawEventBrowser(StoryDirector director)
    {
        var events=night switch{1=>FirstNight,2=>SecondNight,3=>ThirdNight,_=>FourthNight};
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
            if(GUILayout.Button("Play from Selected Encounter"))LoadEvent(entry);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Restart Encounter"))LoadEvent(entry);
                if(GUILayout.Button("Restore Encounter Setup"))LoadEvent(entry);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Stop Encounter"))LoadChapterPosition("work");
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
        EditorGUILayout.Space();
    }

    void LoadEvent(EventEntry entry)
    {
        var director=StoryDirector.EnsureRuntime();
        if(director!=null&&director.StartDevelopmentPreview(night,entry.id,eventStage,startingCorruption,entry.beat,continueStory:true))
        {
            browserStatus="Earlier work is prepared. Play the encounter, then continue the story normally. Your permanent save is unchanged.";
            EditorApplication.ExecuteMenuItem("Window/General/Game");
        }
        else browserStatus="The scene is still loading or the selected night content is unavailable.";
    }

    void LoadChapterPosition(string at)
    {
        var director=StoryDirector.EnsureRuntime();
        if(director!=null&&director.StartDevelopmentPreview(night,null,0,startingCorruption,at,continueStory:true))
            browserStatus=at=="arrival"?"Temporary chapter start loaded.":"Encounter cleared. Open work phase loaded.";
    }
}
