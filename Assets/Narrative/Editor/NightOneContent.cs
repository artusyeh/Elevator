using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEditor;

public static partial class ApartmentBuilder
{
    const string StoryResources="Assets/Narrative/Resources/Narrative/";
    static T StoryAsset<T>(string path) where T:ScriptableObject {var asset=AssetDatabase.LoadAssetAtPath<T>(path);if(asset==null){asset=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(asset,path);}return asset;}
    static AudioClip StoryAudio(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Narrative/Audio/"+name+".wav")??AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Narrative/Audio/"+name+".mp3");
    static StoryCondition Condition(StoryEventKind kind,string target,string value="",bool current=false)=>new StoryCondition{kind=kind,target=target,value=value,checkCurrentStateOnEnter=current};
    static NarrativeAction Action(NarrativeActionKind kind,string target="",string text="",float number=0,bool value=false,string audio=null,string completion=null)=>new NarrativeAction{kind=kind,target=target,text=text,number=number,value=value,audio=audio==null?null:StoryAudio(audio),completionId=completion};
    static NarrativeAction Circuit(string id,bool on){var path=AssetDatabase.FindAssets("t:PowerCircuit").Select(AssetDatabase.GUIDToAssetPath).First(p=>AssetDatabase.LoadAssetAtPath<PowerCircuit>(p).id==id);return new NarrativeAction{kind=NarrativeActionKind.SetCircuit,circuit=AssetDatabase.LoadAssetAtPath<PowerCircuit>(path),value=on};}
    static NarrativeBeat Beat(string id,string objective,string guidance,StoryCondition[] conditions,NarrativeAction[] enter=null,NarrativeAction[] exit=null,string message=null)=>new NarrativeBeat{id=id,title=objective,objective=objective,guidance=guidance,conditions=conditions,enter=enter??new NarrativeAction[0],exit=exit??new NarrativeAction[0],supervisorMessage=message};
    static NarrativeSequence.Cue Cue(NarrativeAction[] actions,StoryCondition wait=null,float delay=0)=>new NarrativeSequence.Cue{actions=actions,completion=wait,waitForCompletion=wait!=null,delay=delay,timeout=75};
    const string DaytimeHandover = "I left you a list on the board by the mailboxes. One of the cameras cut out this afternoon. A couple of things upstairs need looking at too.";
    const string HandoverNotice = "Four checks tonight. Your list is under Tasks. The notes from the day crew are under Maintenance.";
    const string AppCheck = "You've got the Apartment Management app on your phone, right? That's where you clock in.";
    const string OfficeKeyMessage = "I left the security office key in the utility room on the first floor.";
    const string SignInMessage = "Once you're in the office, open Apartment Management and tap Start shift.";
    const string ReceptionHandover = "One more thing. If the bell rings, use the intercom just to the right of the office door. Look for the blinking light. Ask which room they're here for and sign them in at the desk. Residents can go straight up.";

    static PhoneManagementData.Request[] NightOneDaytimeRequests() => new[] {
        DayReport("N1-CCTV", "16:40", "Intermittent camera feed", "Security office / 1F utility room", "One feed went out twice this afternoon. Check it after you sign in. If it goes again, switch CCTV CAMERAS off and back on."),
        DayReport("N1-203", "15:20", "Room 203 door found open", "Room 203 • 2F", "Resident says they locked up before going out. The day crew worked on several locks. Check that 203 latches and locks on rounds."),
        DayReport("N1-LIGHT-2", "17:10", "Intermittent corridor lights", "2F corridor", "Two residents said the lights sometimes cut out. Check the fixture halfway down the hall after dark. It's easier to see then."),
        DayReport("N1-LIGHT", "16:55", "Buzzing corridor tube", "4F corridor", "A resident called about a light buzzing halfway down the hall. See if it flickers too. Leave a note for maintenance."),
        DayReport("N1-SPILL", "14:35", "Detergent near the laundry room", "Outside Room 306 • 3F", "Someone spilled detergent by 306. We wiped up what we could and left a bucket in the office. Cleaners can mop it in the morning.","Housekeeping"),
        DayReport("N1-MAIL", "13:10", "Parcel left by the lifts", "Lobby", "A resident found a parcel by the lift. It's behind the desk now. Yuri in 503 has been told.","Closed")
    };

    static PhoneManagementData.Request DayReport(string reference,string time,string title,string location,string description,string status="Reported") =>
        new PhoneManagementData.Request { reference=reference,time=time,title=title,location=location,description=description,status=status,postedAtHandover=true };

