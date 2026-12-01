using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static partial class GamePresentationSetup
{
    const string Root="Assets/Presentation/";
    const string ThemePath=Root+"Resources/Presentation/Game Presentation.asset";
    internal const string MenuPath="Assets/Scenes/Main Menu.unity";
    const string ApartmentPath=Root+"Scenes/Menu Apartment.unity";
    const string StreetPath=Root+"Scenes/Menu Street.unity";
    const string Presence="Elevator presence";
    const float PeekDoorOpening=.347f;
    static readonly Vector3 ElevatorEye=new Vector3(.8f,1.61f,10.69f);
    static readonly Vector3 ElevatorFocus=new Vector3(3.15f,1.48f,11.28f);

    [MenuItem("Horror Game/Presentation/Install Game Presentation")]
    public static void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before installing.");
        Directory.CreateDirectory(Root+"Scenes");
        Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
        AssetDatabase.Refresh();
        var original=SceneManager.GetActiveScene();
        var theme=AssetDatabase.LoadAssetAtPath<PresentationTheme>(ThemePath);
        if(theme==null)
        {
            theme=ScriptableObject.CreateInstance<PresentationTheme>();
            theme.logo=AssetDatabase.LoadAssetAtPath<Font>(Root+"Fonts/roadrage/RoadRage-Regular.ttf");
            theme.serif=AssetDatabase.LoadAssetAtPath<Font>(Root+"Fonts/imfellenglish/IMFeENrm28P.ttf");
            theme.smallCaps=AssetDatabase.LoadAssetAtPath<Font>(Root+"Fonts/imfellenglishsc/IMFeENsc28P.ttf");
            theme.brush=Art<Texture2D>("Dry Brush.png");
            theme.shade=Art<Texture2D>("Green Fade.png");
            theme.scratch=Art<Texture2D>("Etched Scratch.png");
            theme.mixer=CreateMixer();
            theme.backgrounds=Shots();
            AssetDatabase.CreateAsset(theme,ThemePath);
        }
        CopyBackground("Apartment",ApartmentPath,true);
        CopyBackground("Alley",StreetPath,false);
        if(!File.Exists(MenuPath))
        {
            var menu=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(menu);
            var host=new GameObject("Real-time Menu Environment");
            var backdrop=host.AddComponent<MenuBackdrop>();
            backdrop.theme=theme;
            var cameraObject=new GameObject("Menu Camera",typeof(Camera),typeof(AudioListener));
            cameraObject.transform.SetParent(host.transform);
            cameraObject.tag="MainCamera";
            var camera=cameraObject.GetComponent<Camera>();
            camera.clearFlags=CameraClearFlags.Skybox;camera.farClipPlane=420;camera.nearClipPlane=.07f;
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;
            backdrop.view=camera;
            EditorSceneManager.SaveScene(menu,MenuPath);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(menu,true);
        }
        var presentationScenes=new[]{MenuPath,ApartmentPath,StreetPath};
        var other=EditorBuildSettings.scenes.Where(scene=>!presentationScenes.Contains(scene.path));
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(MenuPath,true)}.Concat(other)
            .Concat(new[]{new EditorBuildSettingsScene(ApartmentPath,true),new EditorBuildSettingsScene(StreetPath,true)}).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Main Menu installed as the startup scene with isolated scene copies.");
    }
    static T Art<T>(string name) where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(Root+"Art/"+name);

    static MenuShot[] Shots()=>new[]
    {
        new MenuShot{id="elevator",scene="Menu Apartment",weight=3,fieldOfView=51,contrast=12,saturation=-10,
            revealObject=Presence,revealDelay=5,revealSeconds=4.6f,drift=.28f},
        new MenuShot{id="elevator-mid",anchor="elevator",scene="Menu Apartment",reachedNight=3,weight=3,fieldOfView=50,
            revealObject=Presence,revealDelay=7,revealSeconds=5.8f,glimpse=ElevatorGlimpse.PartialFace,indicatorFault=true,
            exposure=-.10f,contrast=15,saturation=-14,lightScale=.85f,drift=.25f,ambienceScale=.87f},
        new MenuShot{id="elevator-late",anchor="elevator",scene="Menu Apartment",reachedNight=5,weight=3,fieldOfView=48,
            revealObject=Presence,revealDelay=4,revealSeconds=9.6f,glimpse=ElevatorGlimpse.Face,
            exposure=-.08f,contrast=14,saturation=-16,lightScale=.77f,drift=.18f,ambienceScale=.77f},
        new MenuShot{id="elevator-after",anchor="elevator",scene="Menu Apartment",completedNight=7,weight=3,fieldOfView=46,
            revealObject=Presence,revealDelay=3,revealSeconds=16,glimpse=ElevatorGlimpse.Lingering,
            exposure=-.13f,contrast=15,saturation=-18,lightScale=.68f,drift=0,ambienceScale=.66f},
        new MenuShot{id="apartment",scene="Menu Street",fieldOfView=61,exposure=.22f,contrast=7,saturation=-7,drift=.35f},
        new MenuShot{id="apartment-mid",scene="Menu Street",anchor="apartment",reachedNight=3,fieldOfView=61,
            exposure=.14f,contrast=10,saturation=-12,ambienceScale=.67f,drift=.28f},
        new MenuShot{id="apartment-late",scene="Menu Street",anchor="apartment",reachedNight=5,fieldOfView=60,
            exposure=.09f,contrast=11,saturation=-14,ambienceScale=.54f,drift=.22f},
        new MenuShot{id="alley",scene="Menu Street",fieldOfView=54,exposure=.30f,contrast=7,saturation=-5,drift=.37f},
        new MenuShot{id="alley-late",scene="Menu Street",anchor="alley",reachedNight=5,fieldOfView=53,
            revealObject="Figure at the junction",revealDelay=9,revealSeconds=6.5f,
            exposure=.09f,contrast=13,saturation=-15,lightScale=.58f,ambienceScale=.49f,drift=.27f},
        new MenuShot{id="office",scene="Menu Apartment",fieldOfView=53,exposure=.31f,contrast=7,saturation=-5,drift=.24f},
        new MenuShot{id="office-late",anchor="office",scene="Menu Apartment",reachedNight=5,fieldOfView=52,
            exposure=.20f,contrast=12,saturation=-9,lightScale=.85f,ambienceScale=.81f,drift=.17f}
    };

    static void CopyBackground(string from,string path,bool apartment)
    {
        if(File.Exists(path))return;
        var original=SceneManager.GetActiveScene();
        var sourcePath="Assets/Scenes/"+from+".unity";
        var source=SceneManager.GetSceneByPath(sourcePath);
        bool openHere=!source.isLoaded;
        if(openHere)source=EditorSceneManager.OpenScene(sourcePath,OpenSceneMode.Additive);
        try
        {
            if(source.isDirty)throw new InvalidOperationException("Save the "+from+" scene before copying its menu set.");
            EditorSceneManager.SaveScene(source,path,true);
        }
        finally{if(openHere)EditorSceneManager.CloseScene(source,true);}
        var menu=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(menu);
            var roots=menu.GetRootGameObjects();
            var scripts=roots.SelectMany(root=>root.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
            if(apartment)
            {
                var lift=scripts.OfType<ElevatorController>().First();
                var opening=lift.landings[0].position;
                foreach(var leaf in new[]{lift.leftDoors[0],lift.cabinLeft})
                    leaf.localPosition=WithX(leaf.localPosition,-PeekDoorOpening);
                foreach(var leaf in new[]{lift.rightDoors[0],lift.cabinRight})
                    leaf.localPosition=WithX(leaf.localPosition,PeekDoorOpening);
                var lamp=MakeMark("elevator",ElevatorEye,ElevatorFocus,Art<AudioClip>("Night Air.wav"),.31f);
                var gloomy=new GameObject("Elevator slit lighting",typeof(Light));
                gloomy.transform.position=opening+new Vector3(.44f,1.90f,.08f);
                var lampLight=gloomy.GetComponent<Light>();
                lampLight.type=LightType.Point;lampLight.range=1.25f;lampLight.intensity=.32f;lampLight.color=new Color(.70f,.76f,.67f);
                lamp.featured=lampLight;
                var office=MakeMark("office",new Vector3(-5.19f,1.64f,5.46f),new Vector3(-3.63f,1.06f,2.71f),
                    AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Narrative/Desk Audio/Late Night Talk.wav"),.075f);
                office.featured=OfficeLamp(menu);
                AddPresence(lift.cabin);
            }
            else
            {
                var facade=MakeMark("apartment",new Vector3(20f,1.75f,56.9f),new Vector3(20.8f,3.7f,64f),Art<AudioClip>("Night Air.wav"),.36f);
                LightFacade(facade);
                MakeMark("alley",new Vector3(.24f,1.63f,9.76f),new Vector3(-2.4f,1.72f,22f),Art<AudioClip>("Night Air.wav"),.43f);
            }
            foreach(var avatar in scripts.OfType<AlleyStudy.AlleyWalker>())
                if(avatar!=null)UnityEngine.Object.DestroyImmediate(avatar.gameObject);
            foreach(var root in roots.Where(r=>r!=null&&r.name.Contains(" Gameplay Hooks")||r!=null&&r.name=="Night 1 Alley Hooks"))
                UnityEngine.Object.DestroyImmediate(root);
            foreach(var script in scripts)
            {
                if(script==null||script is Volume||script is UniversalAdditionalLightData||script is UniversalAdditionalCameraData)continue;
                UnityEngine.Object.DestroyImmediate(script);
            }
            foreach(var root in menu.GetRootGameObjects())
            {
                if(root.GetComponent<MenuSetMark>()!=null)continue;
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))camera.gameObject.SetActive(false);
                foreach(var audio in root.GetComponentsInChildren<AudioSource>(true)){audio.playOnAwake=false;audio.enabled=false;}
            }
            EditorSceneManager.SaveScene(menu,path);
        }
        finally{SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(menu,true);}
    }
    static Vector3 WithX(Vector3 value,float x)=>new Vector3(x,value.y,value.z);
    static MenuSetMark MakeMark(string id,Vector3 eye,Vector3 target,AudioClip ambience,float volume)
    {
        var root=new GameObject("Menu shot - "+id);
        var mark=root.AddComponent<MenuSetMark>();mark.shotId=id;
        mark.eye=new GameObject("Eye").transform;mark.eye.SetParent(root.transform);mark.eye.position=eye;
        mark.lookAt=new GameObject("Focus").transform;mark.lookAt.SetParent(root.transform);mark.lookAt.position=target;
        var source=root.AddComponent<AudioSource>();source.clip=ambience;source.volume=volume;source.loop=true;source.playOnAwake=false;
        mark.ambience=source;
        return mark;
    }
    static void AddPresence(Transform cabin)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(HasshakuImport.PrefabPath);
        if(prefab==null)return;
        var scene=cabin.gameObject.scene;
        var figure=scene.GetRootGameObjects().FirstOrDefault(root=>root.name==Presence)??(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
        figure.name=Presence;
        figure.transform.position=cabin.TransformPoint(new Vector3(.035f,0,1.24f));
        figure.transform.rotation=Quaternion.Euler(0,-90,0);
        foreach(var renderer in figure.GetComponentsInChildren<Renderer>(true))
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        var peek=figure.GetComponent<MenuElevatorPeek>()??figure.AddComponent<MenuElevatorPeek>();
        peek.animator=figure.GetComponentInChildren<Animator>(true);
        peek.animator.enabled=false;
        peek.bend=peek.animator.runtimeAnimatorController.animationClips.Single(clip=>clip.name=="BendDown");
        var joints=peek.animator.GetComponentsInChildren<Transform>(true);
        peek.spine=joints.Single(joint=>joint.name=="DEF_Spine01");
        peek.neck=joints.Single(joint=>joint.name=="DEF_Neck02");
        peek.head=joints.Single(joint=>joint.name=="DEF_Head");
        peek.eyes=figure.GetComponentsInChildren<Renderer>(true).Single(renderer=>renderer.name=="Eyes");
        peek.extraSpineBend=25;
        peek.distanceBehindGap=.55f;
        var gap=cabin.Find("Menu door gap");
        if(gap==null)
        {
            gap=new GameObject("Menu door gap").transform;
            gap.SetParent(cabin,false);
        }
        gap.localPosition=new Vector3(0,1.9f,-.095f);
        peek.doorGap=gap;
        if(peek.faceLight==null)
        {
            var lamp=new GameObject("Door gap bounce",typeof(Light));
            lamp.transform.SetParent(figure.transform,false);
            peek.faceLight=lamp.GetComponent<Light>();
        }
        peek.faceLight.type=LightType.Point;
        peek.faceLight.range=.55f;
        peek.faceLight.color=new Color(.72f,.79f,.72f);
        peek.faceLight.intensity=0;
        figure.SetActive(false);
    }

    [MenuItem("Horror Game/Presentation/Update Elevator Peek")]
    public static void ConfigureElevatorPeek()
    {
        var original=SceneManager.GetActiveScene();
        var menu=SceneManager.GetSceneByPath(ApartmentPath);
        bool openHere=!menu.isLoaded;
        if(openHere)menu=EditorSceneManager.OpenScene(ApartmentPath,OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(menu);
            var lift=menu.GetRootGameObjects().Single(root=>root.name=="Apartment").transform
                .Find("Ground Floor/Lobby/Elevator Landing/Elevator Cabin");
            var frontage=lift.parent.GetComponentsInChildren<Transform>(true);
            foreach(var part in frontage.Where(obj=>obj.name=="Left Elevator Door"||obj.name=="Left Cabin Door"))
                part.localPosition=WithX(part.localPosition,-PeekDoorOpening);
            foreach(var part in frontage.Where(obj=>obj.name=="Right Elevator Door"||obj.name=="Right Cabin Door"))
                part.localPosition=WithX(part.localPosition,PeekDoorOpening);
            AddPresence(lift);
            var mark=FindMark(menu,"elevator");
            if(mark.featured!=null)mark.featured.intensity=.32f;
            SetFraming(menu,"elevator",ElevatorEye,ElevatorFocus);
            EditorSceneManager.SaveScene(menu,ApartmentPath);
        }
        finally{SceneManager.SetActiveScene(original);if(openHere)EditorSceneManager.CloseScene(menu,true);}
    }
    static MenuSetMark FindMark(Scene scene,string id)=>scene.GetRootGameObjects()
        .SelectMany(root=>root.GetComponentsInChildren<MenuSetMark>(true)).Single(item=>item.shotId==id);
    static Light OfficeLamp(Scene scene)=>scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Light>(true))
        .FirstOrDefault(light=>light.name=="Desk Light"&&Vector3.Distance(light.transform.position,new Vector3(-3.12f,1.08f,2.98f))<.4f);
    static void LightFacade(MenuSetMark mark)
    {
        var existing=mark.transform.Find("Street lamp wash");
        var light=existing!=null?existing.GetComponent<Light>():new GameObject("Street lamp wash",typeof(Light)).GetComponent<Light>();
        light.transform.SetParent(mark.transform,false);
        light.transform.position=new Vector3(22.4f,7f,56.8f);
        light.transform.LookAt(new Vector3(22f,5f,64f));
        light.type=LightType.Spot;light.range=19;light.spotAngle=92;light.innerSpotAngle=55;
        light.intensity=4.6f;light.color=new Color(.68f,.74f,.81f);light.shadows=LightShadows.None;
    }
    static void SetFraming(Scene scene,string id,Vector3 position,Vector3 target)
    {
        var mark=FindMark(scene,id);
        mark.eye.position=position;mark.lookAt.position=target;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static AudioMixer CreateMixer()
    {
        const string path=Root+"Game Mix.mixer";
        var existing=AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
        if(existing!=null)return existing;
        const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        var assembly=typeof(UnityEditor.Editor).Assembly;
        var type=assembly.GetType("UnityEditor.Audio.AudioMixerController",true);
        var groupType=assembly.GetType("UnityEditor.Audio.AudioMixerGroupController",true);
        var parameterPath=assembly.GetType("UnityEditor.Audio.AudioGroupParameterPath",true);
        var mixer=(AudioMixer)type.GetMethod("CreateMixerControllerAtPath",flags).Invoke(null,new object[]{path});
        var master=(AudioMixerGroup)type.GetProperty("masterGroup",flags).GetValue(mixer);
        var create=type.GetMethod("CreateNewGroup",flags);
        var names=new[]{"Master","Music","Effects","Ambient","Dialogue"};
        var groups=new[]{master}.Concat(names.Skip(1).Select(name=>(AudioMixerGroup)create.Invoke(mixer,new object[]{name,false}))).ToArray();
        var masterData=new SerializedObject(master);
        var children=masterData.FindProperty("m_Children");
        children.arraySize=groups.Length-1;
        for(int i=1;i<groups.Length;i++)children.GetArrayElementAtIndex(i-1).objectReferenceValue=groups[i];
        masterData.ApplyModifiedPropertiesWithoutUndo();
        var exposed=type.GetProperty("exposedParameters",flags);
        var add=type.GetMethod("AddExposedParameter",flags);
        for(int i=0;i<groups.Length;i++)
        {
            var id=groupType.GetMethod("GetGUIDForVolume",flags).Invoke(groups[i],null);
            var entry=Activator.CreateInstance(parameterPath,flags,null,new[]{groups[i],id},null);
            add.Invoke(mixer,new[]{entry});
            var items=(Array)exposed.GetValue(mixer);
            for(int k=0;k<items.Length;k++)
            {
                object value=items.GetValue(k);
                var field=value.GetType().GetField("guid",flags);
                if(!Equals(field.GetValue(value),id))continue;
                value.GetType().GetField("name",flags).SetValue(value,names[i]);
                items.SetValue(value,k);
            }
            exposed.SetValue(mixer,items);
        }
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        return mixer;
    }
}
