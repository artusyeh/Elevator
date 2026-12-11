using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ApartmentBuilder
{
    const string NpcAssets="Assets/Narrative/Characters/";
    [Serializable]sealed class NpcSourceManifest { public NpcSourceMaterial[] materials; }
    [Serializable]sealed class NpcSourceMaterial
    {
        public string character,name,albedo,normal;
        public float[] factor;
        public float metallic,roughness;
    }

    [MenuItem("Horror Game/Narrative/Install Visitor Encounters")]
    public static void InstallVisitorEncounters()
    {
        InstallSecurityDesk();
        var scene=SceneManager.GetSceneByPath(ApartmentScene);
        bool openHere=!scene.isLoaded;
        if(openHere)scene=EditorSceneManager.OpenScene(ApartmentScene,OpenSceneMode.Additive);
        try
        {
            var roots=scene.GetRootGameObjects();
            var apt=roots.Single(item=>item.name=="Apartment").transform;
            var lobby=apt.Find("Ground Floor/Lobby");
            var desk=apt.GetComponentInChildren<OfficeDeskDuty>();
            if(desk.GetComponent<DeskNpcEncounter>()!=null)return;
            var nakamura=MakeNpcPrefab("Nakamura");
            var ito=MakeNpcPrefab("Ito");
            ApplyNpcSourceTextures();
            var encounters=desk.gameObject.AddComponent<DeskNpcEncounter>();
            encounters.desk=desk;
            encounters.cctv=roots.SelectMany(root=>root.GetComponentsInChildren<CctvSystem>(true)).First();
            encounters.areaZones=roots.SelectMany(root=>root.GetComponentsInChildren<NarrativeSignalZone>(true)).ToArray();
            var entry=roots.Single(root=>root.name=="Aoba Exterior").transform.Find("Entrance Door");
            encounters.entrance=MakeNpcEntrance(lobby,entry);
            var waypoints=G("Visitor Routes",lobby);
            var outside=Mark(waypoints,"Outside approach",-.62f,-1.34f);
            var threshold=Mark(waypoints,"Left entrance lane",-.62f,.74f);
            var lobbyTurn=Mark(waypoints,"Lobby approach",-.73f,2.30f);
            var lobbyNorth=Mark(waypoints,"North of reception",-.66f,4.60f);
            var north=Mark(waypoints,"Mailboxes aisle",.28f,6.48f);
            var turn=Mark(waypoints,"Elevator corridor",.79f,8.66f);
            var lift=Mark(waypoints,"Waiting by first-floor elevator",1.73f,10.73f);
            encounters.entryRoute=new[]{outside,threshold,lobbyTurn,desk.visitorWindowMark};
            encounters.elevatorRoute=new[]{lobbyNorth,north,turn,lift};
            encounters.exitRoute=new[]{turn,north,lobbyNorth,lobbyTurn,threshold,outside,desk.futureEntranceBuffer};
            encounters.knockPoint=G("Glass knock position",lobby);
            encounters.knockPoint.position=new Vector3(-2.035f,1.44f,3.51f);
            encounters.glassSound=DeskSound(encounters.knockPoint,"Window Knock",7,.70f);
            encounters.scenarios=new[]
            {
                new DeskNpcEncounter.Scenario
                {
                    visit=new OfficeVisit{id="nakamura",kind=OfficeVisitorKind.Resident,name="Mr. Nakamura",destination="601",purpose="Returning home"},
                    prefab=nakamura,knocks=3,
                    modelCredit="Businessman with Briefcase, vinish.dev / CC BY 4.0",
                    conversation=OfficeConversation("reception.nakamura",
                        Line("Evening. You're the new guard, right?",2.6f,.16f,"Nakamura"),
                        Line("Yeah. First night.",1.6f,.15f,"Aki"),
                        Line("I'm in 601. You'll see me coming in late most nights.",2.45f,.18f,"Nakamura"),
                        Line("Right. Good to meet you.",1.45f,.15f,"Aki"),
                        Line("Night, then.",1.95f,0,"Nakamura"))
                },
                new DeskNpcEncounter.Scenario
                {
                    visit=new OfficeVisit{id="ito",kind=OfficeVisitorKind.Delivery,name="Ito",destination="404",purpose="Food delivery"},
                    prefab=ito,
                    modelCredit="Man with Backpack, vinish.dev / CC BY 4.0, backpack recoloured",
                    conversation=OfficeConversation("reception.ito",
                        Line("Hey, delivery for 404.",1.95f,.12f,"Ito"),
                        Line("Can I get your name?",1.60f,.1f,"Aki"),
                        Line("Ito.",.95f,.15f,"Ito"),
                        Line("Alright. One second.",1.6f,0,"Aki"))
                }
            };
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Nakamura and Ito assembled with reception routes and authored conversations.");
        }
        finally{if(openHere)EditorSceneManager.CloseScene(scene,true);}
    }

    static DialogueEntry OfficeConversation(string id,params DialogueLine[] lines)=>
        new DialogueEntry{id=id,category=DialogueCategory.Narrative,priority=21,mandatory=true,lines=lines};

    [MenuItem("Horror Game/Narrative/Update Returning Visitors")]
    public static void UpdateReturningVisitors()
    {
        var scene=SceneManager.GetSceneByPath(ApartmentScene);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(ApartmentScene,OpenSceneMode.Additive);
        try
        {
            var encounters=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<DeskNpcEncounter>(true)).Single();
            var resident=encounters.scenarios.Single(s=>s.night==1&&s.visit.id=="nakamura");
            var delivery=encounters.scenarios.Single(s=>s.night==1&&s.visit.id=="ito");
            var visits=encounters.scenarios.Where(s=>s.night==1||s.visit.id is not ("nakamura" or "ito")).ToList();
            for(int night=2;night<=7;night++)
            {
                var returning=RepeatVisit(resident,night);
                returning.conversation=OfficeConversation("reception.nakamura.n"+night,NakamuraLines(night));
                if(night==3)
                {
                    returning.observationSignal="n3.alley.witnessed";
                    returning.conversationAfterObservation=OfficeConversation("reception.nakamura.n3.sighting",
                        Line("Evening.",1.1f,.18f,"Nakamura"),
                        Line("Hey... did you see a woman outside? White dress, really tall?",3.4f,.25f,"Aki"),
                        Line("No. Where?",1.3f,.2f,"Nakamura"),
                        Line("Across the junction. I only saw her for a second.",2.65f,.22f,"Aki"),
                        Line("Sorry. Didn't see anyone.",1.9f,.22f,"Nakamura"),
                        Line("...Okay. Never mind.",1.65f,0,"Aki"));
                }
                visits.Add(returning);
            }
            foreach(int night in new[]{2,4})
            {
                var returning=RepeatVisit(delivery,night);
                if(night==4)returning.minimumCompletedJobs=5;
                returning.conversation=OfficeConversation("reception.ito.n"+night,night==4?new[]{
                    Line("Evening. Another delivery for 404.",2.2f,.18f,"Ito"),
                    Line("You're still delivering in this weather?",2.35f,.22f,"Aki"),
                    Line("Last one. My socks are soaked.",2.1f,.18f,"Ito"),
                    Line("I'll sign you in. Mind the wet floor.",2.25f,0,"Aki")}:new[]{
                    Line("Hi again. Food for 404.",1.9f,.16f,"Ito"),
                    Line("Ito, right?",1.35f,.16f,"Aki"),
                    Line("That's me.",1.1f,.16f,"Ito"),
                    Line("One second. I still need to put you in the book.",2.6f,0,"Aki")});
                returning.escortRequest=new DialogueEntry{id="ito.escort.n"+night,category=DialogueCategory.Narrative,priority=15,
                    lines=new[]{Line("Fourth floor, same as last time?",2.0f,.14f,"Ito"),Line("Yeah. Room 404.",1.45f,0,"Aki")}};
                returning.rideConversation=new DialogueEntry{id="ito.elevator.n"+night,category=DialogueCategory.Narrative,priority=16,
                    lines=night==4?new[]{Line("Has it been raining all evening?",2.0f,.18f,"Aki"),
                        Line("Since before dinner. Nearly lost my bike on the corner.",2.8f,.22f,"Ito"),
                        Line("Take it easy on the way back.",1.9f,0,"Aki")}:new[]{
                        Line("Busy tonight?",1.3f,.16f,"Aki"),Line("Not really. Just waiting around between orders.",2.4f,.18f,"Ito"),
                        Line("Sounds familiar.",1.3f,0,"Aki")}};
                visits.Add(returning);
            }
            encounters.scenarios=visits.OrderBy(s=>s.night).ThenBy(s=>s.minimumCompletedJobs).ToArray();
            EditorUtility.SetDirty(encounters);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
    }

    static DeskNpcEncounter.Scenario RepeatVisit(DeskNpcEncounter.Scenario source,int night)=>new()
    {
        night=night,workStep=source.workStep,minimumCompletedJobs=source.minimumCompletedJobs,
        playerArea=source.playerArea,queueAutomatically=true,knocks=source.knocks,modelCredit=source.modelCredit,
        visit=new OfficeVisit{id=source.visit.id,kind=source.visit.kind,name=source.visit.name,
            destination=source.visit.destination,purpose=source.visit.purpose},
        prefab=source.prefab,destinationFloor=source.destinationFloor,roomRoute=source.roomRoute,
        home=source.home,inside=source.inside
    };

    static DialogueLine[] NakamuraLines(int night)=>night switch
    {
        2=>new[]{Line("Evening. Back again.",1.65f,.15f,"Nakamura"),Line("Late one?",1.15f,.16f,"Aki"),
            Line("Always. I'm going straight to bed.",2.05f,.16f,"Nakamura"),Line("Good night.",1.1f,0,"Aki")},
        3=>new[]{Line("Evening.",1.1f,.15f,"Nakamura"),Line("Evening. Long day?",1.55f,.18f,"Aki"),
            Line("Missed my train. Could've done without that.",2.5f,.16f,"Nakamura"),Line("Yeah. Get some rest.",1.55f,0,"Aki")},
        4=>new[]{Line("God, it's coming down out there.",2.0f,.2f,"Nakamura"),Line("You're soaked. Watch the floor by the stairs.",2.65f,.18f,"Aki"),
            Line("Thanks. Umbrella didn't do much.",2.0f,.16f,"Nakamura"),Line("Hope you've got a dry pair of shoes upstairs.",2.6f,0,"Aki")},
        5=>new[]{Line("Evening.",1.1f,.15f,"Nakamura"),Line("Heading up?",1.2f,.15f,"Aki"),
            Line("Yeah. Still haven't eaten.",1.65f,.18f,"Nakamura"),Line("Don't let me keep you.",1.6f,0,"Aki")},
        6=>new[]{Line("Evening. Keeping busy?",1.6f,.18f,"Nakamura"),Line("Enough.",1.1f,.2f,"Aki"),
            Line("Well, I'll leave you to it. Night.",2.0f,.15f,"Nakamura"),Line("Night.",1.0f,0,"Aki")},
        _=>new[]{Line("Evening.",1.1f,.16f,"Nakamura"),Line("Evening. Almost didn't hear you come in.",2.25f,.18f,"Aki"),
            Line("I'll be out of your way. Good night.",2.05f,.16f,"Nakamura"),Line("Good night.",1.1f,0,"Aki")}
    };

    static Transform Mark(Transform group,string name,float x,float z)
    {
        var mark=G(name,group);
        mark.position=new Vector3(x,.04f,z);
        return mark;
    }

    static NpcEntranceDoor MakeNpcEntrance(Transform lobby,Transform original)
    {
        var door=G("NPC Entrance Swing",lobby).gameObject.AddComponent<NpcEntranceDoor>();
        door.playerTravelCollider=original.GetComponent<Collider>();
        door.closedDoor=original.GetComponent<Renderer>();
        var glass=door.closedDoor.sharedMaterial;
        var center=door.closedDoor.bounds.center;
        var pivot=G("Left glass leaf pivot",door.transform);
        pivot.position=center+new Vector3(-1.133f,-1.12f,.001f);
        var leaf=DeskBox("Left glass leaf",pivot,new Vector3(.56f,1.12f,0),new Vector3(1.115f,2.239f,.055f),"Dirty Glass");
        leaf.GetComponent<Renderer>().sharedMaterial=glass;
        foreach(float y in new[]{.019f,2.221f})
            DeskBox("Swinging sash rail",pivot,new Vector3(.56f,y,0),new Vector3(1.118f,.038f,.062f),"Stainless Steel");
        DeskBox("Swinging sash edge",pivot,new Vector3(1.103f,1.12f,0),new Vector3(.031f,2.239f,.064f),"Stainless Steel");
        var fixedLeaf=DeskBox("Fixed right glass panel",door.transform,center+new Vector3(.574f,0,0),
            new Vector3(1.146f,2.239f,.06f),"Dirty Glass");
        fixedLeaf.GetComponent<Renderer>().sharedMaterial=glass;
        door.movingPane=pivot;
        door.fixedPane=fixedLeaf.gameObject;
        pivot.gameObject.SetActive(false);
        fixedLeaf.gameObject.SetActive(false);
        return door;
    }

    static NarrativeActor MakeNpcPrefab(string character)
    {
        string prefabPath=NpcAssets+character+" Visitor.prefab";
        var existing=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if(existing!=null)return existing.GetComponent<NarrativeActor>();

        string modelPath=NpcAssets+character+".fbx";
        var importer=(ModelImporter)AssetImporter.GetAtPath(modelPath);
        if(importer==null)throw new InvalidOperationException("Character source is missing: "+modelPath);
        importer.importCameras=false;
        importer.importLights=false;
        importer.animationType=ModelImporterAnimationType.Generic;
        importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation=true;
        var clipSettings=importer.defaultClipAnimations;
        foreach(var clip in clipSettings)
            clip.loopTime=clip.name.EndsWith("Idle",StringComparison.OrdinalIgnoreCase)||
                clip.name.EndsWith("Walk",StringComparison.OrdinalIgnoreCase);
        importer.clipAnimations=clipSettings;
        importer.SaveAndReimport();
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var clips=AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(clip=>!clip.name.StartsWith("__")).ToArray();
        var idle=clips.Single(clip=>clip.name.EndsWith("Idle",StringComparison.OrdinalIgnoreCase));
        var walk=clips.Single(clip=>clip.name.EndsWith("Walk",StringComparison.OrdinalIgnoreCase));
        var controller=AnimatorController.CreateAnimatorControllerAtPath(NpcAssets+character+" Motion.controller");
        controller.AddParameter("Speed",AnimatorControllerParameterType.Float);
        var machine=controller.layers[0].stateMachine;
        var waiting=machine.AddState("Idle");
        waiting.motion=idle;
        machine.defaultState=waiting;
        var moving=machine.AddState("Walk");
        moving.motion=walk;
        WalkTransition(waiting,moving,AnimatorConditionMode.Greater);
        WalkTransition(moving,waiting,AnimatorConditionMode.Less);

        var root=new GameObject(character+" Visitor");
        try
        {
            var actor=root.AddComponent<NarrativeActor>();
            var body=root.GetComponent<CharacterController>();
            body.height=1.77f;
            body.center=new Vector3(0,.886f,0);
            body.radius=.215f;
            body.stepOffset=.16f;
            body.minMoveDistance=0;
            actor.speed=1.11f;
            actor.turnSpeed=230;
            actor.arrivedSignal="";
            actor.model=(GameObject)PrefabUtility.InstantiatePrefab(model);
            actor.model.transform.SetParent(root.transform,false);
            actor.animator=actor.model.GetComponent<Animator>()??actor.model.AddComponent<Animator>();
            actor.animator.runtimeAnimatorController=controller;
            actor.animator.applyRootMotion=false;
            actor.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            AlignNpcFeet(actor);
            foreach(var render in actor.model.GetComponentsInChildren<SkinnedMeshRenderer>())
                render.sharedMaterials=render.sharedMaterials.Select(material=>NpcLitMaterial(character,material)).ToArray();
            return PrefabUtility.SaveAsPrefabAsset(root,prefabPath).GetComponent<NarrativeActor>();
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    static void AlignNpcFeet(NarrativeActor actor)
    {
        actor.model.transform.localPosition=Vector3.zero;
        float minimum=actor.model.GetComponentsInChildren<SkinnedMeshRenderer>().Min(renderer=>renderer.bounds.min.y);
        actor.model.transform.localPosition=Vector3.down*(minimum-actor.transform.position.y);
    }

    public static void AlignVisitorPrefabs()
    {
        foreach(string character in new[]{"Nakamura","Ito"})
        {
            string path=NpcAssets+character+" Visitor.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                AlignNpcFeet(root.GetComponent<NarrativeActor>());
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
    }

    static void WalkTransition(AnimatorState from,AnimatorState to,AnimatorConditionMode mode)
    {
        var transition=from.AddTransition(to);
        transition.hasExitTime=false;
        transition.hasFixedDuration=true;
        transition.duration=.14f;
        transition.AddCondition(mode,.12f,"Speed");
    }

    static Material NpcLitMaterial(string character,Material source)
    {
        if(source==null)return null;
        string folder=NpcAssets+"Materials";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(NpcAssets.TrimEnd('/'),"Materials");
        string path=folder+"/"+character+" "+source.name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat!=null)return mat;
        mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if(source.HasProperty("_Color"))mat.SetColor("_BaseColor",source.color);
        if(source.mainTexture!=null)mat.SetTexture("_BaseMap",source.mainTexture);
        mat.SetFloat("_Smoothness",.28f);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    public static void ApplyNpcSourceTextures()
    {
        var json=AssetDatabase.LoadAssetAtPath<TextAsset>(NpcAssets+"Source Materials.json");
        var manifest=JsonUtility.FromJson<NpcSourceManifest>(json.text);
        foreach(var item in manifest.materials)
        {
            var mat=AssetDatabase.LoadAssetAtPath<Material>(NpcAssets+"Materials/"+item.character+" "+item.name+".mat");
            if(mat==null)continue;
            var c=item.factor;
            mat.SetColor("_BaseColor",new Color(c[0],c[1],c[2],c[3]).gamma);
            mat.SetFloat("_Smoothness",1-item.roughness);
            mat.SetFloat("_Metallic",item.metallic);
            mat.SetFloat("_AlphaClip",0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue=-1;
            if(!string.IsNullOrEmpty(item.albedo))
                mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(item.albedo));
            if(!string.IsNullOrEmpty(item.normal))
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(item.normal);
                if(importer.textureType!=TextureImporterType.NormalMap)
                {
                    importer.textureType=TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(item.normal));
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }
}
