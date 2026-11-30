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
                    Line("Then this guy calls. Overnight security. Starts tonight.",3.3f,.4f),
                    Line("He didn't even ask for an interview.",2.6f,.7f),
                    Line("Whatever. I need the money.",2.4f,.3f)),
                Entry("alley.arrive",Context,Line("This should be the right street.",2.3f)),
                Entry("apartment.approach",Context,Line("Oh God... This is the place?",2.6f)),
                Entry("office.enter",Context,Line("Okay. At least there's a chair.",2.5f)),
                Entry("guard.jacket",Context,Line("Wait, is this his jacket?",2.1f,.55f),
                    Line("Why wouldn't he take it with him?",2.5f)),
                Entry("guard.log",Context,Line("He didn't finish the report.",2.1f,.45f),Line("Maybe he thought he'd be right back.",2.8f)),
                Entry("guard.note",Context,Line("He wrote down 201. What was he going to ask her?",3.2f)),
                Entry("rules.read",Context,Line("What the hell are these rules?",2.2f,.5f),Line("Is this some kind of joke?",2.3f)),
                Entry("cctv.fault",Reaction,Line("Seriously? First night and it's already broken.",3.4f)),
                Entry("cctv.fixed",Context,Line("There we go. Just a bad feed.",2.4f)),
                Entry("reminder.keys",Reminder,false,false,Line("Right. Stairwell key before I go upstairs.",3.0f)),
                Entry("reminder.rules",Reminder,false,false,Line("I still need to finish reading the rules.",2.8f)),
                Entry("reminder.report",Reminder,false,false,Line("Report first. Then I can go home.",2.7f)),
                Entry("key.stairs",Context,Line("Stairwell. Got it.",1.9f)),
                Entry("stairs.locked",Context,Line("They lock the stairs? Isn't that a fire hazard?",3.1f)),
                Entry("inspect.door.203",Context,Line("Locked. Good.",1.8f)),
                Entry("inspect.light.2",Context,Line("These are working, at least.",2.2f)),
                Entry("inspect.light.4",Context,Line("Okay. The buzzing stopped.",2.2f)),
                Entry("light.fault",Context,Line("Is it supposed to make that noise?",2.7f)),
                Entry("late.exit",Reminder,Line("I can't leave before I send the report.",2.8f)),
                Entry("phone.quiet",Context,Line("Nothing.",1.5f)),
                Entry("slam.reaction",Reaction,Line("Oh shit!",1.3f,.35f),
                    Line("What was that?",1.7f,.6f),Line("Hello? Is someone there?",2.2f,1.7f),
                    Line("...Okay. I'm going back downstairs.",3.0f)),
                Entry("call.greeting",Narrative,true,false,Line("Hello? Security office.",2.2f,0,"Aki")),
                Entry("call.question",Narrative,true,false,Line("Hello?",1.45f,.95f,"Aki"),
                    Line("Can you hear me?",1.9f,0,"Aki")),
                Entry("call.after",Narrative,true,false,Line("What the fuck? Who does that at this hour?",3.25f)),
                Entry("elevator.empty",Reaction,Line("Huh? Someone's still up?",2.1f,.6f),
                    Line("Wait... Nobody's inside?",2.4f,.75f),Line("Probably just another thing that needs fixing.",3.2f)),
                Entry("shift.done",Context,Line("Finally... I need some sleep.",2.55f)),
                Entry("alley.home",Context,Line("Six more nights. I can do this.",2.8f)),
                Entry("alley.po",Reaction,Line("...What the hell was that?",2.8f))
            };
            library.routes = new[]{
                Route(StoryEventKind.AreaEntered,"Alley","alley.arrive","arrival"),
                Route(StoryEventKind.Signal,"approach.apartment","apartment.approach","arrival"),
                Route(StoryEventKind.AreaEntered,"office.zone","office.enter","begin"),
                Route(StoryEventKind.Interaction,"inspect.guard-jacket","guard.jacket"),
                Route(StoryEventKind.Interaction,"inspect.guard-logbook","guard.log"),
                Route(StoryEventKind.Interaction,"inspect.unfinished-note","guard.note"),
                Route(StoryEventKind.Signal,"rules.read","rules.read","rules"),
                Route(StoryEventKind.CctvViewed,"security.monitors","cctv.fault","cctv"),
                Route(StoryEventKind.CircuitChanged,"CCTV Cameras","cctv.fixed","camera.on","on"),
                Route(StoryEventKind.ItemCollected,"Stairwell","key.stairs","keys"),
                Route(StoryEventKind.IncorrectInteraction,"","stairs.locked","keys","Stairwell"),
                Route(StoryEventKind.IncorrectInteraction,"","stairs.locked","patrol2","Stairwell"),
                Route(StoryEventKind.Signal,"light.fault.approached","light.fault","patrol4"),
                Route(StoryEventKind.IncorrectInteraction,"shift.exit","late.exit"),
                Route(StoryEventKind.IncorrectInteraction,"desk.telephone","phone.quiet",value:"quiet"),
                Route(StoryEventKind.AudioCompleted,"door.slam.done","slam.reaction","slam"),
                Route(StoryEventKind.Signal,"report.submitted","shift.done","report"),
                Route(StoryEventKind.AreaEntered,"Alley","alley.home","leave"),
                Route(StoryEventKind.AudioCompleted,"alley.voice.done","alley.po","alley.voice")
            };
            EditorUtility.SetDirty(library);
        }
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
