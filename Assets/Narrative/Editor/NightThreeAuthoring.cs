using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    const string ThirdNightPath="Assets/Narrative/Resources/Night 3/";

    [MenuItem("Horror Game/Narrative/Refresh Night 3 Content")]
    public static void AuthorNightThree()
    {
        var night=StoryAsset<NightDefinition>(StoryResources+"Night 3.asset");
        var board=StoryAsset<ShiftBoardContent>("Assets/Narrative/Whiteboard/Night 3 Whiteboard.asset");
        var work=StoryAsset<PhoneManagementData>(StoryResources+"Night 3 Work.asset");
        var world=StoryAsset<DailyEnvironmentProfile>(StoryResources+"Night 3 Environment.asset");
        var dialogue=StoryAsset<DialogueLibrary>("Assets/Narrative/Night 3 Dialogue.asset");
        var horror=StoryAsset<HorrorProfile>(StoryResources+"Night 3 Encounters.asset");
        var media=StoryAsset<NightThreeAssets>(ThirdNightPath+"Media.asset");
        night.nightNumber=3;
        night.date="2017-11-15";
        night.title="The Building Is Watching";
        night.protagonist="Aki";
        night.openingLines=new[]{"Third night already.","Four more after this. I can do that."};
        night.startSeconds=21*3600+50*60;
        night.startingBattery=100;
        night.history=Array.Empty<PhoneStoryMessage>();
        night.approachSignal="";
        night.approachMessages=Array.Empty<PhoneStoryMessage>();
        night.management=work;
        night.environment=world;
        night.dialogue=dialogue;
        night.horror=horror;
        night.workBeatId="work";
        night.workEncounters=Array.Empty<WorkEncounter>();
        night.unattendedOfficeLift=false;
        night.managementNoticeTitle="Day crew handover";
        night.managementNotice="Noise complaint in 404. Check the cameras and take the former guard's jacket, mug and notebook up to 602.";
        world.phases=new[]{new DailyEnvironmentProfile.Phase{board=board,props=new[]{
            new DailyEnvironmentProfile.PropChange{propId="supervisor.screwdriver",visibility=DailyEnvironmentProfile.Visibility.Hide}}}};
        AuthorThirdNightBoard(board);
        AuthorThirdNightJobs(work);
        AuthorThirdNightDialogue(dialogue);
        AuthorThirdNightRules(horror);
        AuthorThirdNightMedia(media);
        night.beats=new[]
        {
            Beat("arrival","Return to Aoba Apartments","Follow the alley to the apartment entrance.",new[]{Condition(StoryEventKind.AreaEntered,"Apartment")}),
            Beat("begin","Start your shift","Check the handover and sign in from the office. The office key is in the utility room.",
                new[]{Condition(StoryEventKind.Signal,"shift.begin")},
                new[]{Action(NarrativeActionKind.Message,"Supervisor","Evening. We've had another noise complaint from the fourth floor."),
                    Action(NarrativeActionKind.Message,"Supervisor","Check with the residents in 404 when you have time."),
                    Action(NarrativeActionKind.Message,"Supervisor","Also, a couple of the surveillance feeds have been acting up."),
                    Action(NarrativeActionKind.Message,"Supervisor","Could you move some of the previous guard's belongings into the storage room on six?"),
                    Action(NarrativeActionKind.Dialogue,"n3.handover")}),
            Beat("work","Check the building","Your work is listed in Apartment Management.",new[]{Condition(StoryEventKind.Signal,NightDefinition.WorkCompleteSignal)},
                new[]{Action(NarrativeActionKind.SetTime,number:22*3600)}),
            Beat("return","Return to the office","Finish the shift paperwork on the first floor.",new[]{Condition(StoryEventKind.AreaEntered,"office.zone",current:true)}),
            Beat("closeout","Finish the paperwork","Return borrowed keys and record any remaining departures.",new[]{Condition(StoryEventKind.Signal,"n3.closeout.ready")}),
            Beat("report","Submit your report","Use Records in Apartment Management or the report at the desk.",new[]{Condition(StoryEventKind.Signal,"report.submitted")},
                new[]{Action(NarrativeActionKind.SetFlag,"n3.report.ready",value:true),Action(NarrativeActionKind.TaskStatus,"n3.report","InProgress")},
                new[]{Action(NarrativeActionKind.TaskStatus,"n3.report","Completed")}),
            Beat("leave","","",new[]{Condition(StoryEventKind.AreaEntered,"Alley")},new[]{Action(NarrativeActionKind.SetFlag,"leave.allowed",value:true),
                    Action(NarrativeActionKind.SetTime,number:30*3600),Action(NarrativeActionKind.Message,"Supervisor","That's everything for tonight."),
                    Action(NarrativeActionKind.Message,"Supervisor","Get some rest."),Action(NarrativeActionKind.Dialogue,"n3.end")}),
            Beat("home","","",new[]{Condition(StoryEventKind.AreaEntered,"alley.exit")})
        };
        for(int i=0;i<night.beats.Length;i++)
        {
            var beat=night.beats[i];
            beat.nextStepId=i+1<night.beats.Length?night.beats[i+1].id:"";
            beat.scene=beat.id is "arrival" or "home"?"Alley":"Apartment";
            beat.spawnBinding=beat.id=="arrival"?"spawn.alley":beat.id=="home"?"spawn.voice":"spawn.office";
        }
        foreach(var asset in new UnityEngine.Object[]{night,board,work,world,dialogue,horror,media})
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }

    static void AuthorThirdNightBoard(ShiftBoardContent board)
    {
        string[] rules={
            "Room 502 is vacant. Do not accept deliveries on behalf of its residents. If you hear conversation or movement inside, do not investigate.",
            "If you see a tall woman in white on CCTV, immediately switch to another channel. Do not zoom in or return to that feed until the abnormal activity has ended.",
            "If an arriving elevator produces banging sounds from inside, do not enter, even if someone is asking for help.",
            "There are no cameras inside the security office. If a monitor displays the room you are currently in, switch off that feed.",
            "There are no infants living in this building. If you hear one crying, leave the area immediately.",
            "If you find your own name in the visitor register, do not fill in a departure time.",
            "If a maintenance request has already been marked as completed before you perform it, report the discrepancy. Do not enter the room until you receive confirmation."
        };
        var header=new ShiftBoardContent.Entry{text="15 NOV   /   NIGHT HANDOVER",letteringSize=49,
            area=new Rect(45,22,1100,64),ink=ShiftBoardContent.Ink.Blue};
        board.entries=new[]{header}.Concat(rules.Select((rule,i)=>new ShiftBoardContent.Entry{
            text=(i+1)+". "+rule,area=new Rect(45,105+i*94,1100,91),letteringSize=30,tilt=i%2==0?-.19f:.22f})).ToArray();
    }

    static void AuthorThirdNightJobs(PhoneManagementData work)
    {
        PhoneManagementData.Assignment J(string id,string title,string where,string instruction,string source,params string[] signals)=>
            Job("n3."+id,title,where,instruction,"",source,signals.Select(signal=>CheckWork(signal,Condition(StoryEventKind.Signal,signal))).ToArray(),Array.Empty<NarrativeAction>());
        work.assignments=new[]
        {
            J("noise","Follow up the noise complaint","4F · Room 404","Speak with the family in 404 about the television complaint. Check in again when the corridor is quiet.","Day staff","n3.404.first","n3.404.done"),
            J("yuri","Speak with Yuri","5F · Room 503","Yuri reported more noise from the direction of the vacant flat. Speak with her; leave 502 alone.","Resident follow-up","n3.yuri.done"),
            J("protection","Check in with Mrs. Sato","2F · 201 / 5F · 503","Speak with Mrs. Sato. Inspect the salt and paper at 201, and the paper at 503.","Mrs. Sato","n3.sato.done","n3.protection.201","n3.protection.201.salt","n3.protection.503"),
            J("cctv","Inspect the CCTV faults","Security office","Check the monitors at the desk. Switch away if you see someone on the fourth-floor feed. If a monitor shows the office from an unfamiliar angle, use Switch off feed.","Day staff","n3.cctv.burst","n3.cctv.white.done","n3.cctv.office.done"),
            J("storage","Move the former guard's belongings","Security office → 6F · 602","Pack and pick up the box at the office desk. Borrow the Room 602 key. Open the gate and door, then put the box down inside 602.","Supervisor","n3.storage.packed","n3.storage.carried","n3.storage.done"),
            J("records","Review the register and maintenance records","Security office","Read the physical visitor register. A Room 502 latch inspection was filed at 02:13 under your name. Return here and select Report discrepancy.","Night handover","n3.register.seen","n3.records.reviewed","n3.records.reported"),
            J("patrol","Patrol the residential floors","2F–6F · Corridors","Walk the residential corridors and handle any outstanding visitors at reception.","Night rounds",Enumerable.Range(2,5).Select(f=>"n3.patrol."+f).ToArray()),
            new PhoneManagementData.Assignment{id="n3.report",title="End-of-shift report",location="Security office",description="Return borrowed keys, record any departures and submit the shift report.",revealSignal="n3.report.ready"}
        };
        foreach(var task in work.assignments.Where(a=>a.id is "n3.protection" or "n3.patrol"))task.checksInAnyOrder=true;
        work.requests=new[]{
            DayReport("N3-404","18:40","Noise near 404","4F · Room 404","A resident heard a television or voices down the hall. Ask the family in 404 whether it was their set."),
            DayReport("N3-502","19:05","Noise beside 503","5F · Room 502","Yuri called again. The occupancy list still shows that 502 is vacant."),
            DayReport("N3-CCTV","17:20","Intermittent camera feeds","Security office","Several displays briefly lost signal during the day shift."),
            new PhoneManagementData.Request{reference="N3-ERR",time="02:13",title="Door latch check · already completed",location="5F · Room 502",status="Completed",description="Result entered under Aki's account before inspection. Report the discrepancy to Management. Leave the room alone."}
        };
        work.records=Array.Empty<PhoneManagementData.Record>();
    }

    static void AuthorThirdNightRules(HorrorProfile profile)
    {
        HorrorRule Rule(string id,HorrorRuleTest test,string target,HorrorPenalty penalty,string cue)=>new HorrorRule{
            id=id,test=test,target=target,penalty=penalty,effect=HorrorSensoryStyle.Distortion,intensity=.39f,effectSeconds=1.35f,
            onViolation=new[]{Action(NarrativeActionKind.SetFlag,cue,value:true)}};
        HorrorEncounter E(string id,params HorrorRule[] rules)=>new HorrorEncounter{night=3,id=id,step="work",requireAuthoredEnding=true,
            trigger=Condition(StoryEventKind.Signal,id+".arm"),completion=Condition(StoryEventKind.Signal,id+".end"),rules=rules};
        var time=Rule("check-phone",HorrorRuleTest.UsePhone,"",HorrorPenalty.Moderate,"n3.time.violation");
        time.phoneTime="02:13";
        time.freezePhoneUntilEnd=true;
        time.phoneChoiceDialogue="n3.passenger";
        time.onPhoneLowered=new[]{Action(NarrativeActionKind.SetFlag,"n3.time.lowered",value:true)};
        profile.encounters=new[]{
            E("n3.infant",Rule("approach",HorrorRuleTest.Interact,"n3.infant.approach",HorrorPenalty.Moderate,"n3.infant.violation")),
            E("n3.time",time),
            E("n3.banging",Rule("enter",HorrorRuleTest.EnterArea,"n3.banging.cabin",HorrorPenalty.Major,"n3.banging.violation")),
            E("n3.white",Rule("watch",HorrorRuleTest.Interact,"n3.white.watch",HorrorPenalty.Major,"n3.white.violation"),
                Rule("zoom",HorrorRuleTest.Interact,"n3.white.zoom",HorrorPenalty.Major,"n3.white.violation"),
                Rule("return",HorrorRuleTest.Interact,"n3.white.return",HorrorPenalty.Major,"n3.white.violation")),
            E("n3.officefeed",Rule("watch",HorrorRuleTest.Interact,"n3.officefeed.watch",HorrorPenalty.Major,"n3.officefeed.violation")),
            E("n3.register",Rule("write",HorrorRuleTest.Interact,"n3.register.write",HorrorPenalty.Moderate,"n3.register.violation"))
        };
        profile.breathing=StoryAudio("Faint Breathing");
        profile.distantVocalization=StoryAudio("Distant Po");
        profile.recovery.steps=new[]{"work","return","closeout","report"};
    }

    static void AuthorThirdNightDialogue(DialogueLibrary library)
    {
        DialogueLine L(string person,string text,float seconds=0)=>new DialogueLine{speaker=person,text=text,seconds=seconds,pauseAfter=.14f};
        DialogueLine A(string text)=>L("Aki",text);
        DialogueLine Y(string text)=>L("Yuri",text);
        DialogueLine S(string text)=>L("Mrs. Sato",text);
        DialogueLine P(string text)=>L("Passenger",text);
        DialogueEntry D(string id,params DialogueLine[] lines)=>new DialogueEntry{id="n3."+id,category=DialogueCategory.Context,priority=17,leaveDistance=3.7f,lines=lines};
        DialogueResponse R(string id,string label,params DialogueLine[] lines)=>new DialogueResponse{id=id,label=label,lines=new[]{A(label)}.Concat(lines).ToArray()};
        DialogueEntry C(string id,DialogueLine[] intro,DialogueResponse[] choices,DialogueLine[] ending,float wait)
        {
            var entry=D(id,intro);entry.response=new DialogueResponsePrompt{seconds=wait,choices=choices,ending=ending};return entry;
        }

        library.entries=new[]{
            D("shutter",A("Jesus!"),A("Is someone in there?")),
            D("alley.seen",A("What the hell...?"),A("Was that a person?")),
            D("alley.empty",A("Where did she go?")),
            D("handover",A("His stuff's still here?"),A("Guess nobody's coming back for it.")),
            C("yuri",new[]{Y("Hey, Aki."),A("Hey. Long day?"),Y("Yeah. I missed the last bus again."),
                Y("Can I ask you something?"),A("Yeah. What's up?"),Y("Remember what I said about the room next door?"),
                Y("I heard someone again last night."),A("From 502?"),Y("Yeah."),Y("It sounded like my mom."),A("Your mom?"),
                Y("She doesn't even live near here."),Y("And it called me something she used to call me when I was little."),Y("Nobody here knows that.")},
                new[]{R("certain","Are you sure it was coming from that room?",Y("Yeah. I stood there for a while."),Y("I know what I heard.")),
                    R("stay","Maybe you should stay somewhere else tonight.",Y("I don't really have anywhere else to go.")),
                    R("check","Do you want me to check it out?",Y("No. Please don't."),Y("I don't think I want to know what's in there."))},
                new[]{A("Just keep your door locked, okay?"),A("Message me if anything happens."),Y("Thanks.")},6),
            D("404.first",A("Hi. Sorry to bother you. Did you have the TV on earlier?"),L("Resident, 404","The kids watched something before dinner. I turned it off hours ago."),A("Okay. I'll check the hall.")),
            D("404.followup",A("Did you hear anything out here just now?"),L("Resident, 404","No. Everyone's asleep."),A("Right. Sorry. I'll put that in the report.")),
            D("infant",A("Is that a baby?")),D("door",A("What the fuck?")),
            C("passenger",new[]{P("Excuse me."),P("Do you know what time it is?")},
                new[]{R("unknown","Sorry, I don't know.",P("I see."),P("Never mind, then.")),
                    R("why","Why? Are you waiting for someone?",P("I'm waiting for someone."),P("They're usually here by now."))},Array.Empty<DialogueLine>(),5.5f),
            D("banging",L("Voice","Hey!",.8f),L("Voice","Please!",.9f),L("Voice","Let me out!",1.35f)),
            D("impossible",A("Wait."),A("We don't have a camera in here.")),
            D("register",A("What?"),A("I didn't write this.")),
            D("discrepancy",A("I haven't even been in there. I'll send this back.")),
            D("storage",A("Who leaves all their stuff behind like this?"),A("He's torn half the pages out.")),
            D("sato.saw",S("Have you noticed anything unusual outside lately?"),A("What do you mean?"),S("A woman."),S("A very tall woman."),
                A("Actually, yeah. I saw someone on my way here."),S("Did she see you?"),A("I don't think so."),
                S("Don't go looking for her."),S("And please make sure Yuri keeps those papers near her door."),A("What's going on?"),S("Just promise me you'll check on her.")),
            D("sato.missed",S("Have you noticed anything unusual outside lately?"),A("What do you mean?"),S("A woman."),S("A very tall woman."),
                A("No. Why?"),S("Good. Let's hope it stays that way."),
                S("Don't go looking for her."),S("And please make sure Yuri keeps those papers near her door."),A("What's going on?"),S("Just promise me you'll check on her.")),
            D("window.recognized",A("Wait..."),A("That's the woman from earlier.")),
            D("window.unknown",A("Wait..."),A("Who was that?")),
            D("end",A("Yeah. I'll try."))
        };
        library.routes=Array.Empty<DialogueRoute>();
    }

    static void AuthorThirdNightMedia(NightThreeAssets media)
    {
        media.figure=AssetDatabase.LoadAssetAtPath<GameObject>(HasshakuImport.PrefabPath);
        media.infant=AssetDatabase.LoadAssetAtPath<AudioClip>(ThirdNightPath+"Infant Cry Revised.mp3");
        media.breathing=StoryAudio("Faint Breathing");
        media.impact=StoryAudio("Door Slam");
        media.knock=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Narrative/Desk Audio/Window Knock.wav");
        media.po=StoryAudio("Distant Po");
        string path=ThirdNightPath+"Passenger.fbx";
        if(AssetImporter.GetAtPath(path) is ModelImporter importer)
        {
            if(importer.animationType!=ModelImporterAnimationType.Legacy)
            {
                importer.animationType=ModelImporterAnimationType.Legacy;
                importer.importCameras=false;
                importer.importLights=false;
                importer.SaveAndReimport();
            }
            var clips=importer.defaultClipAnimations;
            foreach(var clip in clips)
            {
                clip.loopTime=true;
                clip.wrapMode=WrapMode.Loop;
            }
            importer.clipAnimations=clips;
            RemapThirdNightPassengerMaterials(importer,path);
            importer.SaveAndReimport();
            media.passenger=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
    }

    static void RemapThirdNightPassengerMaterials(ModelImporter importer,string path)
    {
        var source=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Narrative/Editor/NightThreePassengerPalette.json");
        if(source==null)return;
        var palette=JsonUtility.FromJson<NightTwoMaterialColors>(source.text);
        var folder=ThirdNightPath+"Passenger Materials";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(ThirdNightPath.TrimEnd('/'),"Passenger Materials");
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        foreach(var sourceMat in model.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct())
        {
            var swatch=palette.materials.FirstOrDefault(col=>col.name==sourceMat.name);
            if(swatch==null)continue;
            var destination=folder+"/"+swatch.name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(destination);
            if(material==null)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material,destination);
            }
            material.SetColor("_BaseColor",new Color(swatch.r,swatch.g,swatch.b).gamma);
            material.SetFloat("_Smoothness",1-swatch.roughness);
            material.SetFloat("_Metallic",swatch.metallic);
            var texPath=ThirdNightPath+"Passenger Textures/"+swatch.name;
            var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(texPath+" Albedo.png");
            if(albedo!=null)material.SetTexture("_BaseMap",albedo);
            var normal=AssetImporter.GetAtPath(texPath+" Normal.png") as TextureImporter;
            if(normal!=null)
            {
                if(normal.textureType!=TextureImporterType.NormalMap)
                {
                    normal.textureType=TextureImporterType.NormalMap;
                    normal.SaveAndReimport();
                }
                material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normal.assetPath));
                material.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),swatch.name),material);
        }
    }
}
