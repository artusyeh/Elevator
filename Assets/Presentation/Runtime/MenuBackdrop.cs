using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public sealed class MenuBackdrop : MonoBehaviour
{
    public Camera view;
    public PresentationTheme theme;
    public string CurrentShot {get;private set;}
    public bool Ready {get;private set;}
    Scene backdrop;
    MenuShot shot;
    Vector3 origin,target;
    Light featured;
    float level;
    GameObject reveal;
    MenuElevatorPeek peek;
    VolumeProfile gradeProfile;
    ColorAdjustments grade;
    float enteredAt;
    static string lastShot;
    public static string ChooseId(PresentationTheme setup,int reached,int completed,float sample,string avoid=null)
    {
        var available=setup.backgrounds.Where(s=>s.weight>0&&s.reachedNight<=reached&&s.completedNight<=completed).ToArray();
        if(available.Length==0)return null;
        available=available.GroupBy(s=>string.IsNullOrEmpty(s.anchor)?s.id:s.anchor)
            .Select(place=>place.OrderByDescending(s=>s.completedNight).ThenByDescending(s=>s.reachedNight).First()).ToArray();
        if(available.Length>1&&available.Any(s=>s.id==avoid))available=available.Where(s=>s.id!=avoid).ToArray();
        float position=Mathf.Clamp01(sample)*available.Sum(s=>s.weight);
        foreach(var option in available){position-=option.weight;if(position<=0)return option.id;}
        return available.Last().id;
    }
    IEnumerator Start()
    {
        view.allowMSAA=false;
        view.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.TemporalAntiAliasing;
        var volume=gameObject.AddComponent<Volume>();
        volume.isGlobal=true;volume.priority=220;
        gradeProfile=ScriptableObject.CreateInstance<VolumeProfile>();
        grade=gradeProfile.Add<ColorAdjustments>();
        grade.postExposure.overrideState=grade.contrast.overrideState=grade.saturation.overrideState=true;
        volume.profile=gradeProfile;
        GameProgress.TryRead(out var save);
        var id=ChooseId(theme,save?.currentNight??1,save?.highestCompletedNight??0,Random.value,lastShot);
        yield return Show(id);
    }
    IEnumerator Show(string id)
    {
        Ready=false;
        view.clearFlags=CameraClearFlags.SolidColor;
        view.backgroundColor=new Color(.025f,.034f,.030f);
        featured=null;
        if(reveal!=null)reveal.SetActive(false);
        shot=theme.backgrounds.FirstOrDefault(s=>s.id==id);
        if(shot==null){Ready=true;yield break;}
        if(backdrop.isLoaded&&backdrop.name!=shot.scene)
            yield return SceneManager.UnloadSceneAsync(backdrop);
        backdrop=SceneManager.GetSceneByName(shot.scene);
        if(!backdrop.isLoaded)
        {
            if(!Application.CanStreamedLevelBeLoaded(shot.scene)){Ready=true;yield break;}
            yield return SceneManager.LoadSceneAsync(shot.scene,LoadSceneMode.Additive);
            backdrop=SceneManager.GetSceneByName(shot.scene);
        }
        SceneManager.SetActiveScene(backdrop);
        CurrentShot=lastShot=shot.id;
        origin=shot.eye;target=shot.lookAt;
        var marks=backdrop.GetRootGameObjects().SelectMany(obj=>obj.GetComponentsInChildren<MenuSetMark>(true)).ToArray();
        foreach(var item in marks)
        {
            bool selected=item.shotId==shot.id||item.shotId==shot.anchor;
            item.ApplyShot(selected?shot:null);
            if(selected)
            {
                if(item.eye!=null)origin=item.eye.position;
                if(item.lookAt!=null)target=item.lookAt.position;
                featured=item.featured;
                if(featured!=null){level=item.LightIntensity;featured.color=item.LightTint*shot.lightTint;}
            }
        }
        reveal=string.IsNullOrEmpty(shot.revealObject)?null:backdrop.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t=>t.name==shot.revealObject)?.gameObject;
        peek=reveal!=null?reveal.GetComponent<MenuElevatorPeek>():null;
        if(reveal!=null)reveal.SetActive(false);
        view.fieldOfView=shot.fieldOfView;
        grade.contrast.value=shot.contrast;
        grade.saturation.value=shot.saturation;
        enteredAt=Time.unscaledTime;
        SetCamera(0);
        view.clearFlags=CameraClearFlags.Skybox;
        Ready=true;
    }
    void LateUpdate()
    {
        if(!Ready||shot==null)return;
        float t=Time.unscaledTime-enteredAt;
        grade.postExposure.value=GameOptions.Current.brightness+shot.exposure;
        SetCamera(t);
        bool gentle=GameOptions.Current.reducedFlashing;
        if(featured!=null)featured.intensity=level*shot.lightScale*(gentle?1:.96f+.04f*Mathf.Sin(t*.81f));
        if(reveal!=null)
        {
            float elapsed=t%31-shot.revealDelay;
            bool glimpse=elapsed>=0&&elapsed<shot.revealSeconds;
            if(reveal.activeSelf!=glimpse)
            {
                reveal.SetActive(glimpse);
                if(glimpse&&peek!=null)peek.PlaceAtGap(origin,shot.glimpse);
            }
        }
    }
    void SetCamera(float t)
    {
        var drift=new Vector3(Mathf.Sin(t*.22f)*.025f,Mathf.Sin(t*.19f)*.009f,Mathf.Sin(t*.12f)*.016f)*shot.drift;
        view.transform.SetPositionAndRotation(origin+drift,Quaternion.LookRotation(target-origin-drift));
    }
    void OnDestroy(){if(gradeProfile!=null)Destroy(gradeProfile);}
#if UNITY_EDITOR
    public void Preview(string id){StopAllCoroutines();StartCoroutine(Show(id));}
#endif
}
