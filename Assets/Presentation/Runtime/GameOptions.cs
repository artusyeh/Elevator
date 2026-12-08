using System;
using System.IO;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[Serializable]public sealed class GameOptionsData
{
    public int version=1;
    public float master=1,music=.7f,effects=1,ambient=.84f,dialogue=1;
    public int width,height,display=-1,quality=-1,vsync=-1,fps=60;
    public float brightness=0,sensitivity=1,subtitleSize=1,shake=1;
    public bool subtitles=true,invertY,reducedFlashing;
    public bool disableMotionBlur,disableWalkingMotion,avoidRequiredSpins;
}

public static class GameOptions
{
    static GameOptionsData current;
    static PresentationTheme theme;
    static GameObject volumeRoot;
    static ColorAdjustments exposure;
    public static GameOptionsData Current=>current??=Read();
    static string PathName=>Path.Combine(Path.GetDirectoryName(StoryDirector.CheckpointPath),"Settings.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset(){current=null;theme=null;volumeRoot=null;exposure=null;}

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        theme=PresentationTheme.Current;
        if(theme==null)return;
        SceneManager.sceneLoaded-=SceneChanged;
        SceneManager.sceneLoaded+=SceneChanged;
        Apply(true);
        RouteScene(SceneManager.GetActiveScene());
    }

    static GameOptionsData Read()
    {
        try
        {
            if(File.Exists(PathName))
            {
                var saved=JsonUtility.FromJson<GameOptionsData>(File.ReadAllText(PathName));
                if(saved!=null&&saved.version==1)
                {
                    saved.sensitivity=Mathf.Clamp(saved.sensitivity,.25f,2.5f);
                    saved.subtitleSize=Mathf.Clamp(saved.subtitleSize,.8f,1.5f);
                    saved.brightness=Mathf.Clamp(saved.brightness,-.65f,.65f);
                    return saved;
                }
            }
        }
        catch(Exception error) when(error is IOException||error is UnauthorizedAccessException||error is ArgumentException)
        {
            Debug.LogWarning("Using default game settings because the settings file could not be read.");
        }
        return new GameOptionsData();
    }

    public static void Save()
    {
        try{GameProgress.WriteAtomic(PathName,JsonUtility.ToJson(Current,true));}
        catch(Exception error) when(error is IOException||error is UnauthorizedAccessException)
        {Debug.LogWarning("Could not save the game settings. "+error.Message);}
    }

    public static void RestoreDefaults()
    {
        current=new GameOptionsData();
        current.width=Screen.currentResolution.width;
        current.height=Screen.currentResolution.height;
        current.display=(int)FullScreenMode.FullScreenWindow;
        current.quality=Mathf.Max(0,QualitySettings.names.Length-1);
        current.vsync=1;
        Apply(true);
        Save();
    }

    public static void Apply(bool display=false)
    {
        var setup=Current;
        theme=theme!=null?theme:PresentationTheme.Current;
        if(theme==null)return;
        SetVolume("Master",setup.master);SetVolume("Music",setup.music);SetVolume("Effects",setup.effects);
        SetVolume("Ambient",setup.ambient);SetVolume("Dialogue",setup.dialogue);
        if(volumeRoot==null)
        {
            volumeRoot=new GameObject("Display Brightness");
            UnityEngine.Object.DontDestroyOnLoad(volumeRoot);
            var volume=volumeRoot.AddComponent<Volume>();
            volume.isGlobal=true;volume.priority=200;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();
            exposure=profile.Add<ColorAdjustments>();
            exposure.postExposure.overrideState=true;
            volume.profile=profile;
        }
        exposure.postExposure.value=setup.brightness;
        if(!display)return;
        if(setup.quality>=0&&setup.quality<QualitySettings.names.Length&&QualitySettings.GetQualityLevel()!=setup.quality)
            QualitySettings.SetQualityLevel(setup.quality,true);
        if(setup.vsync>=0)QualitySettings.vSyncCount=Mathf.Clamp(setup.vsync,0,1);
        Application.targetFrameRate=setup.fps<=0?-1:setup.fps;
        if(setup.width>=640&&setup.height>=480&&Enum.IsDefined(typeof(FullScreenMode),setup.display))
            Screen.SetResolution(setup.width,setup.height,(FullScreenMode)setup.display);
        else if(Enum.IsDefined(typeof(FullScreenMode),setup.display))
            Screen.fullScreenMode=(FullScreenMode)setup.display;
    }

    static void SetVolume(string bus,float linear)
    {
        if(theme.mixer!=null)theme.mixer.SetFloat(bus,linear<=.001f?-80f:20f*Mathf.Log10(Mathf.Clamp01(linear)));
    }
    static void SceneChanged(Scene scene,LoadSceneMode mode)=>RouteScene(scene);
    static void RouteScene(Scene scene)
    {
        foreach(var root in scene.GetRootGameObjects())
        foreach(var source in root.GetComponentsInChildren<AudioSource>(true))
        {
            if(source.outputAudioMixerGroup!=null)continue;
            string label=(source.name+" "+source.clip?.name).ToLowerInvariant();
            string bus=label.Contains("night keys")?"Music":
                label.Contains("cabinet speaker")||label.Contains("ambient")||label.Contains("wind")||
                label.Contains("room tone")||label.Contains("buzz")?"Ambient":
                label.Contains("phone hello")||label.Contains("phone can you hear")?"Dialogue":"Effects";
            Route(source,bus);
        }
    }

    public static void Route(AudioSource source,string bus,string fallback=null)
    {
        var mixer=(theme!=null?theme:PresentationTheme.Current)?.mixer;
        if(source==null||mixer==null)return;
        AudioMixerGroup[] groups=mixer.FindMatchingGroups(bus);
        if(groups.Length==0&&fallback!=null)
        {
            bus=fallback;
            groups=mixer.FindMatchingGroups(bus);
        }
        if(groups.Length>0)source.outputAudioMixerGroup=Array.Find(groups,group=>group.name==bus)??groups[0];
    }
}
