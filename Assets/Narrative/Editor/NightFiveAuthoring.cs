using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Narrative/Refresh Night 5 Content")]
    public static void AuthorNightFive()
    {
        var night=StoryAsset<NightDefinition>(StoryResources+"Night 5.asset");
        var work=StoryAsset<PhoneManagementData>(StoryResources+"Night 5 Work.asset");
        var environment=StoryAsset<DailyEnvironmentProfile>(StoryResources+"Night 5 Environment.asset");
        var horror=StoryAsset<HorrorProfile>(StoryResources+"Night 5 Encounters.asset");
        var board=StoryAsset<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 5 Whiteboard.asset");
        var dialogue=StoryAsset<DialogueLibrary>("Assets/Narrative/Night 5 Dialogue.asset");
        night.nightNumber=5;
        night.title="The Floors Below";
        night.date="2017-11-17";
        night.protagonist="Aki";
        night.startSeconds=21*3600+50*60;
        night.startingBattery=100;
        night.openingLines=new[]{"I called Yuri again this afternoon.","I don't know why I keep expecting her to pick up."};
        night.management=work;
        night.horror=horror;
        night.environment=environment;
        night.dialogue=dialogue;
        night.workBeatId="work";
        night.managementNoticeTitle="After the storm";
        night.managementNotice="The 3F stair door is closed while the lift is checked. Use the next landing or the lift. No basement inspection was assigned tonight.";

        board.entries=new[]{new ShiftBoardContent.Entry{
            text="17 NOV   /   HANDOVER",
            area=new Rect(45,24,1100,63),letteringSize=46,ink=ShiftBoardContent.Ink.Blue
        }};
        environment.phases=new[]{new DailyEnvironmentProfile.Phase{board=board,props=new[]{
            new DailyEnvironmentProfile.PropChange{propId="supervisor.screwdriver",visibility=DailyEnvironmentProfile.Visibility.Hide}}}};

        PhoneManagementData.Assignment JobFor(string id,string label,string location,string instructions,string signal,params string[] after)
        {
            var job=Job("n5."+id,label,location,instructions,"","Shift handover",
                new[]{CheckWork(signal,Condition(StoryEventKind.Signal,signal))},Array.Empty<NarrativeAction>());
            job.prerequisiteTasks=after.Select(dependency=>"n5."+dependency).ToArray();
            return job;
        }
        work.assignments=new[]{
            JobFor("lift","Check the elevator stops","1F → 6F","Select 6F from 1F and stay in the lift as it stops at each floor.","n5.lift.walked"),
            JobFor("welfare","Check on Yuri","5F · Room 503","Listen at Room 503. Leave the gate closed.","n5.welfare.done"),
            JobFor("sato","Speak with Mrs. Sato","2F · Room 201","Knock at 201 and ask whether she has heard from Yuri.","n5.sato.done","welfare"),
            JobFor("protection","Lay the office protection","1F · Security office","Put the salt and paper charm by the office entrance, as Mrs. Sato suggested.","n5.office.protected","sato")
        };
        work.requests=Array.Empty<PhoneManagementData.Request>();
        work.records=Array.Empty<PhoneManagementData.Record>();
        NarrativeBeat Step(string id,string title,string guidance,StoryEventKind trigger,string signal,params NarrativeAction[] enter)=>
            Beat(id,title,guidance,new[]{Condition(trigger,signal,current:trigger==StoryEventKind.AreaEntered)},enter);
        NarrativeAction Message(string body,string id)=>Action(NarrativeActionKind.Message,"Supervisor",body,completion:id);
        night.beats=new[]{
            Step("arrival","Return to Aoba Apartments","",StoryEventKind.AreaEntered,"Apartment"),
            Step("begin","Start your shift","Sign in through Apartment Management.",StoryEventKind.Signal,"shift.begin",
                Action(NarrativeActionKind.SetTime,number:22*3600)),
            Step("work","Check the building","Assignments are in Apartment Management.",StoryEventKind.Signal,NightDefinition.WorkCompleteSignal,
                Message("The third-floor stair door is closed during the lift check. Take the lift or use the stairs from the next landing.","n5.stairs.notice"),
                Message("Could you check the lift from 1F? Press six and stay inside while it stops at each floor.","n5.lift.notice"),
                Message("Still nothing from 503. Knock if you're up there, but don't let yourself in.","n5.yuri.notice")),
            Step("report","Submit the shift report","Use the desk report or Records in Apartment Management.",StoryEventKind.Signal,"report.submitted",
                Action(NarrativeActionKind.SetTime,number:29*3600+45*60)),
            Step("leave","","",StoryEventKind.AreaEntered,"Alley",Action(NarrativeActionKind.SetFlag,"leave.allowed",value:true),
                Action(NarrativeActionKind.SetTime,number:30*3600),
                Message("Thanks. Head home. I'll try her number again in the morning.","n5.end")),
            Step("home","","",StoryEventKind.AreaEntered,"alley.exit")
        };
        for(int i=0;i<night.beats.Length;i++)
        {
            var step=night.beats[i];
            step.nextStepId=i+1<night.beats.Length?night.beats[i+1].id:"";
            step.scene=step.id is "arrival" or "home"?"Alley":"Apartment";
            step.spawnBinding=step.id=="arrival"?"spawn.alley":step.id=="home"?"spawn.voice":"spawn.office";
        }
        DialogueLine Line(string speaker,string copy,float seconds=0)=>new(){speaker=speaker,text=copy,seconds=seconds};
        DialogueEntry Talk(string id,params DialogueLine[] lines)=>new(){id="n5."+id,lines=lines,
            priority=25,category=DialogueCategory.Narrative,oneTime=true};
        var narrativeUpdates=dialogue.entries.Where(entry=>entry.id is "opening" or "closing" or "closing.basement" or "n5.passenger");
        dialogue.entries=new[]{
            Talk("six",Line("Aki","Six. Okay. They all opened.")),
            Talk("lift.yuri",Line("From the hallway","Can you hold that?"),Line("Aki","...Yuri?")),
            Talk("welfare",Line("Aki","Yuri? It's me."),Line("Aki","Still nothing. I'll ask Mrs. Sato.")),
            Talk("sato",Line("Aki","Have you heard from Yuri?"),Line("Mrs. Sato","She hasn't been back."),
                Line("Aki","I heard her in the lift."),Line("Mrs. Sato","Don't go looking when it sounds like her."),
                Line("Mrs. Sato","I put salt by your office. Use it. If the line breaks, lay it again.")),
            Talk("protected",Line("Aki","There. I hope that's enough.")),
            Talk("room",Line("From down the hall","Aki? Over here.")),
            Talk("stairs",Line("Aki","Three again. I just came from three."),Line("Aki","I'm going back.")),
            Talk("basement.retreat",Line("Aki","I'm not going back down there.")),
            Talk("basement.escape",Line("Aki","What the hell was that?"))
        }.Concat(narrativeUpdates).ToArray();
        LateCampaignCorrections.ApplyNight(night);
        foreach(var asset in new UnityEngine.Object[]{night,work,environment,horror,board,dialogue})
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}
