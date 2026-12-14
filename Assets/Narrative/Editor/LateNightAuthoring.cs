using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Narrative/Refresh Night 6 Content")]
    public static void AuthorNightSix()=>AuthorLateNight(6);

    [MenuItem("Horror Game/Narrative/Refresh Night 7 Content")]
    public static void AuthorNightSeven()=>AuthorLateNight(7);

    static void AuthorLateNight(int number)
    {
        bool last=number==7;
        string prefix="n"+number+".";
        string chapter="Night "+number;
        var night=StoryAsset<NightDefinition>(StoryResources+chapter+".asset");
        var work=StoryAsset<PhoneManagementData>(StoryResources+chapter+" Work.asset");
        var environment=StoryAsset<DailyEnvironmentProfile>(StoryResources+chapter+" Environment.asset");
        var horror=StoryAsset<HorrorProfile>(StoryResources+chapter+" Encounters.asset");
        var board=StoryAsset<ShiftBoardContent>($"Assets/Narrative/Whiteboard/{chapter} Whiteboard.asset");
        var dialogue=StoryAsset<DialogueLibrary>($"Assets/Narrative/{chapter} Dialogue.asset");
        night.nightNumber=number;
        night.title=last?"The Replacement":"The Face at the Window";
        night.date=last?"2017-11-19":"2017-11-18";
        night.protagonist="Aki";
        night.startSeconds=21*3600+50*60;
        night.startingBattery=100;
        night.openingLines=last?new[]{"One more shift.","Then I'm leaving the keys and getting out."}:
            new[]{"I left my phone on all day in case Yuri called.","I need to stop doing that."};
        night.management=work;
        night.horror=horror;
        night.environment=environment;
        night.dialogue=dialogue;
        night.workBeatId="work";
        night.managementNoticeTitle="Security handover";
        night.managementNotice=last?"Send your remaining notes to the office. Return any keys you borrowed.":
            "The fourth-floor lift lobby and the fifth-floor corridor need a walk-through. Leave 503 closed.";
        if(last)horror.recovery.unsafeSignal="n7.protection.failed";
        board.entries=new[]{
            new ShiftBoardContent.Entry{text=last?"19 NOV   /   FINAL HANDOVER":"18 NOV   /   HANDOVER",
                area=new Rect(45,23,1100,64),letteringSize=45,ink=ShiftBoardContent.Ink.Blue}
        };
        environment.phases=new[]{new DailyEnvironmentProfile.Phase{board=board,props=new[]{
            new DailyEnvironmentProfile.PropChange{propId="supervisor.screwdriver",visibility=DailyEnvironmentProfile.Visibility.Hide}}}};

        PhoneManagementData.Assignment JobFor(string id,string label,string location,string instructions,string signal)
            =>Job(prefix+id,label,location,instructions,"","Shift handover",
                new[]{CheckWork(prefix+signal,Condition(StoryEventKind.Signal,prefix+signal))},Array.Empty<NarrativeAction>());

        work.assignments=last?new[]{
            JobFor("landing","Check the stair landing","3F","Inspect the landing by the stair door. The elevator and lower stairs are both open.","landing.checked"),
            JobFor("record","Check the remote feed","1F · Security office","Check a live camera on your phone or at the CCTV desk. Before submitting the final report, photograph the intact salt line on the floor outside the security office, from the lobby side.","cctv.checked"),
            JobFor("sato","Check on Mrs. Sato","2F / Room 201","Knock at Room 201 and make sure Mrs. Sato is all right.","sato.done")
        }:new[]{
            JobFor("patrol","Check the upper corridor","5F · Room 503","Go to Room 503 on 5F. Face Yuri's gate from the hall and press E when 'Inspect the corridor outside 503' appears.","patrol.checked"),
            JobFor("office","Check the office protection","1F · Security office","Inspect the salt and paper charms at the office entrance, then check the reception window.","window.seen")
        };
        if(!last)
        {
            var office=work.assignments.First(task=>task.id=="n6.office");
            office.checksInAnyOrder=true;
            office.requirements=new[]{CheckWork("n6.office.checked",Condition(StoryEventKind.Signal,"n6.office.checked"))}
                .Concat(office.requirements).ToArray();
        }
        work.requests=last?new[]{new PhoneManagementData.Request{
            reference="601-119",title="Someone outside the door",location="6F · Room 601",status="New",
            description="Someone is standing outside my door. Please come upstairs."
        }}:Array.Empty<PhoneManagementData.Request>();
        work.records=Array.Empty<PhoneManagementData.Record>();

        NarrativeBeat Step(string id,string title,string guidance,StoryEventKind trigger,string signal,params NarrativeAction[] enter)
            =>Beat(id,title,guidance,new[]{Condition(trigger,signal,current:trigger==StoryEventKind.AreaEntered)},enter);
        NarrativeAction Message(string text,string id)=>Action(NarrativeActionKind.Message,"Supervisor",text,completion:id);
        var arrival=Step("arrival","Return to Aoba Apartments","",StoryEventKind.AreaEntered,"Apartment");
        var begin=Step("begin","Start your shift","Sign in through Apartment Management.",StoryEventKind.Signal,"shift.begin",
            Action(NarrativeActionKind.SetTime,number:22*3600));
        var duty=last?Step("work","Close out the outstanding work","Assignments are in Apartment Management.",
            StoryEventKind.Signal,NightDefinition.WorkCompleteSignal,
            Message("I've enabled remote access to the building's cameras. You can check them from your phone now.","n7.cctv.access"),
            Message("Just a couple of checks left. Please send your notes and return any keys when you're done.","n7.handover")):
            Step("work","Patrol the building","Check the upper corridor and the office protection.",
                StoryEventKind.Signal,NightDefinition.WorkCompleteSignal,
                Message("The stair and lift routes both work. The 5F residents are still reporting footsteps by the door.","n6.patrol"));
        var report=Step("report","Submit the shift report","Use the desk report or Records in Apartment Management.",
            StoryEventKind.Signal,"report.submitted",Action(NarrativeActionKind.SetTime,number:29*3600+45*60));
        var departure=Step("leave","","",StoryEventKind.AreaEntered,"Alley",
            Action(NarrativeActionKind.SetFlag,"leave.allowed",value:true),Action(NarrativeActionKind.SetTime,number:30*3600));
        night.beats=last?new[]{
            arrival,begin,duty,report,Step("emergency","Get to the entrance","Use the lobby exit. The stairs are open.",
                StoryEventKind.Signal,"n7.escape.ready",Action(NarrativeActionKind.SetFlag,"n7.escape.started",value:true)),
            departure,Step("home","","",StoryEventKind.Signal,"n7.ending.done")
        }:new[]{arrival,begin,duty,report,departure,Step("home","","",StoryEventKind.AreaEntered,"alley.exit")};
        for(int i=0;i<night.beats.Length;i++)
        {
            var step=night.beats[i];
            step.nextStepId=i+1<night.beats.Length?night.beats[i+1].id:"";
            step.scene=step.id is "arrival" or "home"?"Alley":"Apartment";
            step.spawnBinding=step.id=="arrival"?"spawn.alley":step.id=="home"?"spawn.voice":"spawn.office";
        }
        DialogueEntry Talk(string id,string speaker,string copy)=>new(){id=prefix+id,priority=25,
            category=DialogueCategory.Narrative,oneTime=true,lines=new[]{new DialogueLine{speaker=speaker,text=copy}}};
        var narrativeUpdates=dialogue.entries.Where(entry=>entry.id is "opening" or "closing" or "alley.mimic" or
            "n6.knock" or "n6.box" or "n6.storage.voice" or "n6.steps" or "n6.stairs" or "n6.banging" or
            "n7.sato" or "final.payment" or "final.call" or "final.replacement");
        dialogue.entries=(last?new[]{
            Talk("leak","Aki","The salt. It's all washed away."),
            Talk("escape","Aki","I'm leaving. I don't care if anyone's coming."),
            Talk("replacement","Aki","That's my uniform."),
            Talk("exit","Aki","If you're still in there, who is that outside?")
        }:new[]{
            Talk("patrol","Aki","The gate's still locked. Nothing's moved."),
            Talk("face","Aki","Oh, God. She can see me."),
            Talk("breath","From the hallway","Aki."),
            Talk("radio","From the radio","Don't turn around."),
            Talk("phone","Caller","You left the door open.")
        }).Concat(narrativeUpdates).ToArray();
        LateCampaignCorrections.ApplyNight(night);
        foreach(var asset in new UnityEngine.Object[]{night,work,environment,horror,board,dialogue})
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}
