using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static partial class ApartmentBuilder
{
    const string NightOneDialoguePath = "Assets/Narrative/Night 1 Dialogue.asset";

    // Also runs independently of the scene setup. Editing the library in the Inspector is safe.
    public static void InstallNightOneDialogue()
    {
        var night = AssetDatabase.LoadAssetAtPath<NightDefinition>(StoryResources + "Night 1.asset");
        var call = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryResources + "Silent Call.asset");
        var lift = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryResources + "Empty Elevator.asset");
        if(night==null || call==null || lift==null)throw new BuildFailedException("Night 1 assets are missing.");
        ConfigureNightOneDialogue(night,call,lift);
        AssetDatabase.SaveAssets();
    }

    static void ConfigureNightOneDialogue(NightDefinition night, NarrativeSequence call, NarrativeSequence lift)
    {
        var library = AssetDatabase.LoadAssetAtPath<DialogueLibrary>(NightOneDialoguePath);
        if(library==null)
        {
            library = StoryAsset<DialogueLibrary>(NightOneDialoguePath);
            library.entries = new[]{
                Entry("opening",Narrative, true,false,
                    Line("Two months behind on rent.",2.3f,.5f),
                    Line("Then I get a call about a night shift. Twenty-four thousand yen.",3.3f,.4f),
                    Line("He didn't even ask for an interview.",2.6f,.7f),
                    Line("I said yes before he could change his mind.",2.4f,.3f)),
                Entry("alley.arrive",Context,Line("This should be the right street.",2.3f)),
                Entry("apartment.approach",Context,Line("Oh. This is it?",2.6f)),
                Entry("office.enter",Context,Line("Well. At least I get to sit down.",2.5f)),
                Entry("guard.jacket",Context,Line("Is this the last guard's jacket?",2.1f,.55f),
                    Line("I'd come back for a jacket like this.",2.5f)),
                Entry("guard.log",Context,Line("He stopped halfway through.",2.1f,.45f),Line("Maybe he thought he'd be right back.",2.8f)),
                Entry("guard.note",Context,Line("What did she hear up there?",3.2f)),
                Entry("rules.read",Context,Line("Keep the exits clear. Fine.",2.2f,.5f),Line("Who goes down to B1 at night anyway?",2.3f)),
                Entry("cctv.fault",Reaction,Line("Shit. That must be the one.",3.2f),
                    Line("CCTV Cameras, off and back on. Utility room.",2.8f)),
                Entry("cctv.fixed",Context,Line("Okay. Picture's back.",2.4f)),
                Entry("reminder.keys",Reminder,false,false,Line("I can take the stairs if I grab that key.",3.0f)),
                Entry("reminder.rules",Reminder,false,false,Line("I didn't get to the end of the rules.",2.8f)),
                Entry("reminder.report",Reminder,false,false,Line("Report first. Then I can go home.",2.7f)),
                Entry("key.stairs",Context,Line("This one's for the stairs.",1.9f)),
                Entry("stairs.locked",Context,Line("Who locks a stairwell?",3.1f)),
                Entry("inspect.door.203",Context,Line("Huh... Seems fine to me.",2.1f,.35f),
                    Line("Maybe the latch just didn't catch.",2.5f)),
                Entry("inspect.light.2",Context,Line("Figures. Now they're both working.",3.1f)),
                Entry("inspect.light.4",Context,Line("Yep. That one's going in the report.",2.4f)),
                Entry("light.fault",Context,Line("God, that buzz.",2.7f)),
                Entry("late.exit",Reminder,Line("I still owe them a report.",2.8f)),
                Entry("phone.quiet",Context,Line("Nothing.",1.5f)),
                Entry("slam.reaction",Reaction,Line("Oh shit!",1.3f,.35f),
                    Line("Was that a door?",1.7f,.6f),Line("Is someone there?",2.2f,1.7f),
                    Line("Okay. I'm going back downstairs.",3.0f)),
                Entry("call.greeting",Narrative,true,false,Line("Hello? Security office.",2.2f,0,"Aki")),
                Entry("call.question",Narrative,true,false,Line("Hello?",1.45f,.95f,"Aki"),
                    Line("Can you hear me?",1.9f,0,"Aki")),
                Entry("call.after",Narrative,true,false,Line("What the fuck was that?",3.25f)),
                Entry("elevator.empty",Reaction,Line("Someone coming down?",2.1f,.6f),
                    Line("...There's nobody in there.",2.4f)),
                Entry("shift.done",Context,Line("Finally... I need some sleep.",2.55f)),
                Entry("alley.home",Context,Line("Six more. Just six.",2.8f)),
                Entry("alley.po",Reaction,Line("...Hello?",2.8f))
            };
            library.routes = new[]{
                Route(StoryEventKind.AreaEntered,"Alley","alley.arrive","arrival"),
                Route(StoryEventKind.Signal,"approach.apartment","apartment.approach","arrival"),
                Route(StoryEventKind.AreaEntered,"office.zone","office.enter","begin"),
                Route(StoryEventKind.Interaction,"inspect.guard-jacket","guard.jacket"),
                Route(StoryEventKind.Interaction,"inspect.guard-logbook","guard.log"),
                Route(StoryEventKind.Interaction,"inspect.unfinished-note","guard.note"),
                Route(StoryEventKind.Signal,"rules.read","rules.read","rules"),
                Route(StoryEventKind.IncorrectInteraction,"shift.exit","late.exit"),
                Route(StoryEventKind.IncorrectInteraction,"desk.telephone","phone.quiet",value:"quiet"),
                Route(StoryEventKind.Signal,"report.submitted","shift.done","report"),
                Route(StoryEventKind.AreaEntered,"Alley","alley.home","leave"),
                Route(StoryEventKind.AudioCompleted,"alley.voice.done","alley.po","alley.voice")
            };
            EditorUtility.SetDirty(library);
        }
        var keyRouteIds=new[]{"key.stairs","stairs.locked","light.fault"};
        library.routes=library.routes.Where(route=>!keyRouteIds.Contains(route.dialogueId)&&
            route.dialogueId!="cctv.fixed"&&route.dialogueId!="slam.reaction").Concat(new[]{
                Route(StoryEventKind.ItemCollected,"Stairwell","key.stairs"),
                Route(StoryEventKind.IncorrectInteraction,"","stairs.locked",value:"Stairwell"),
                Route(StoryEventKind.Signal,"light.fault.approached","light.fault","work")
            }).ToArray();
        foreach(var id in new[]{"cctv.fault","slam.reaction"})
        {
            var entry=library.Find(id);
            if(entry!=null)entry.mandatory=true;
        }
        EditorUtility.SetDirty(library);
        night.dialogue=library;
        call.cues = new[]{
            WaitForDialogue("call.greeting"),
            Cue(new[]{Action(NarrativeActionKind.Sound,"desk.telephone",number:.6f,audio:"Faint Breathing",completion:"call.breath")},
                Condition(StoryEventKind.AudioCompleted,"call.breath"),1.8f),
            WaitForDialogue("call.question"),
            Cue(new[]{Action(NarrativeActionKind.Sound,"desk.telephone",number:.25f,audio:"Telephone Disconnect",completion:"call.disconnect")},
                Condition(StoryEventKind.AudioCompleted,"call.disconnect"),.7f),
            WaitForDialogue("call.after")
        };
        if(!lift.cues.Any(cue=>cue.actions.Any(action=>action.kind==NarrativeActionKind.Dialogue&&action.target=="elevator.empty")))
        {
            int close = Array.FindIndex(lift.cues,cue=>cue.actions.Any(action=>action.kind==NarrativeActionKind.ElevatorDoors));
            if(close<0)throw new BuildFailedException("Empty Elevator is missing its closing cue.");
            lift.cues = lift.cues.Take(close).Concat(new[]{
                Cue(new[]{Action(NarrativeActionKind.Dialogue,"elevator.empty")})
            }).Concat(lift.cues.Skip(close)).ToArray();
        }
        foreach(var asset in new UnityEngine.Object[]{night,call,lift})EditorUtility.SetDirty(asset);
    }

    const DialogueCategory Context = DialogueCategory.Context, Reminder = DialogueCategory.Reminder,
        Narrative = DialogueCategory.Narrative, Reaction = DialogueCategory.Reaction;

    static DialogueLine Line(string text,float seconds,float pause=0,string speaker="") =>
        new DialogueLine { text=text, speaker=speaker, seconds=seconds, pauseAfter=pause };
    static DialogueEntry Entry(string id,DialogueCategory category,params DialogueLine[] lines) =>
        Entry(id,category,false,true,lines);
    static DialogueEntry Entry(string id,DialogueCategory category,bool mandatory,bool oneTime,params DialogueLine[] lines) =>
        new DialogueEntry { id=id, category=category, priority=(int)category*10, mandatory=mandatory, oneTime=oneTime, lines=lines };
    static DialogueRoute Route(StoryEventKind kind,string target,string id,string step="",string value="") =>
        new DialogueRoute { trigger=Condition(kind,target,value), dialogueId=id, step=step };
    static NarrativeSequence.Cue WaitForDialogue(string id) =>
        Cue(new[]{Action(NarrativeActionKind.Dialogue,id,completion:id)},Condition(StoryEventKind.DialogueCompleted,id));
}