    static PhoneManagementData.Assignment Job(string id,string title,string location,string description,
        string report,string source,WorkRequirement[] requirements,NarrativeAction[] result,bool reported=false) =>
        new PhoneManagementData.Assignment
        {
            id=id,title=title,location=location,description=description,reportReference=report,reportSource=source,
            requiredForCloseout=true,status=PhoneManagementData.TaskStatus.Pending,requirements=requirements,onCompletion=result,
            completionStatus=reported?PhoneManagementData.TaskStatus.Reported:PhoneManagementData.TaskStatus.Completed
        };

    static WorkRequirement CheckWork(string id,StoryCondition interaction,string requiredSignal=null) =>
        new WorkRequirement { id=id,interaction=interaction,requiredSignals=requiredSignal==null?Array.Empty<string>():new[]{requiredSignal} };

    static void AuthorWorkEncounters(NightDefinition night)
    {
        night.workBeatId="work";
        night.workEncounters=new[]
        {
            new WorkEncounter
            {
                id="cctv-interference",trigger=Condition(StoryEventKind.CctvViewed,"security.monitors"),
                priority=10,requiredForCloseout=true,delay=1.75f,startArea="office.zone",
                poweredCircuits=new[]{Circuit("CCTV Cameras",true).circuit,Circuit("CCTV Monitors",true).circuit},
                cues=new[]{Cue(new[]{
                    Action(NarrativeActionKind.CameraFault,"camera.fault",value:true),
                    Action(NarrativeActionKind.SetFlag,"work.cctv.fault",value:true),
                    Action(NarrativeActionKind.MaintenanceStatus,"N1-CCTV","Reproduced"),
                    Action(NarrativeActionKind.CctvChannel,"lift.monitor",number:3),
                    Action(NarrativeActionKind.Dialogue,"cctv.fault")})}
            },
            new WorkEncounter
            {
                id="fourth-floor-slam",trigger=Condition(StoryEventKind.AreaEntered,"floor.4.leave"),
                priority=20,requiredForCloseout=true,prerequisiteTasks=new[]{"light.4"},
                cues=new[]{
                    Cue(new[]{Action(NarrativeActionKind.Sound,"door.slam",number:1f,audio:"Sudden Door Bang",completion:"door.slam.done")},
                        Condition(StoryEventKind.AudioCompleted,"door.slam.done")),
                    Cue(new[]{Action(NarrativeActionKind.Dialogue,"slam.reaction",completion:"work.slam.reaction")},
                        Condition(StoryEventKind.DialogueCompleted,"work.slam.reaction"))}
            }
        };
    }
    public static string AuthorNightOne()
    {
        System.IO.Directory.CreateDirectory(StoryResources);System.IO.Directory.CreateDirectory("Assets/Narrative/Documents");AssetDatabase.Refresh();
        var call=StoryAsset<NarrativeSequence>(StoryResources+"Silent Call.asset");call.sequenceId="silent-call";
        var data=StoryAsset<PhoneManagementData>(StoryResources+"Night 1 Work.asset");
        data.assignments=new[]{
            new PhoneManagementData.Assignment{id="handover",title="Shift handover",location="Lobby and security office",description="Read the whiteboard, sign in, then read Regulations. If you're taking the stairs, the key's on the board in the office."},
            Job("cctv","Check the CCTV feed","Security office / 1F utility room",
                "Check a monitor at the desk. If the picture cuts out, go to the utility room and switch CCTV CAMERAS off, then back on.",
                "N1-CCTV","Day desk staff",
                new[]{CheckWork("view",Condition(StoryEventKind.CctvViewed,"security.monitors")),
                    CheckWork("switch-off",Condition(StoryEventKind.CircuitChanged,"CCTV Cameras","off"),"work.cctv.fault"),
                    CheckWork("switch-on",Condition(StoryEventKind.CircuitChanged,"CCTV Cameras","on"),"work.cctv.fault")},
                new[]{Action(NarrativeActionKind.CameraFault,"camera.fault",value:false),
                    Action(NarrativeActionKind.MaintenanceStatus,"N1-CCTV","Resolved"),
                    Action(NarrativeActionKind.Record,"CCTV service","Reset camera power. Picture came back."),
                    Action(NarrativeActionKind.Dialogue,"cctv.fixed")}),
            Job("door.203","Check Room 203's latch","Room 203 • 2F",
                "The resident came home and found the door open. Check the lock and latch on 203.",
                "N1-203","Room 203 resident, via management",
                new[]{CheckWork("inspect",Condition(StoryEventKind.Signal,"inspect.door.203"))},
                new[]{Action(NarrativeActionKind.MaintenanceStatus,"N1-203","Checked"),
                    Action(NarrativeActionKind.Record,"Room 203 lock","Door latched and locked normally.")}),
            Job("light.2","Check the second-floor lights","2F corridor",
                "Residents saw the lights flicker. Check the fixture halfway down the hall.",
                "N1-LIGHT-2","Second-floor residents, via management",
                new[]{CheckWork("inspect",Condition(StoryEventKind.Signal,"inspect.light.2"))},
                new[]{Action(NarrativeActionKind.MaintenanceStatus,"N1-LIGHT-2","Checked"),
                    Action(NarrativeActionKind.Record,"2F lighting inspection","Both tubes stayed on while I checked.")}),
            Job("light.4","Check the buzzing light on 4F","4F corridor",
                "Check the light halfway down the hall on 4F. Maintenance wants to know if it flickers as well as buzzes.",
                "N1-LIGHT","Fourth-floor resident, via management",
                new[]{CheckWork("inspect",Condition(StoryEventKind.Signal,"inspect.light.4"),"light.fault.approached")},
                new[]{Action(NarrativeActionKind.MaintenanceStatus,"N1-LIGHT","Inspected"),
                    Action(NarrativeActionKind.Record,"4F lighting inspection","Tube buzzes and flickers. Left it for maintenance.")},reported:true),
            Job("n1.patrol","Patrol the residential floors","2F and 4F corridors",
                "Walk through both main corridor areas on each floor, between the lift and the far end.",
                "","Night rounds",new[]{2,4}.Select(floor=>
                    CheckWork("n1.patrol."+floor,Condition(StoryEventKind.Signal,"n1.patrol."+floor))).ToArray(),
                Array.Empty<NarrativeAction>()),
            new PhoneManagementData.Assignment{id="entrance",time="05:45",title="Shift closeout",location="Security office",description="Put back any keys you borrowed and send in your report before you leave."}};
        data.assignments.First(task=>task.id=="n1.patrol").checksInAnyOrder=true;
        data.requests=NightOneDaytimeRequests();data.records=new PhoneManagementData.Record[0];
        var night=StoryAsset<NightDefinition>(StoryResources+"Night 1.asset");night.nightNumber=1;night.title="The New Hire";night.protagonist="Aki";night.date=NightDefinition.CampaignStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);night.startSeconds=21*3600+50*60;night.management=data;
        night.environment=AssetDatabase.LoadAssetAtPath<DailyEnvironmentProfile>(StoryResources+"Night 1 Environment.asset");
        AuthorWorkEncounters(night);
        night.unattendedOfficeLift=true;
        night.managementNotice=HandoverNotice;
        night.openingLines=new[]{"Two months behind on rent. Monday's my last chance.",
            "Seven nights. ¥350,000 if I finish. If I leave early, I get nothing.","There has to be a catch.","Whatever. It's just a security job."};
        string HistoryStamp(int dayOffset, int hour, int minute) => night.CalendarDate
            .AddDays(dayOffset).AddHours(hour).AddMinutes(minute).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        night.history=new[]{
            new PhoneStoryMessage{id="rent.history.october",contact="Landlord",time=HistoryStamp(-9,9,12),body="I still haven't received October's rent. Can you bring part of it this weekend?",read=true},
            new PhoneStoryMessage{id="rent.history.request",contact="Landlord",time=HistoryStamp(-9,10,3),body="I don't have enough yet. Could I have another week?",outgoing=true,read=true},
            new PhoneStoryMessage{id="rent.history.extension",contact="Landlord",time=HistoryStamp(-9,12,36),body="All right. The 11th, then. Please let me know before that if you can't pay.",read=true},
            new PhoneStoryMessage{id="rent.1",contact="Landlord",time=HistoryStamp(-2,18,11),body="You're two months behind on rent, Aki. When can you pay?",read=true},
            new PhoneStoryMessage{id="rent.2",contact="Landlord",time=HistoryStamp(-2,18,16),body="Sorry. I'm still waiting to hear back about work.",outgoing=true,read=true},
            new PhoneStoryMessage{id="rent.3",contact="Landlord",time=HistoryStamp(0,17,46),body="Monday the 20th is the final deadline for the overdue rent.",read=true},
            new PhoneStoryMessage{id="rent.4",contact="Landlord",time=HistoryStamp(0,17,49),body="I got a job. First shift tonight. I can pay after the last shift.",outgoing=true,read=true},
            new PhoneStoryMessage{id="recruitment.offer",contact="Supervisor",time=HistoryStamp(-1,16,47),body="The night security job at Aoba is still open. Can you start tomorrow at ten?",read=true},
            new PhoneStoryMessage{id="recruitment.aki",contact="Supervisor",time=HistoryStamp(-1,16,55),body="Yes. Is the pay the same as in the listing?",outgoing=true,read=true},
            new PhoneStoryMessage{id="recruitment.terms",contact="Supervisor",time=HistoryStamp(-1,17,9),body="Yes. Seven nights, ¥350,000 at the end. We can't pay for part of the contract if you leave early.",read=true}};
        night.approachMessages=new[]{new PhoneStoryMessage{id="approach.office",contact="Supervisor",body=DaytimeHandover},new PhoneStoryMessage{id="approach.guard",contact="Supervisor",body="The last guard hasn't been in for a few days. He won't pick up. I figured he'd quit."},new PhoneStoryMessage{id="approach.belongings",contact="Supervisor",body="His jacket's still in the office. Leave it there for now. I'll call him again tomorrow."}};
        var beats=new List<NarrativeBeat>();
        beats.Add(Beat("arrival","Get to Aoba Apartments","Follow the alley to the apartment entrance. Press Tab to check the supervisor's message.",new[]{Condition(StoryEventKind.AreaEntered,"Apartment")},new[]{Action(NarrativeActionKind.LightingMood,value:false),Action(NarrativeActionKind.Message,"Supervisor","Hi Aki, it's the building supervisor. Aoba Apartments is right at the end of the lane. The full contract is ¥350,000 after the seventh shift.",completion:"intro.supervisor"),Action(NarrativeActionKind.Message,"Supervisor",AppCheck,completion:"intro.app")}));
        var handover=Beat("handover.board","Read the handover board","Read the whiteboard beside the mailboxes before signing in.",new[]{Condition(StoryEventKind.Signal,ShiftWhiteboard.ReadSignal)},message:OfficeKeyMessage);
        beats.Add(handover);
        beats.Add(Beat("begin","Start the night shift","The office key is in the utility room. Once you're inside the office, tap Start shift in Apartment Management.",new[]{Condition(StoryEventKind.ItemCollected,"Management",current:true),Condition(StoryEventKind.DoorUnlocked,"office.door",current:true),Condition(StoryEventKind.Signal,"shift.begin")},new[]{Action(NarrativeActionKind.SetTime,number:22*3600),Action(NarrativeActionKind.TaskStatus,"handover","InProgress")},message:SignInMessage));
        beats.Add(Beat("rules","Read the night regulations","Open Management → Regulations and read to the bottom.",new[]{Condition(StoryEventKind.Signal,"rules.read")},
            new[]{Action(NarrativeActionKind.Message,"Supervisor",ReceptionHandover,completion:"reception.handover")}));
        beats[beats.Count-1].completionPause=.65f;
        beats.Add(Beat("work","","",new[]{Condition(StoryEventKind.Signal,NightDefinition.WorkCompleteSignal)},
            new[]{Circuit("CCTV Monitors",true),Circuit("CCTV Cameras",true),
                Action(NarrativeActionKind.LightFault,"light.fault",value:true),
                Action(NarrativeActionKind.TaskStatus,"handover","Completed"),
                Action(NarrativeActionKind.SetTime,number:22*3600+10*60),
                Action(NarrativeActionKind.Message,"Maintenance","That call about the buzzing light came in at 16:55. It's halfway down the hall on 4F. I put the report under Maintenance.",completion:"report.light.4")}));
        beats.Add(Beat("return","Return to the security office","The office is on the first floor.",new[]{Condition(StoryEventKind.AreaEntered,"office.zone",current:true)},new[]{Action(NarrativeActionKind.SetTime,number:26*3600),Action(NarrativeActionKind.TaskStatus,"entrance","InProgress")}));
        beats.Add(Beat("returnkey","Return the borrowed key","Hang the stairwell key back on its hook in the office.",new[]{Condition(StoryEventKind.ItemReturned,"Stairwell",current:true)}));
        beats.Add(Beat("telephone","Answer the desk telephone","Press E at the desk phone to pick up.",new[]{Condition(StoryEventKind.SequenceCompleted,"silent-call")},
            new[]{Action(NarrativeActionKind.SetTime,number:26*3600+13*60),Action(NarrativeActionKind.RingTelephone,"desk.telephone")},
            new[]{Action(NarrativeActionKind.Record,"Telephone call","No answer. Caller hung up.")}));
        beats.Add(Beat("report","Submit the nightly report","In the security office, open Management → Records → Submit report.",new[]{Condition(StoryEventKind.Signal,"report.submitted")},
            new[]{Action(NarrativeActionKind.SetTime,number:29*3600+45*60)}));
        beats.Add(Beat("leave","","",new[]{Condition(StoryEventKind.AreaEntered,"Alley")},new[]{Action(NarrativeActionKind.SetFlag,"leave.allowed",value:true),Action(NarrativeActionKind.TaskStatus,"entrance","Completed"),Action(NarrativeActionKind.SetTime,number:30*3600)},message:"Got it, thanks. Head home. I'll read through it in the morning."));
        beats.Add(Beat("alley.trigger","","",new[]{Condition(StoryEventKind.AreaEntered,"alley.voice.zone")}));
        var voice=Beat("alley.voice","","",new[]{Condition(StoryEventKind.AudioCompleted,"alley.voice.done")},new[]{Action(NarrativeActionKind.Sound,"alley.voice",number:.55f,audio:"Po Po Po",completion:"alley.voice.done")});beats.Add(voice);
        beats.Add(Beat("home","","",new[]{Condition(StoryEventKind.AreaEntered,"alley.exit")}));
        beats.Add(Beat("fade","","",new[]{Condition(StoryEventKind.Signal,"night.fade.done")},new[]{Action(NarrativeActionKind.Fade,number:1.6f,value:true,completion:"night.fade.done")}));
        for(int i=0;i<beats.Count;i++){beats[i].nextStepId=i+1<beats.Count?beats[i+1].id:"";beats[i].spawnBinding=beats[i].id=="arrival"?"spawn.alley":new[]{"alley.trigger","alley.voice","home","fade"}.Contains(beats[i].id)?"spawn.voice":"spawn.office";if(new[]{"arrival","alley.trigger","alley.voice","home","fade"}.Contains(beats[i].id))beats[i].scene="Alley";}night.beats=beats.ToArray();
        handover.spawnBinding="spawn.board";
        Document("Guard Logbook","Previous guard's shift log","04 NOV — 22:05\nChecked the entrance. Left 201's parcel outside her door, as requested.\n\n05 NOV — 00:40\nTube on 4F slow to come on. Told maintenance. Water pressure fine.\n\n07 NOV — 01:08\nHeard someone talking on the stairs at 3F. Empty when I got there. Might've been someone at the entrance.\n\n09 NOV — 03:15\nLift stopped at 6 twice. No call lit up on the panel. Ask about the contacts in the morning.\n\n11 NOV — 23:50\nMrs. Sato in 201 asked if I'd heard anyone outside her door after midnight. Said she knew the voice. Wouldn't say whose.\n\n12 NOV — 02:13\nAnother noise call from 5F. Going up.");
        Document("Unfinished Note","An unfinished note","Check 5F complaints against the call log.\n\nAsk Mrs. Sato in 201 about the voice. She started telling me, then—");
        Document("Employee ID","An employee identification card","AOBA APARTMENTS\nSECURITY STAFF\nEmployee No. 017\n\nThe surname reads Kuroda. He looks older than me in the photo. This was next to the jacket.");
        Document("Guard Jacket","The abandoned jacket","Black leather. The cuffs are worn smooth.\n\nAn old bus ticket in one pocket. A pen in the other. It won't write.");
        Document("Coffee Mug","A cold cup of coffee","There's a dried ring inside and a little coffee left at the bottom.");
        Document("Night Regulations","Night-shift regulations",string.Join("\n\n",AssetDatabase.LoadAssetAtPath<PhoneContent>("Assets/Phone/Prototype Content.asset").regulations));
        ConfigureNightOneDialogue(night,call);
        foreach(var asset in new UnityEngine.Object[]{call,data,night})EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();return $"Night 1 authored: {beats.Count} story steps, four independent jobs, and the authored encounters.";
    }
    static void Document(string file,string title,string body){var doc=StoryAsset<NarrativeDocument>("Assets/Narrative/Documents/"+file+".asset");doc.documentId=file.ToLowerInvariant().Replace(" ","-");doc.title=title;doc.body=body;EditorUtility.SetDirty(doc);}
}
