using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(300)]
public sealed class PhonePresentation : MonoBehaviour
{
    public Transform visual;
    public CanvasGroup screen;
    public Vector3 raisedPosition=new Vector3(0,-.0085f,.159f);
    public Vector3 loweredPosition=new Vector3(.19f,-.23f,.24f);
    public Vector3 flashlightPosition=new Vector3(.16f,-.145f,.24f);
    public Vector3 raisedRotation=Vector3.zero;
    public Vector3 loweredRotation=new Vector3(4,-4,-8);
    public Vector3 modelScale=Vector3.one;
    [Min(.05f)]public float animationSeconds=.32f;
    public bool Raised {get;set;}
    public bool FlashlightActive {get;set;}
    Renderer[] modelRenderers;
    Canvas canvas;
    Camera owner;
    PhoneBattery battery;
    AlleyStudy.AkiPlayerVisual playerBody;
    Vector3 neutralPosition;
    Quaternion neutralRotation;
    readonly System.Collections.Generic.Dictionary<Camera,int> hiddenUiMasks=new System.Collections.Generic.Dictionary<Camera,int>();
    public float Amount {get;private set;}
    void Awake()
    {
        modelRenderers=visual.GetComponentsInChildren<Renderer>(true);
        canvas=screen.GetComponent<Canvas>();
        owner=GetComponentInParent<Camera>();
        battery=GetComponent<PhoneBattery>();
        playerBody=GetComponentInParent<AlleyStudy.AkiPlayerVisual>();
        // The casing belongs to the world when Aki is holding it. The interactive screen stays on UI.
        var casing=visual.Find("Replaceable Phone Model");
        if(playerBody!=null&&casing!=null)
            foreach(var renderer in casing.GetComponentsInChildren<MeshRenderer>(true))renderer.gameObject.layer=playerBody.gameObject.layer;
        Amount=0;
        Apply(0);
    }
    void OnEnable(){RenderPipelineManager.beginCameraRendering+=BeginView;RenderPipelineManager.endCameraRendering+=EndView;}
    void OnDisable(){RenderPipelineManager.beginCameraRendering-=BeginView;RenderPipelineManager.endCameraRendering-=EndView;foreach(var entry in hiddenUiMasks)if(entry.Key!=null)entry.Key.cullingMask=entry.Value;hiddenUiMasks.Clear();}
    void BeginView(ScriptableRenderContext context,Camera camera)
    {
        if(modelRenderers==null)return;
        bool showHeldModel=playerBody!=null&&HandsetVisible&&!PhoneCameraSubject.IsHandsetPass(camera);
        foreach(var r in modelRenderers)if(r!=null)r.forceRenderingOff=camera!=owner&&(!showHeldModel||r.gameObject.layer==canvas.gameObject.layer);
        // Disabling the Canvas during camera rendering invalidates GraphicRaycaster depths.
        // Exclude screen UI from secondary views while keeping the interactive Canvas alive.
        if(camera!=owner&&canvas!=null&&!hiddenUiMasks.ContainsKey(camera)){hiddenUiMasks.Add(camera,camera.cullingMask);camera.cullingMask&=~(1<<canvas.gameObject.layer);}
    }
    void EndView(ScriptableRenderContext context,Camera camera)
    {if(modelRenderers==null)return;foreach(var r in modelRenderers)if(r!=null)r.forceRenderingOff=false;int mask;if(hiddenUiMasks.TryGetValue(camera,out mask)){if(camera!=null)camera.cullingMask=mask;hiddenUiMasks.Remove(camera);}}
    public void Tick(float dt)
    {
        Amount=Mathf.MoveTowards(Amount,Raised?1:0,Mathf.Max(0,dt)/animationSeconds);Apply(Amount);
    }
    internal bool HandsetVisible=>StoryDirector.Active?.FatalSequenceActive!=true&&
        !PhoneBattery.IsDocked&&(Raised||Amount>.001f||FlashlightActive);

    void Apply(float value)
    {
        float t=value*value*(3-2*value);
        neutralPosition=Vector3.Lerp(FlashlightActive?flashlightPosition:loweredPosition,raisedPosition,t);
        neutralRotation=Quaternion.Slerp(Quaternion.Euler(loweredRotation),Quaternion.Euler(raisedRotation),t);
        float flinch=Raised?PlayerFearAudio.PhoneFlinch*t:0;
        visual.SetLocalPositionAndRotation(neutralPosition+new Vector3(.003f,-.006f,-.002f)*flinch,
            neutralRotation*Quaternion.Euler(.9f*flinch,0,-1.65f*flinch));
        visual.localScale=modelScale;
        if(modelRenderers!=null)foreach(var renderer in modelRenderers)if(renderer!=null)renderer.enabled=HandsetVisible;
        if(screen!=null){screen.alpha=HandsetVisible?(FlashlightActive?1:t)*(battery!=null?battery.ScreenBrightness:1):0;screen.interactable=HandsetVisible&&Raised&&value>.95f&&(battery==null||battery.CanUse);screen.blocksRaycasts=screen.interactable;}
    }
    internal void RearPose(Transform lens,out Vector3 position,out Quaternion rotation)
    {
        var parent=visual.parent;
        position=lens.position;
        rotation=parent!=null?parent.rotation*neutralRotation:neutralRotation;
        if(!lens.IsChildOf(visual))return;
        var neutralLens=neutralPosition+neutralRotation*Vector3.Scale(visual.InverseTransformPoint(lens.position),visual.localScale);
        position=parent!=null?parent.TransformPoint(neutralLens):neutralLens;
    }
    void LateUpdate(){Tick(Time.unscaledDeltaTime);}
}
