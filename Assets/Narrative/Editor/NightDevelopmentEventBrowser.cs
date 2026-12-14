using System;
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
        new("N1-DOORS","Knocking on an entire floor","Knock on each numbered door on 2F to test the fatal branch.","Never knock on every door on the same floor.",-1),
        new("N1-NAKAMURA","Nakamura returns home","Speak to Nakamura at reception. Residents do not sign in."),
        new("N1-ITO","Delivery visitor and register","Speak to Ito, sign him in at the desk, then document his departure."),
        new("N1-KEY","Return the stairwell key","Hang the existing key back on its hook.","",0,"returnkey"),
        new("N1-CALL","Silent desk call and callback","Answer the ringing desk telephone. After it disconnects, deliberately call back to test the fatal branch.","Do not call back",-1,"telephone"),
        new("N1-LIFT","Uncalled empty elevator","Stay naturally near the office. The lift makes a real trip and opens empty.",
            "Stay outside until the doors close",-1,"returnkey","Standing near the office","Waiting at the office window"),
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
        new("N2-06","Yuri, the elevator and Room 502","Share the elevator with Yuri, or meet her at 503.","Keep the phone down if she asks for the time.",25,"work",
            "Yuri arrives from outside","Inside the lift for the conversation","The time question"),
        new("N2-YURI","Yuri at Room 503","Knock on her door and let her return inside after the conversation."),
        new("N2-07","Initial washing machine impact","Inspect the washer through the open Room 306 doorway."),
        new("N2-08","Unplugged washer restart","Leave the doorway after unplugging the washer.","Leave the washer door closed",60,"work",
            "Normal maintenance","After unplugging","Before the restart"),
        new("N2-09","Following footsteps","Walk forward through the 4F corridor.","Stopping too long adds 25 Corruption. Deliberately turning around is fatal.",-1),
        new("N2-BACKWARD","Backward stair travel","Go up or down the first staircase flight. Walk backward after the warning.","Deliberate continued forward travel can be fatal.",-1),
        new("N2-KNOCKS","Four knocks at the office","Wait through the four knocks and choose whether to answer.","Do not acknowledge four knocks.",25),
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
        new("N3-02","First Hasshaku-sama sighting","Approach the alley junction and look naturally toward it.","Keep your distance. Following her close into the side passage is fatal.",-1,"arrival","Before the junction","Observation position"),
        new("N3-03","Empty side passage","Approach the now-empty junction.","",0,"arrival"),
        new("N3-04","Vending machine electrical burst","Pass the existing vending machine.","",0,"arrival"),
        new("N3-05","Yuri and her mother's voice","Speak with Yuri in the shared lift or knock at Room 503.","",0,"work","Before Yuri boards","Conversation at Room 503"),
        new("N3-06","Infant crying","Follow up at 404 or start at the corridor approach.","Leave the area without approaching the cry",60,"work","Knock at Room 404","Before the cry"),
        new("N3-07","Residential door impact","Walk toward the closed residential door on 3F."),
        new("N3-08","The passenger asking for time","Open the phone at the time question. Lower and reopen it to test the frozen 02:13 display.","Avoid raising the phone after the time question",60,"work","Before boarding","Inside the cabin before the question","Ready for the phone violation"),
        new("N3-09","Banging elevator","Wait at the 1F landing for the existing elevator to arrive.","Remain outside the cabin",-1),
        new("N3-10","Mailbox impact","Walk past the lobby mailboxes."),
        new("N3-11","CCTV signal burst","Interact with a physical CRT monitor."),
        new("N3-12","Woman in white on CCTV","Interact with a physical CRT monitor. E switches channels; Z zooms the affected view.","Switch away promptly. Avoid zooming or returning",60),
        new("N3-13","Impossible office camera","Interact with a physical CRT monitor.","E switches off the affected feed",60),
        new("N3-14","Aki's visitor register and false maintenance record","Inspect the physical register, then report the discrepancy.","Leave Aki's departure field blank",60),
        new("N3-15","Former guard's belongings","Pack and pick up the box at the desk. Borrow the 602 key and place the box inside the storage room.","",0,"work","Pack at the security desk","Enter Room 602 carrying the packed box"),
        new("N3-16","Mrs. Sato's warning","Speak to Mrs. Sato at Room 201.","",0,"work","Aki missed the alley figure","Aki saw the alley figure"),
        new("N3-17","Hasshaku-sama passes the office window","Stay inside to watch her pass, or step into the lobby to test the chase.","Stay inside the security office.",0,"closeout","Before elevator movement","Before 1F arrival"),
        new("N3-18","Camera-only woman","Compare the live Camera App view with the corridor. Lower and raise the phone to see the position change."),
        new("N3-19","Vacant Room 502 notification","Patrol 5F near Room 503. Open Apartment Management → Maintenance and click the new Room 502 request."),
        new("N3-502-VOICE","Voice behind vacant Room 502","Listen outside the sealed room. Leave or answer to test the fatal branch.","Do not respond.",-1),
        new("N3-END","Complete Night 3 ending","Experience the office-window sequence, submit the report and walk home.","",0,"closeout")
    };

    int eventIndex,eventStage,chapterBeatIndex;
    float startingCorruption;
    string browserStatus,eventSearch="";
    bool chapterStages,showAssignments,continueAfterEncounter=true;

    static readonly EventEntry[] FifthNight={
        new("N5-BASEMENT","Optional basement pursuit","The basement inspection on the board is false. Retreat to the stairs or elevator.","Avoid the figure",-1,"work","Before the first footsteps","As the pursuit begins"),
        new("N5-LIFT","Sequential elevator stops","Use the real cabin buttons to stop at each floor starting from 1F."),
        new("N5-MIRROR","Passenger only in the mirror","Watch the cabin mirror during the fourth-floor stop."),
        new("N5-B2","Below the basement","Remain in the cabin without choosing another floor."),
        new("N5-ROTATION","Between-floor stoppage","Select a residential floor to begin the trip.","Press Floor 3 and make three full turns.",-1),
        new("N5-GUARD","Unscheduled guard on 6F","Keep your distance from the other guard.","Do not approach",-1),
        new("N5-STAIRS","The repeating landing","Turn back to the last recognizable landing."),
        new("N5-NUMBER","Two doors numbered 503","Compare the physical plates in the fifth-floor corridor."),
        new("N5-000","Room 000 and phone camera","Inspect the wall near Room 503 or start with the physical door.","Opening the door is safe. Entering the doorway is fatal.",-1,"work","Camera-only doorway","Physical doorway"),
        new("N5-RESIDENTS","Residents app and Room 000 listing","Check the impossible occupant names in the phone's Residents app."),
        new("N5-ITO","Ito's final delivery","Use reception and the visitor register. Ito returns to the desk after his delivery.",
            "",0,"work","Delivery arrives","Farewell after delivery"),
        new("N5-404","Room 404 damage photograph","Photograph the ceiling in Room 404."),
        new("N5-502","Room 502 investigation","Open Room 502, check the belongings inside, then step back into the hallway."),
        new("N5-306","Unplugged washer","Photograph the running drum before it opens."),
        new("N5-WELFARE","Check on Yuri","Listen at Room 503 or knock. Her gate stays closed."),
        new("N5-SATO","Mrs. Sato's explanation","Knock at Room 201."),
        new("N5-PROTECTION","Protect the security office","Place the salt by the security office entrance.")
    };
    static readonly EventEntry[] SixthNight={
        new("N6-PATROL","Inspect the upper corridor","Face Room 503's gate on 5F and press E to inspect. Return to the office afterward."),
        new("N6-NAKAMURA-ATTACK","Nakamura crosses her path","Preview the attack and feeding sequence from the sixth-floor corridor."),
        new("N6-ENTRY","Six-turn elevator entry","Step into the cabin or start inside it. Turn before selecting a destination."),
        new("N6-MIRROR","Mirror rule during a stoppage","Start the elevator trip and face the mirror when it stops.",
            "Face the mirror during the stoppage.",-1),
        new("N6-ROAM","Corridor patrol and pursuit","Watch the figure roam. Move into or out of its sightline.","",0,"work","Roaming","The figure notices movement","The figure is chasing Aki"),
        new("N6-ITO-FALSE","False Ito","Watch the delivery worker enter through the lobby and take the lift. Meet him on the 4F landing.","",0,"work",
            "Lobby arrival and full encounter","Lit neck review","Head snap and slight side tilt","Fast approach","Nonfatal face impact and blackout"),
        new("N6-NAKAMURA","Nakamura leaves Room 601","Follow his exit from Room 601 to the reception farewell and the lobby doors.",
            "",0,"work","Leaves Room 601","Farewell at reception"),
        new("N6-404","Room 404 ceiling encounter","Follow the scraping overhead. The phone camera can pick up the movement sooner."),
        new("N6-CEILING","Ceiling crossing preview","Look up from the validated corridor as the figure crosses and drops."),
        new("N6-WALL","Wall straddle preview","Watch the figure cross the existing wall traversal route."),
        new("N6-CAMERA-CRAWL","Camera-only ceiling crawl","Raise the phone and open Camera to see the movement above the corridor."),
        new("N6-SEARCH","Search after losing sight","Break sight and wait while the figure searches."),
        new("N6-HIDE","Wait behind a doorway","Use the landing or move around the corridor corner while the figure investigates."),
        new("N6-STAIRS","Heavy steps on the 4F–5F stair flights","Watch the figure traverse the original stairwell."),
        new("N6-STEPS","Footsteps behind Aki","Keep walking through the corridor without turning around."),
        new("N6-BANGING","Banging from the arriving cabin","Wait on the landing while the sounds die away."),
        new("N6-PHONE","Call from Aki's number","Open the phone to inspect the call, then disconnect."),
        new("N6-CAMERA","View from behind Aki","Open Camera. You can photograph the fixed frame while the figure moves."),
        new("N6-KNOCKS","Three knocks at the office","Listen from inside the protected office."),
        new("N6-KEY","Key marked 000","Find the key on the corridor floor. Leave it where it is.","Do not pick it up",-1),
        new("N6-BOX","The former guard's belongings","Read the packed box in Room 602."),
        new("N6-HIDE-602","Yuri's voice outside Room 602","Stay behind the closed storage-room door and let the footsteps pass."),
        new("N6-DOUBLE","Another Aki in the corridor","Look past the lift landing after lowering the phone."),
        new("N6-RADIO","The radio keeps talking","Remain facing the same way after the radio falls silent."),
        new("N6-PO","Vocalization after the reveal","Stop and look at the floor for six seconds."),
        new("N6-INFANT","Crying behind Room 402","Leave the affected corridor. The instruction to enter is false."),
        new("N6-CCTV","Another Aki in the camera feed","Use the CRT with the unfamiliar figure to switch the feed off."),
        new("N6-CCTV-WALK","Hasshaku-sama approaches on live CCTV","Watch the existing 1F camera feeds from inside the office."),
        new("N6-FACE","The face at the office window","Watch the corridor from the protected security office."),
        new("N6-WAITING","The figure outside the lift","Look out from the cabin as the doors open on 4F.")
    };
    static readonly EventEntry[] SeventhNight={
        new("N7-LANDING","Check the 3F stair landing","Walk onto the landing, then listen for the roaming figure."),
        new("N7-CCTV","Phone surveillance and the second Aki","Open Security on the phone and switch between the existing feeds."),
        new("N7-SATO","Final welfare check at Room 201","Knock and wait for Mrs. Sato to open the door."),
        new("N7-601","Voice behind vacant Room 601","Listen by the closed door and inspect it with Camera."),
        new("N7-YURI","Yuri's final messages","Wait for both messages, then open WhatsApp."),
        new("N7-SATO-VOICE","A voice calling from upstairs","Listen for Mrs. Sato's voice during escape."),
        new("N7-FAILURE","Office protection failure","Watch the threshold while the water breaks the line.","",0,"emergency"),
        new("N7-ESCAPE","Final hunt · 602, descent and outdoor escape","Retrieve the key from the box in 602, descend, use the entrance release and follow the alley to the street.","The office is no longer protected.",-1,"emergency","Before the protection breaks","Office breach","Room 602 key","6F lift descent","3F stair continuation","Entrance release and outdoor pursuit"),
        new("N7-END","Payment, replacement, and final call","Watch the handover from the alley side.","",0,"home",
            "Bank payment arrives","Replacement approaches","Call from Aki's number")
    };
    static readonly string[] ThreatModes={"Roaming","Suspicious","Investigating","Searching","Chasing","Returning"};
    int threatMode;
    float threatRange=8,threatSpeed=1;

    static readonly EventEntry[] FourthNight={
        new("N4-01","Heavy rain","Walk through the open street and under the sushi awning.","",0,"arrival"),
        new("N4-02","Lightning silhouette","Look into the existing side passage.","",0,"arrival"),
        new("N4-03","Puddle reflection","Frame the puddle in the Camera app and take a photograph.","",0,"arrival"),
        new("N4-04","Footsteps above the awning","Listen beneath Minato Sushi's awning.","",0,"arrival"),
        new("N4-05","Vending machine collapse","Approach the vending machine or inspect its damaged state.","",0,"arrival",
            "Before the collapse","Flicker and impact","Immediately after the collapse","Departure atmosphere"),
        new("N4-06","Electrical instability","Look around the utility panel and listen to the fluctuating power."),
        new("N4-404","Room 404 overhead movement","Listen to the ceiling near Room 404 and try the phone Camera."),
        new("N4-07","Power failure and three turns","Take the lift or start farther into the outage.","Press Floor 3, then turn three times. The accessibility setting replaces turns with a steady view.",-1,"work",
            "Before boarding","Ordinary lift movement","Just before power failure","Emergency lighting",
            "Abnormal reflection","Rule violation opportunity","Emergency recovery"),
        new("N4-08","Electrical cabinet impact","Approach the B1 distribution panel."),
        new("N4-09","Upward-facing footprints","Descend through the stairwell from the ground floor.","Return to the previous landing",-1,"work",
            "Before entering the stairs","Before the footprints","Retreat opportunity","Continue-downward opportunity"),
        new("N4-10","Lights switching off","Walk through the residential corridor.","Stay out of the darkness after the lights go out",-1),
        new("N4-11","Po vocalization","Listen for the voice in the residential corridor.","Stand still and look toward the floor for six continuous seconds",-1,"work",
            "Before the first vocalization","Before the look-down period","The figure passes nearby","Rule violation opportunity"),
        new("N4-12","Stairwell fire door","Watch or listen to the existing fire door, then reopen it."),
        new("N4-13","Security office leak","Inspect the pooled water at the office entrance."),
        new("N4-14","Yuri's final normal conversation","Press Q at Room 503 to speak to Yuri."),
        new("N4-15","Altered whiteboard","Read the physical whiteboard and compare it to the phone Regulations."),
        new("N4-16","2:13 AM maintenance call","Answer the office telephone or let it ring out."),
        new("N4-17","Infant crying and false instruction","Leave the corridor or deliberately enter 402 and stay.","Leave the area. The altered board is fraudulent.",60),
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
        new("N4-CLEAN","Remove the protective materials","Physically remove the entrance charm, the window papers and the line of salt.","Leave them in place",60),
        new("N4-REFUSE","Refuse the cleaning request","Open Emergency cleaning in the phone Tasks list and select Report suspicious request."),
        new("N4-DENIAL","Supervisor denial and incident report","Listen to the supervisor, then open Incident report in the phone Tasks list."),
        new("N4-END","Complete Night 4 ending","Finish the follow-up, submit the report and walk home in the rain.")
    };

    static EventEntry[] GetChapterEvents(int night)
    {
        var chapterEvents=night switch{1=>FirstNight,2=>SecondNight,3=>ThirdNight,4=>FourthNight,5=>FifthNight,6=>SixthNight,_=>SeventhNight};
        var opening=new EventEntry("CONTRACT-OPEN",night switch{
            1=>"Employment agreement",5=>"The rent deadline and Yuri's message",6=>"Aki's last two shifts",_=>"Nightly opening"},
            "Play the opening. The phone keeps the landlord and supervisor messages.",beat:"arrival");
        var transitions=night<7?new[]{opening,new EventEntry("CONTRACT-END","Nightly closing", "Play the closeout and contract update.",
            "",0,"home",night switch {
                4=>new[]{"Default","Removed the protection","Refused the request"},
                5=>new[]{"Ignored the basement instructions","Escaped the basement pursuit"},
                _=>new[]{"End of shift"}})}:new[]{opening};
        if(night is 1 or 3 or 5 or 7)transitions=transitions.Append(new EventEntry("CONTRACT-LANDLORD","Landlord messages",
            "Open the real phone conversation with the landlord.",beat:"arrival")).ToArray();
        var lateAlley=night<5?System.Array.Empty<EventEntry>():new[]{new EventEntry("late.alley.cue",night switch{
            5=>"Footsteps in the side passage",6=>"Aki's voice in the Alley",_=>"Sequential streetlight failure"},
            "Approach the existing street fixtures.",beat:"arrival"),
            new EventEntry("late.alley.cat","Cat near the apartment entrance","Walk toward the entrance and watch the cat's behavior for this night.",beat:"arrival")};
        if(night==5)lateAlley=lateAlley.Append(new EventEntry("late.alley.vending","Collapsed vending machine echo",
            "Walk toward the damaged machine and listen as you pass.",beat:"arrival")).ToArray();
        var photography=new EventEntry("PHOTO-EVIDENCE","Maintenance photography",
            "Take a photo with the existing Camera app. Open Photos to check the evidence label.",
            "",0,"work",night==2?
                new[]{"Frame the washer","Aim away from the evidence","Frame the salt and paper","Frame the Room 201 latch"}:
                new[]{"Frame the first assignment","Aim away from the evidence","Frame the second assignment"});
        var daily=new[]{new EventEntry("DESK-CHECK","Security desk and chair", "Use Aki's chair, the register, reception receiver, radio or CCTV.",
            "",0,"work","Start standing","Start seated","Visitor register","Radio and CCTV"),
            new EventEntry("SHIFT-REPORT","Submit the shift report", "Use the existing shift report and continue out of the building.",beat:"report")};
        if(night is >=1 and <=4)daily=daily.Append(new EventEntry("WORK-PATROL","Patrol the residential floors",
            "Walk between the marked corridor areas. Use the stairs or the lift where available.")).ToArray();
        if(night is 2 or 3 or 4 or 5)daily=daily.Append(new EventEntry("DESK-NAKAMURA","Nakamura returns home","Meet the resident at reception and follow his route.")).ToArray();
        if(night is 2 or 4)daily=daily.Append(new EventEntry("DESK-ITO","Ito's delivery and visitor register","Answer reception. Sign Ito in, then use the register for departure.")).ToArray();
        return transitions.Concat(lateAlley).Concat(chapterEvents).Concat(daily).Append(photography).Concat(MicroHorror.Cues.Where(cue=>cue.night==night)
            .Select(cue=>new EventEntry(cue.id,cue.title,"Preview the short environmental scare in its authored area.",
                beat:cue.site==MicroHorror.Site.Alley?"arrival":"work"))).ToArray();
    }

    void DrawEventBrowser(StoryDirector director)
    {
        chapterStages=EditorGUILayout.Foldout(chapterStages,"Jump to an authored chapter stage",true);
        if(chapterStages&&Resources.Load<NightDefinition>("Narrative/Night "+night) is { } chapter)
        {
            var beats=chapter.beats;
            chapterBeatIndex=EditorGUILayout.Popup("Chapter stage",Mathf.Clamp(chapterBeatIndex,0,beats.Length-1),
                beats.Select(beat=>string.IsNullOrEmpty(beat.title)?beat.id:beat.id+" · "+beat.title).ToArray());
            using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
                if(GUILayout.Button("Play from chapter stage"))LoadChapterPosition(beats[chapterBeatIndex].id);
        }
        string search=EditorGUILayout.TextField("Search encounters",eventSearch);
        if(search!=eventSearch){eventSearch=search;eventIndex=eventStage=0;}
        var events=GetChapterEvents(night).Where(entry=>entry.label.Contains(search,StringComparison.OrdinalIgnoreCase)||
            entry.id.Contains(search,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(events.Length==0)
        {
            EditorGUILayout.HelpBox("No encounters match the search.",MessageType.Info);
            DrawRuntimeStatus(director);
            return;
        }
        eventIndex=Mathf.Clamp(eventIndex,0,events.Length-1);
        int selected=EditorGUILayout.Popup("Encounter",eventIndex,events.Select(e=>e.id+" · "+e.label).ToArray());
        if(selected!=eventIndex){eventIndex=selected;eventStage=0;}
        var entry=events[eventIndex];
        if(entry.stages.Length>1)eventStage=EditorGUILayout.Popup("Starting stage",Mathf.Clamp(eventStage,0,entry.stages.Length-1),entry.stages);
        else eventStage=0;
        startingCorruption=EditorGUILayout.Slider("Starting Corruption",startingCorruption,0,99);
        continueAfterEncounter=EditorGUILayout.Toggle("Continue chapter after encounter",continueAfterEncounter);
        EditorGUILayout.LabelField("Scene",entry.location);
        EditorGUILayout.LabelField("Prerequisites",entry.requirements,EditorStyles.wordWrappedLabel);
        if(!string.IsNullOrEmpty(entry.rule))EditorGUILayout.LabelField("Rule",entry.rule,EditorStyles.wordWrappedLabel);
        if(entry.penalty!=0)EditorGUILayout.LabelField("Violation penalty",entry.penalty<0?"Fatal":entry.penalty+" Corruption");
        using(new EditorGUI.DisabledScope(Application.isPlaying&&GameTransitions.Busy))
        {
            if(GUILayout.Button("Play / restart encounter"))
                StartPreview(night,entry.id,eventStage,entry.beat,startingCorruption,continueAfterEncounter);
        }
        DrawRuntimeStatus(director);
        if(!string.IsNullOrEmpty(browserStatus))EditorGUILayout.HelpBox(browserStatus,MessageType.Info);
    }

    void DrawRuntimeStatus(StoryDirector director)
    {
        if(director?.state!=null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Playing",director.IsDevelopmentPreview?
                "Night "+director.state.night+" · "+(director.DevelopmentEvent??"Chapter start or open work"):
                "Ordinary game · Night "+director.state.night);
            EditorGUILayout.LabelField("Story beat",director.CurrentId);
            EditorGUILayout.LabelField("Completed assignments",director.FinishedWorkCount.ToString());
            EditorGUILayout.LabelField("Stage",director.DevelopmentStage);
            EditorGUILayout.LabelField("Current rule",director.DevelopmentRule??"None active");
            float amount=EditorGUILayout.Slider("Corruption (development)",director.state.corruption,0,100);
            if(director.IsDevelopmentPreview&&!Mathf.Approximately(amount,director.state.corruption))director.SetDevelopmentCorruption(amount);
            EditorGUILayout.LabelField("Violation detected",director.DevelopmentViolation?"Yes":"No");
            EditorGUILayout.LabelField("Completed",director.DevelopmentComplete?"Yes":"No");
            if(director.IsDevelopmentPreview&&director.DevelopmentThreatMode is { } mode&&mode!="None")
            {
                EditorGUILayout.LabelField("Threat state",mode);
                threatMode=EditorGUILayout.Popup("Override state",threatMode,ThreatModes);
                threatRange=EditorGUILayout.Slider("Detection distance",threatRange,2,14);
                threatSpeed=EditorGUILayout.Slider("Movement multiplier",threatSpeed,.5f,1.5f);
                if(GUILayout.Button("Apply threat settings"))director.SetDevelopmentThreat(ThreatModes[threatMode],threatRange,threatSpeed);
            }
            showAssignments=EditorGUILayout.Foldout(showAssignments,"Live assignments",true);
            if(showAssignments&&director.definition?.management?.assignments is { } assignments)
                foreach(var task in assignments)
                {
                    var status=director.state.tasks.FirstOrDefault(item=>item.id==task.id);
                    string value=string.IsNullOrEmpty(task.revealSignal)||director.Has(task.revealSignal)?
                        status?.value??task.status.ToString():"Not revealed";
                    EditorGUILayout.LabelField(task.title,value);
                }
        }
    }

    void LoadChapterPosition(string at)=>StartPreview(night,null,0,at,startingCorruption);
}
