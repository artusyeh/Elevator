using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    const string NightTwoAssets = "Assets/Narrative/Resources/Night 2/";
    const string NightTwoDialoguePath = "Assets/Narrative/Night 2 Dialogue.asset";

    [Serializable] sealed class NightTwoMaterialColors
    {
        public Entry[] materials;
        [Serializable] public sealed class Entry
        {
            public string name;
            public float r,g,b,metallic,roughness;
        }
    }

    [MenuItem("Horror Game/Narrative/Refresh Night 2 Content")]
    public static void AuthorNightTwo()
    {
        var night=StoryAsset<NightDefinition>(StoryResources+"Night 2.asset");
        var work=StoryAsset<PhoneManagementData>(StoryResources+"Night 2 Work.asset");
        var dialogue=StoryAsset<DialogueLibrary>(NightTwoDialoguePath);
        var environment=StoryAsset<DailyEnvironmentProfile>(StoryResources+"Night 2 Environment.asset");
        var board=StoryAsset<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 2 Whiteboard.asset");
        var horror=StoryAsset<HorrorProfile>(StoryResources+"Night 2 Encounters.asset");

        night.nightNumber=2;
        night.title="Something Is Following You";
        night.protagonist="Aki";
        night.date="2017-11-14";
        night.startSeconds=21*3600+50*60;
        night.startingBattery=100;
        night.openingLines=new[]{"Alright. Night two.","Hopefully tonight goes a little smoother."};
        night.history=Array.Empty<PhoneStoryMessage>();
        night.approachSignal="";
        night.approachMessages=Array.Empty<PhoneStoryMessage>();
        night.management=work;
        night.dialogue=dialogue;
        night.environment=environment;
        night.horror=horror;
        night.workBeatId="work";
        night.workEncounters=Array.Empty<WorkEncounter>();
        night.unattendedOfficeLift=false;
        night.managementNoticeTitle="Day crew handover";
        night.managementNotice="The latch at 201 and the second-floor lights need checking. See the laundry complaint under Maintenance.";

        AuthorNightTwoWork(work);
        AuthorNightTwoDialogue(dialogue);
        AuthorNightTwoBoard(board);
        environment.phases=new[]{new DailyEnvironmentProfile.Phase{board=board,props=new[]
        {
            new DailyEnvironmentProfile.PropChange{propId="supervisor.screwdriver",visibility=DailyEnvironmentProfile.Visibility.Hide}
        }}};
        AuthorNightTwoHorror(horror);
        ImportNightTwoModels();
        night.beats=new[]
        {
            Beat("arrival","Return to Aoba Apartments","Follow the alley to the apartment entrance.",
                new[]{Condition(StoryEventKind.AreaEntered,"Apartment")}),
            Beat("begin","Start your shift","Check the handover board. The office key is in the utility room. Sign in through Apartment Management once inside.",
                new[]{Condition(StoryEventKind.Signal,"shift.begin")},
                new[]{Action(NarrativeActionKind.Message,"Supervisor","Evening. A couple of follow-ups from yesterday."),
                    Action(NarrativeActionKind.Message,"Supervisor","The second-floor lights still need checking. Someone in 201 also reported a problem with their door latch."),
                    Action(NarrativeActionKind.Message,"Supervisor","There's another complaint about the washing machine on the third floor. Take a look when you get a chance."),
                    Action(NarrativeActionKind.Dialogue,"n2.arrival")}),
            Beat("work","Check the building","Your assignments are in Apartment Management. Use the lift or pick up the stairs key from the office.",
                new[]{Condition(StoryEventKind.Signal,NightDefinition.WorkCompleteSignal),
                    Condition(StoryEventKind.Signal,"horror.finished.n2.laundry")},
                new[]{Action(NarrativeActionKind.SetTime,number:22*3600)}),
            Beat("return","Head back to the security office","Finish up on the first floor.",
                new[]{Condition(StoryEventKind.AreaEntered,"office.zone",current:true)}),
            Beat("closeout","Finish the paperwork","Record any visitor departures and return borrowed keys. The report will be ready in the office.",
                new[]{Condition(StoryEventKind.Signal,"n2.closeout.ready")}),
            Beat("report","Submit your report","Use Records in Apartment Management or the report at the security desk.",
                new[]{Condition(StoryEventKind.Signal,"report.submitted")},
                new[]{Action(NarrativeActionKind.SetFlag,"n2.report.available",value:true),
                    Action(NarrativeActionKind.TaskStatus,"n2.report","InProgress")},
                new[]{Action(NarrativeActionKind.TaskStatus,"n2.report","Completed")}),
            Beat("leave","","",new[]{Condition(StoryEventKind.AreaEntered,"Alley")},
                new[]{Action(NarrativeActionKind.SetFlag,"leave.allowed",value:true),
                    Action(NarrativeActionKind.SetTime,number:30*3600),
                    Action(NarrativeActionKind.Message,"Supervisor","Good work tonight. I've received your report."),
                    Action(NarrativeActionKind.Message,"Supervisor","You're free to leave."),
                    Action(NarrativeActionKind.Dialogue,"n2.finally")}),
            Beat("home","","",new[]{Condition(StoryEventKind.AreaEntered,"alley.exit")})
        };
        for(int i=0;i<night.beats.Length;i++)
        {
            var beat=night.beats[i];
            beat.nextStepId=i+1<night.beats.Length?night.beats[i+1].id:"";
            beat.scene=beat.id is "arrival" or "home" ? "Alley" : "Apartment";
            beat.spawnBinding=beat.id=="arrival" ? "spawn.alley" : beat.id=="home" ? "spawn.voice" : "spawn.office";
        }
        foreach(var asset in new UnityEngine.Object[]{night,work,dialogue,environment,board,horror})
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }

    static void AuthorNightTwoWork(PhoneManagementData data)
    {
        WorkRequirement SignalCheck(string id,string signal)=>CheckWork(id,Condition(StoryEventKind.Signal,signal));
        data.assignments=new[]
        {
            Job("n2.latch","Repair the latch in 201","2F · Room 201","Mrs. Sato says the latch clicks but the door comes open. Speak to her, inspect the latch, then tighten it with the screwdriver from the utility room.",
                "N2-201","Mrs. Sato",new[]{SignalCheck("inspect","n2.latch.inspect"),SignalCheck("repair","n2.latch.fixed")},
                new[]{Action(NarrativeActionKind.MaintenanceStatus,"N2-201","Resolved"),
                    Action(NarrativeActionKind.Record,"Room 201 latch","Tightened the loose strike plate and checked that the latch catches.")}),
            Job("n2.lights","Check the second-floor lights","2F · Middle of the corridor","Check the fluorescent fixture in the middle of the corridor. Day staff want to know whether it still flickers after dark.",
                "N2-LIGHTS","Day shift",new[]{SignalCheck("inspect","n2.light2.checked")},
                new[]{Action(NarrativeActionKind.MaintenanceStatus,"N2-LIGHTS","Inspected")}),
            Job("n2.laundry","Investigate the washing machine","3F · Room 306","Take the Room 306 key from the office key board. Inspect the washer and disconnect it if it sounds unsafe.",
                "N2-306","Resident complaint",new[]{SignalCheck("inspect","n2.washer.checked"),SignalCheck("unplug","n2.washer.unplugged")},
                new[]{Action(NarrativeActionKind.MaintenanceStatus,"N2-306","Isolated"),
                    Action(NarrativeActionKind.Record,"Room 306 washing machine","Inspected the machine and disconnected its plug.")}),
            Job("n2.protection","Check the salt and paper charms","2F · Room 201 doorway","Check the salt line and paper charm at Mrs. Sato's door once the latch is repaired. Leave the arrangement in place.",
                "N2-PROTECT","Night handover",new[]{SignalCheck("salt","n2.salt.checked"),SignalCheck("paper","n2.charm.checked")},
                Array.Empty<NarrativeAction>()),
            Job("n2.patrol","Patrol the residential floors","2F–6F · Corridors","Walk through the corridor on each residential floor and check that the shared areas are clear.",
                "","Night rounds",Enumerable.Range(2,5).Select(f=>SignalCheck("floor"+f,"n2.patrol."+f)).ToArray(),Array.Empty<NarrativeAction>()),
            Job("n2.note","Deliver Mrs. Sato's note","2F · 201 → 5F · 503","Take Mrs. Sato's folded note to Yuri. She asked that it be kept near the door.",
                "","Mrs. Sato",new[]{SignalCheck("take","n2.note.taken"),SignalCheck("deliver","n2.note.delivered")},Array.Empty<NarrativeAction>()),
            new PhoneManagementData.Assignment{id="n2.report",title="End-of-shift report",location="Security office",description="Return any borrowed keys and submit the shift report.",completionStatus=PhoneManagementData.TaskStatus.Completed}
        };
        data.assignments.First(a=>a.id=="n2.protection").prerequisiteTasks=new[]{"n2.latch"};
        data.assignments.First(a=>a.id=="n2.protection").checksInAnyOrder=true;
        data.assignments.First(a=>a.id=="n2.patrol").checksInAnyOrder=true;
        data.assignments.First(a=>a.id=="n2.note").revealSignal="n2.sato.note.offered";
        data.assignments.First(a=>a.id=="n2.report").revealSignal="n2.report.available";
        data.requests=new[]
        {
            DayReport("N2-201","15:50","Latch fails to catch","Room 201","Mrs. Sato says the latch sounds as though it closes, but she can pull the door open. Check the strike plate."),
            DayReport("N2-LIGHTS","16:25","Second-floor corridor lights","2F corridor","Following up yesterday's call. Check if the tube still cuts in and out after dark."),
            DayReport("N2-306","17:40","Washer knocking","Room 306","Someone left a message about the communal washer. It was quiet when the day staff passed by."),
            new PhoneManagementData.Request{reference="N2-502",title="Noise beside Room 503",location="5F · Room 502",status="Open",description="Yuri reported voices from the direction of the vacant apartment. Check the occupancy list before forwarding the complaint."},
            new PhoneManagementData.Request{reference="N2-TUBE",title="Broken fluorescent tube",location="5F corridor",status="Open",description="Ceiling tube blew during night rounds. Adjacent fixtures are working."}
        };
        data.records=Array.Empty<PhoneManagementData.Record>();
    }

    static void AuthorNightTwoBoard(ShiftBoardContent board)
    {
        string[] notes={
            "1. If you hear footsteps behind you during patrol, maintain your walking pace. Do not turn around, even if the footsteps begin matching your own.",
            "2. When inspecting designated rooms, check that the protective salt and paper charms are still in place. Replace them if necessary.",
            "3. Residents normally knock on the security office window three times. If you hear four knocks, do not acknowledge them.",
            "4. If someone inside the elevator asks you for the time, do not check your phone. Tell them you do not know.",
            "5. If a woman dressed in white passes the security office window, remain inside. Do not stand up to see her face.",
            "6. If a washing machine continues operating after being disconnected, do not open its lid."
        };
        var entries=new List<ShiftBoardContent.Entry>{
            new ShiftBoardContent.Entry{text="14 NOV   /   NIGHT HANDOVER",area=new Rect(45,19,1090,58),letteringSize=52,ink=ShiftBoardContent.Ink.Blue},
            new ShiftBoardContent.Entry{text="201 latch · 2F lights · Washer in 306. See Maintenance for the calls.",area=new Rect(45,83,1100,70),letteringSize=35}
        };
        for(int i=0;i<notes.Length;i++)
            entries.Add(new ShiftBoardContent.Entry{text=notes[i],area=new Rect(45,171+i*96,1105,92),letteringSize=32,
                ink=i==5?ShiftBoardContent.Ink.Blue:ShiftBoardContent.Ink.Black});
        board.entries=entries.ToArray();
    }

    static void AuthorNightTwoHorror(HorrorProfile profile)
    {
        profile.breathing=StoryAudio("Faint Breathing");
        profile.distantVocalization=StoryAudio("Distant Po");
        profile.recovery.steps=new[]{"work","return","closeout","report"};
        profile.encounters=new[]
        {
            new HorrorEncounter{night=2,id="n2.steps",step="work",completedJobs=2,requireNpcFree=true,followingFootsteps=true,footstepsAheadOnReturn=true,
                trigger=Condition(StoryEventKind.Signal,"n2.steps.begin"),
                minimumForwardDistance=6.5f,duration=8f,
                completion=Condition(StoryEventKind.Signal,"n2.steps.safe"),
                introduction=new[]{Action(NarrativeActionKind.Dialogue,"n2.steps")},
                rules=new[]{new HorrorRule{id="turn",test=HorrorRuleTest.TurnFromStart,threshold=105,penalty=HorrorPenalty.Minor,
                    onViolation=new[]{Action(NarrativeActionKind.SetFlag,"n2.steps.turned",value:true)}}}},
            new HorrorEncounter{night=2,id="n2.laundry",step="work",duration=15,requireAuthoredEnding=true,
                trigger=Condition(StoryEventKind.Signal,"n2.laundry.restart"),
                completion=Condition(StoryEventKind.Signal,"n2.laundry.exit"),
                introduction=new[]{Action(NarrativeActionKind.Dialogue,"n2.restart")},
                ending=new[]{Action(NarrativeActionKind.SetFlag,"n2.laundry.finished",value:true),
                    Action(NarrativeActionKind.MaintenanceStatus,"N2-306","Forwarded"),
                    Action(NarrativeActionKind.Record,"Room 306 follow-up","The machine ran again after I unplugged it. Leave it disconnected and send a technician.")},
                rules=new[]{new HorrorRule{id="open-lid",test=HorrorRuleTest.OpenDoor,target="n2.washer.lid",
                    penalty=HorrorPenalty.Moderate,effect=HorrorSensoryStyle.Distortion,intensity=.36f,effectSeconds=1.7f}}}
        };
    }

    static void ImportNightTwoModels()
    {
        var folder=NightTwoAssets+"Materials";
        var colorSource=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Narrative/Editor/NightTwoMaterialColors.json");
        var sourceColors=JsonUtility.FromJson<NightTwoMaterialColors>(colorSource.text).materials;
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(NightTwoAssets.TrimEnd('/'),"Materials");
        foreach(string name in new[]{"Cat","Sato","Yuri","Bag"})
        {
            string path=NightTwoAssets+name+".fbx";
            if(AssetImporter.GetAtPath(path) is not ModelImporter importer)continue;
            bool rigged=name!="Bag";
            importer.animationType=rigged?ModelImporterAnimationType.Legacy:ModelImporterAnimationType.None;
            importer.importAnimation=rigged;
            importer.materialLocation=ModelImporterMaterialLocation.InPrefab;
            importer.importCameras=false;
            importer.importLights=false;
            importer.SaveAndReimport();
            if(rigged)
            {
                var clips=importer.defaultClipAnimations;
                foreach(var clip in clips)
                {
                    bool looping=new[]{"Idle","Walk","Trot","Run","Sit"}.Any(suffix=>clip.name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase));
                    clip.loopTime=looping;
                    clip.wrapMode=looping?WrapMode.Loop:WrapMode.Once;
                }
                importer.clipAnimations=clips;
            }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var materials=prefab.GetComponentsInChildren<Renderer>(true).SelectMany(renderer=>renderer.sharedMaterials)
                .Where(material=>material!=null).Distinct().ToArray();
            foreach(var source in materials)
            {
                string materialName=new string(source.name.Select(c=>char.IsLetterOrDigit(c)?c:'_').ToArray());
                string sourcePath=AssetDatabase.GetAssetPath(source);
                bool reused=sourcePath.StartsWith(folder+"/",StringComparison.Ordinal);
                if(reused&&materialName.StartsWith(name+"_",StringComparison.Ordinal))
                    materialName=materialName.Substring(name.Length+1);
                string destination=reused?sourcePath:folder+"/"+name+" "+materialName+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(destination);
                if(material==null)
                {
                    material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material,destination);
                }
                string key=name+" "+materialName;
                var color=Array.Find(sourceColors,entry=>entry.name==key);
                Color tint=color!=null?new Color(color.r,color.g,color.b).gamma:source.color;
                bool catFur=name=="Cat"&&materialName=="Fur";
                material.shader=Shader.Find(catFur?"The Elevator/Cat Coat":"Universal Render Pipeline/Lit");
                material.SetColor("_BaseColor",catFur?Color.white:tint);
                material.SetFloat("_Smoothness",color==null?.27f:1-color.roughness);
                if(!catFur)material.SetFloat("_Metallic",color?.metallic??0);
                string texturePrefix=NightTwoAssets+"Textures/"+key;
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePrefix+" Albedo.png");
                if(texture==null)texture=source.mainTexture as Texture2D;
                if(texture!=null)material.SetTexture("_BaseMap",texture);
                string normalPath=texturePrefix+" Normal.png";
                if(AssetImporter.GetAtPath(normalPath) is TextureImporter normalImporter)
                {
                    if(normalImporter.textureType!=TextureImporterType.NormalMap)
                    {
                        normalImporter.textureType=TextureImporterType.NormalMap;
                        normalImporter.SaveAndReimport();
                    }
                    material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                    material.SetFloat("_BumpScale",.8f);
                    material.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
                if(!reused)importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),source.name),material);
            }
            importer.SaveAndReimport();
        }
    }

    static void AuthorNightTwoDialogue(DialogueLibrary data)
    {
        DialogueLine L(string speaker,string text,float seconds=0)=>new DialogueLine{speaker=speaker,text=text,seconds=seconds,pauseAfter=.15f};
        DialogueResponse R(string id,string label,string who,string reply)=>new DialogueResponse{id=id,label=label,lines=new[]{L("Aki",label),L(who,reply)}};
        DialogueEntry E(string id,params DialogueLine[] lines)=>new DialogueEntry{id=id,category=DialogueCategory.Context,priority=16,leaveDistance=3.5f,lines=lines};
        DialogueEntry C(string id,DialogueLine[] opening,DialogueResponse[] choices,DialogueLine[] ending,float seconds=6)=>new DialogueEntry{
            id=id,category=DialogueCategory.Narrative,priority=18,leaveDistance=3.6f,lines=opening,
            response=new DialogueResponsePrompt{seconds=seconds,choices=choices,ending=ending}};
        var s="Mrs. Sato";var y="Yuri";
        var entries=new[]
        {
            E("n2.arrival",L("Aki","Great. More broken stuff.")),
            E("n2.cat",L("Aki","Shit... just a cat.")),E("n2.cat.watch",L("Aki","What are you looking at?")),
            E("n2.vending",L("Aki","Huh. Free drink?")),
            C("n2.sato.first",new[]{L(s,"Oh. You're the new girl."),L("Aki","Yeah. I'm here about the door latch."),L(s,"They didn't tell me the other one was leaving.")},
                new[]{R("previous","What happened to the previous guard?",s,"I don't know, dear. His things were still here, though."),
                    R("told","I wasn't told much about him.",s,"I suppose they wouldn't tell you much."),
                    R("latch","Let me take a look at your door.",s,"Of course. Sorry to keep you.")},Array.Empty<DialogueLine>()),
            E("n2.sato.paper",L("Aki","What's all this for?"),L(s,"Just leave them where they are, dear."),L("Aki","The paper too?"),
                L(s,"Especially the paper."),L("Aki","Is this some kind of religious thing?"),L(s,"Something like that.")),
            E("n2.sato.loose",L("Aki","Everything alright?"),L(s,"Yes. Just make sure they stay there.")),
            E("n2.extinguisher",L("Aki","Fucking hell.")),
            C("n2.yuri.lift",new[]{L(y,"Hey. You're the new security guard, right?"),L("Aki","Yeah. Second night."),L(y,"How are you liking it here?")},
                new[]{R("quiet","It's alright. Pretty quiet.",y,"Yeah... quiet isn't always a good thing here."),
                    R("creepy","Honestly, it's a little creepy.",y,"Oh, thank God. I thought it was just me."),
                    R("money","I'm just here for the money.",y,"Same. You wouldn't believe how cheap my rent is.")},
                new[]{L(y,"I'm Yuri, by the way. Room 503."),L("Aki","Aki."),L(y,"Nice to meet you.")},4.5f),
            E("n2.yuri.noise",L(y,"Actually, can I ask you something?"),L("Aki","Sure."),L(y,"Does anyone live in 502?"),
                L("Aki","I don't think so. Why?"),L(y,"I keep hearing someone in there."),L(y,"Mostly late at night."),
                L("Aki","Could be coming from another floor."),L(y,"Yeah. Probably.")),
            C("n2.yuri.time",new[]{L(y,"Oh, do you know what time it is?")},
                new[]{R("unsure","Sorry, I don't know.",y,"It's alright. I'll check when I get in."),
                    R("late","Getting late, I think.",y,"Yeah. Guess I should get going.")},Array.Empty<DialogueLine>(),4),
            E("n2.yuri.clock",L("Aki","It's {time}."),L(y,"Thanks.")),
            E("n2.washer",L("Aki","Jesus!"),L("Aki","Okay. Something's definitely broken.")),
            E("n2.unplugged",L("Aki","That should do it.")),E("n2.restart",L("Aki","What the fuck?")),
            E("n2.steps",L("Aki","Someone there?"),L("Aki","Just keep walking.")),
            E("n2.sato.note",L(s,"Have you met the young woman upstairs? The one in 503?"),L("Aki","Yuri?"),L(s,"Yes. That's her."),
                L(s,"Could you give her something for me?"),L("Aki","Sure. What is it?"),L(s,"Just tell her to keep it near her door.")),
            E("n2.yuri.note",L(y,"Oh. From Mrs. Sato?"),L("Aki","Yeah. She said to keep it near your door."),L(y,"She's always giving me these things."),
                L("Aki","Do you know what they're for?"),L(y,"Not really. I think she worries too much."),L(y,"Tell her I said thanks, though.")),
            E("n2.tube",L("Aki","Goddammit!")),
            E("n2.window",L("Aki","Jesus fucking Christ!"),L("Aki","What the hell was that?")),
            E("n2.po",L("Aki","There it is again...")),E("n2.finally",L("Aki","Finally."))
        };
        var resident=data.Find("resident.knock.601");
        data.entries=resident==null?entries:entries.Concat(new[]{resident}).ToArray();
        data.routes=Array.Empty<DialogueRoute>();
    }
}
