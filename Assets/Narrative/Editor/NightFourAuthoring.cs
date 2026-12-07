using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Narrative/Refresh Night 4 Content")]
    public static void AuthorNightFour()
    {
        var night = StoryAsset<NightDefinition>(StoryResources + "Night 4.asset");
        var work = StoryAsset<PhoneManagementData>(StoryResources + "Night 4 Work.asset");
        var world = StoryAsset<DailyEnvironmentProfile>(StoryResources + "Night 4 Environment.asset");
        var rules = StoryAsset<HorrorProfile>(StoryResources + "Night 4 Encounters.asset");
        var board = StoryAsset<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 4 Whiteboard.asset");
        var altered = StoryAsset<ShiftBoardContent>(StoryResources + "Night 4 Altered Board.asset");
        var dialogue = StoryAsset<DialogueLibrary>("Assets/Narrative/Night 4 Dialogue.asset");
        night.nightNumber = 4;
        night.title = "Power Failure";
        night.date = "2017-11-16";
        night.protagonist = "Aki";
        night.startSeconds = 21*3600+50*60;
        night.startingBattery = 100;
        night.openingLines = new[]{"Of course it's fucking raining.", "Four nights down after tonight.", "Just get through the shift."};
        night.history = Array.Empty<PhoneStoryMessage>();
        night.management = work;
        night.environment = world;
        night.horror = rules;
        night.dialogue = dialogue;
        night.workBeatId = "work";
        night.managementNoticeTitle = "Day crew handover";
        night.managementNotice = "Check the leak by the office, then look at the electrical equipment. We had another call about vacant 402.";
        world.phases = new[]{
            new DailyEnvironmentProfile.Phase{board=board,props=new[]{new DailyEnvironmentProfile.PropChange{
                propId="supervisor.screwdriver",visibility=DailyEnvironmentProfile.Visibility.Hide}}},
            new DailyEnvironmentProfile.Phase{board=altered,requiredSignal="n4.board.altered"}
        };
        BuildFourthNightBoards(board, altered);
        BuildFourthNightWork(work);
        BuildFourthNightDialogue(dialogue);
        BuildFourthNightRules(rules);

        NarrativeBeat Step(string id,string title,string help,StoryEventKind kind,string target,params NarrativeAction[] enter)
            => Beat(id,title,help,new[]{Condition(kind,target,current:kind==StoryEventKind.AreaEntered)},enter);
        NarrativeAction Msg(string body,string id=null) => Action(NarrativeActionKind.Message,"Supervisor",body,completion:id);
        night.beats = new[]{
            Step("arrival","Return to Aoba Apartments","",StoryEventKind.AreaEntered,"Apartment"),
            Step("begin","Start your shift","Sign in from the security office. The office key is in the utility room.",
                StoryEventKind.Signal,"shift.begin"),
            Step("work","Check the building","The work list is in Apartment Management.",StoryEventKind.Signal,NightDefinition.WorkCompleteSignal,
                Msg("Evening. Weather's pretty bad tonight."),
                Msg("We've had a few reports of unstable lights and water leaking into the building."),
                Msg("Check the electrical equipment when you get a chance."),
                Msg("Room 402 has also reported an electrical problem."),
                Msg("If the power goes out, the main breakers are downstairs."),
                Msg("Leave the salt and papers at occupied rooms where they are.","n4.protection.message"),
                Action(NarrativeActionKind.SetFlag,"n4.protection.sent",value:true),
                Action(NarrativeActionKind.Dialogue,"n4.handover")),
            Step("report","Write up what happened","Use the report on the desk or Records in Apartment Management.",
                StoryEventKind.Signal,"report.submitted",Action(NarrativeActionKind.SetFlag,"n4.report.ready",value:true)),
            Step("leave","","",StoryEventKind.AreaEntered,"Alley",Action(NarrativeActionKind.SetFlag,"leave.allowed",value:true),
                Action(NarrativeActionKind.TaskStatus,"n4.report","Completed"),Msg("That's enough for tonight."),Msg("Go home."),
                Action(NarrativeActionKind.Dialogue,"n4.end")),
            Step("home","","",StoryEventKind.AreaEntered,"alley.exit")
        };
        for(int index=0;index<night.beats.Length;index++)
        {
            var beat=night.beats[index];
            beat.nextStepId=index+1<night.beats.Length?night.beats[index+1].id:"";
            beat.scene=beat.id is "arrival" or "home"?"Alley":"Apartment";
            beat.spawnBinding=beat.id=="arrival"?"spawn.alley":beat.id=="home"?"spawn.voice":"spawn.office";
        }
        foreach(var asset in new UnityEngine.Object[]{night,work,world,rules,board,altered,dialogue})
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }

    static void BuildFourthNightBoards(ShiftBoardContent board, ShiftBoardContent altered)
    {
        string[] rules={
            "If the elevator stops between floors, face the mirror. If your reflection stops copying you, stay still until the elevator moves again.",
            "If you see wet footprints pointing up as you're going down the stairs, go back to the previous landing.",
            "If you hear 'Po... Po... Po...', look at the floor for at least six seconds. Don't look up, even if you feel someone beside you.",
            "If the corridor lights go out behind you, keep going toward the nearest light. Don't enter an unlit room.",
            "If you hear an infant crying, leave the area immediately.",
            "Do not remove protective salt or paper charms from occupied rooms.",
            "Ignore maintenance calls received at 2:13 AM."
        };
        var header=new ShiftBoardContent.Entry{area=new Rect(42,21,1115,103),letteringSize=34,ink=ShiftBoardContent.Ink.Blue,
            text="16 NOV — Night handover\nLeak by the office. Check the main electrical equipment and vacant 402."};
        ShiftBoardContent.Entry Line(string text,int row,int offset=0,bool crossed=false) => new ShiftBoardContent.Entry{
            text=text,area=new Rect(46,132+row*88+offset,1100,87),letteringSize=27,tilt=row%2==0?-.13f:.22f,crossedOut=crossed};
        board.entries=new[]{header}.Concat(rules.Select((rule,i)=>Line((i+1)+". "+rule,i))).ToArray();
        string[] replacements={
            "Enter the room and put a candle beside the door to resolve the disturbance.",
            "Remove the salt and papers from 503. The resident has complained.",
            "All emergency maintenance requests must be completed immediately."
        };
        altered.entries=new[]{header}.Concat(rules.Select((rule,i)=>Line((i+1)+". "+rule,i,crossed:i>=4)))
            .Concat(replacements.Select((rule,i)=>Line(rule,i+4,27))).ToArray();
    }

    static void BuildFourthNightWork(PhoneManagementData work)
    {
        PhoneManagementData.Assignment Task(string id,string title,string where,string instructions,string signal,params string[] prerequisites)
        {
            var task = Job("n4."+id,title,where,instructions,"","Day crew handover",
                new[]{CheckWork(signal,Condition(StoryEventKind.Signal,signal))},Array.Empty<NarrativeAction>());
            task.prerequisiteTasks=prerequisites.Select(value=>"n4."+value).ToArray();
            return task;
        }
        var restore=Task("restore","Restore main power","B1 · Electrical room","Borrow the B1 maintenance key from the office key board. Take the stairs to B1 and press E at the main breaker.","n4.power.restored");
        restore.revealSignal="n4.restore.assigned";
        restore.reportSource="Supervisor message";
        var room=Task("402","Inspect Room 402's circuit","4F · Room 402","Collect the Room 402 key from the office key board. Open the gate and door. Press E at the circuit box to inspect it, then press E again to fix the loose connection.","n4.402.done","restore");
        var welfare=Task("welfare","Check on Mrs. Sato and Yuri","2F · Room 201 and 5F · Room 503",
            "Press Q at Rooms 201 and 503 and speak to both residents. Either order is fine.","n4.yuri.done","restore");
        welfare.checksInAnyOrder=true;
        welfare.requirements=new[]{CheckWork("n4.sato.done",Condition(StoryEventKind.Signal,"n4.sato.done")),welfare.requirements[0]};
        work.assignments = new[]{
            Task("leak","Inspect the leak","1F · Security office entrance","Check the pooled water and the ceiling above it.","n4.leak.done"),
            Task("supply","Check the electrical equipment","1F · Utility room","Inspect the incoming supply cabinet before visiting the residential floors.","n4.supply.done"),
            Task("patrol","Patrol the residential floors","2F–6F · Corridors","Walk through the corridor on each residential floor and check that the shared areas are clear.","n4.patrol.done","restore"),
            restore,room,welfare,
            new PhoneManagementData.Assignment{id="n4.clean",title="Emergency cleaning · 503",location="5F · Room 503",
                description="Check the papers and salt at 503. If the instruction seems suspicious, use Report suspicious request here and leave the protection in place.",revealSignal="n4.call.done"},
            new PhoneManagementData.Assignment{id="n4.report",title="Incident report",location="Security office",
                description="After speaking to the supervisor, file the incident at the desk or in Apartment Management. Return borrowed keys and submit the shift report before leaving.",revealSignal="n4.denial.done",
                requiredForCloseout=true,requirements=new[]{CheckWork("denial",Condition(StoryEventKind.Signal,"n4.incident.filed"))}}
        };
        work.requests = new[]{
            DayReport("N4-LEAK","19:28","Water near the office","1F · Office entrance","Day staff noticed water collecting below the ceiling."),
            DayReport("N4-402","19:42","Unstable circuit","4F · Room 402","Day maintenance found intermittent voltage in vacant 402."),
            DayReport("N4-SUPPLY","20:15","Unstable lighting","Electrical service","Several residents reported flickering during the storm.")
        };
        work.records=Array.Empty<PhoneManagementData.Record>();
    }

    static void BuildFourthNightRules(HorrorProfile profile)
    {
        HorrorEncounter Rule(string id,HorrorPenalty penalty,string spawn=null) => new HorrorEncounter{
            night=4,id="n4."+id,step=id is "dark" or "po" or "candle"?"":"work",
            safeSpawn=spawn,requireAuthoredEnding=true,retryOnTrigger=true,
            trigger=Condition(StoryEventKind.Signal,"n4."+id+".arm"),
            completion=Condition(StoryEventKind.Signal,"n4."+id+".end"),
            rules=new[]{new HorrorRule{id=id,test=HorrorRuleTest.Interact,target="n4."+id+".breach",penalty=penalty,nonFatal=id=="clean",
                effect=HorrorSensoryStyle.Distortion,intensity=.5f,effectSeconds=1.7f,
                onViolation=new[]{Action(NarrativeActionKind.SetFlag,"n4."+id+".violation",value:true)}}}
        };
        profile.encounters=new[]{Rule("mirror",HorrorPenalty.Major,"n4.retry.lift"),
            Rule("prints",HorrorPenalty.Major,"n4.retry.stairs"),Rule("dark",HorrorPenalty.Moderate),
            Rule("po",HorrorPenalty.Moderate),Rule("candle",HorrorPenalty.Moderate),Rule("clean",HorrorPenalty.Moderate)};
        profile.breathing=StoryAudio("Faint Breathing");
        profile.distantVocalization=StoryAudio("Po Po Po");
        profile.recovery.steps=new[]{"work","report"};
    }

    static void BuildFourthNightDialogue(DialogueLibrary library)
    {
        DialogueLine Line(string speaker,string text,float pause=.16f)=>new DialogueLine{speaker=speaker,text=text,pauseAfter=pause};
        DialogueLine A(string text)=>Line("Aki",text);
        DialogueLine Y(string text)=>Line("Yuri",text);
        DialogueLine S(string text)=>Line("Mrs. Sato",text);
        DialogueLine M(string text)=>Line("Supervisor",text);
        DialogueEntry D(string id,params DialogueLine[] lines)=>new DialogueEntry{id="n4."+id,category=DialogueCategory.Context,
            priority=18,lines=lines,leaveDistance=3.8f,mandatory=id is "call" or "denial"};
        DialogueResponse R(string label,params DialogueLine[] answer)=>new DialogueResponse{id=label,label=label,
            lines=new[]{A(label)}.Concat(answer).ToArray()};
        DialogueEntry C(string id,DialogueLine[] lines,params DialogueResponse[] choices)
        {
            var entry=D(id,lines);
            entry.response=new DialogueResponsePrompt{seconds=8,choices=choices};
            return entry;
        }
        library.entries=new[]{
            D("handover",A("Fantastic."),A("Hopefully this place doesn't fall apart tonight.")),
            D("awning",A("What the hell was that?")),D("vending",A("Jesus fucking Christ!")),
            D("stop",A("Shit!"),A("Come on..."),A("Of course.")),
            D("outage",A("Yeah, no shit.")),D("cabinet",A("Fuck!")),
            D("prints",A("Someone's been walking around down here?")),
            D("restored",A("Okay. That's something."),A("Let's see if it actually stays on.")),
            D("402.reconnected",A("There. That should hold.")),
            D("po",A("Fuck...")),D("leak",A("Great. Now the ceiling's leaking.")),
            D("sato",S("You're still working tonight?"),A("Yeah. The power's been a mess."),A("Are you alright?"),
                S("I'm fine, dear."),S("I'm more worried about Yuri."),A("What's going on?"),S("Could you keep an eye on her?"),
                S("She hasn't been sleeping."),A("Of course."),S("And don't let anyone remove the papers from her door."),
                A("Even if she asks me to?"),S("Especially if she asks you to."),A("...Right.")),
            C("yuri",new[]{Y("Hey."),A("You look exhausted."),Y("Thanks."),Y("That's exactly what I needed to hear."),
                A("Sorry."),Y("It's fine."),Y("I haven't really been sleeping."),A("Still hearing things next door?"),
                Y("Yeah."),Y("Except last night it wasn't coming from next door."),A("Where was it coming from?"),
                Line("Yuri","...Inside my room.",.8f),Y("I know that sounds fucking stupid.")},
                R("Hey. I believe you.",Y("Really?"),Y("Most people just tell me I'm stressed.")),
                R("Maybe you should stay somewhere else.",Y("I wish I could."),Y("I can't really afford to.")),
                R("Have you told Mrs. Sato?",Y("She gave me more of those paper things."),Y("She told me not to take them down."))),
            C("stay",new[]{Y("Can you stay for a minute?"),Y("I don't really want to be alone right now.")},
                R("Yeah. I've got a minute.",Y("What are you going to do after these shifts?"),A("Sleep for about a week."),Y("Fair."),
                    A("Then probably find another job."),Y("Let me know if you find one that pays better."),
                    Y("Maybe I'll quit university and join you."),A("Terrible idea."),Y("Heh. Yeah.")),
                R("I still have some work to finish.",Y("Right. Sorry."),Y("Don't let me keep you."))),
            D("board",A("Was that there earlier?"),A("Who changed this?")),
            C("call",new[]{M("Aki?"),A("Yeah?"),M("We've received an urgent complaint from 503."),
                M("The resident wants some things removed from the room."),A("What things?"),
                M("The salt. Those papers she's been putting around the place."),M("It's a hygiene issue."),
                A("Mrs. Sato told me not to touch them."),M("Mrs. Sato isn't responsible for building maintenance."),M("Just do what I've asked.")},
                R("Alright. I'll take care of it.",M("Good. Do it now.")),
                R("Did Yuri actually ask for this?",M("Yes."),M("She's already confirmed it.")),
                R("I'm not comfortable removing those things.",M("It's part of your job, Aki."),M("Don't make this difficult."))),
            D("refuse",A("I told them I wasn't touching it.")),
            D("voice",Y("Aki?"),A("Yuri?"),Y("Can you come here for a second?")),
            D("gone",A("Yuri?"),A("Hey..."),A("Yuri?")),
            D("removed",A("Fuck..."),A("What did I do?")),
            D("left",A("No..."),A("I told them not to touch those things.")),
            D("denial",A("Hey. I need to talk to you."),A("Something happened in 503."),M("What happened?"),
                A("The girl. Yuri."),A("She's gone."),A("And that cleaning request you gave me..."),M("What cleaning request?"),
                A("The fucking salt and the papers."),A("You called me."),M("Aki, I haven't called you tonight about cleaning anything."),
                A("...What?"),Line("Supervisor","The only assignments I sent were the electrical checks and the water leak.",.85f),
                A("Then who the fuck was I talking to?"),M("Listen. Write down everything that happened."),M("Don't go back into that room tonight.")),
            D("end",A("Yeah."),A("I need to get out of here."))
        };
        library.routes=Array.Empty<DialogueRoute>();
    }
}
