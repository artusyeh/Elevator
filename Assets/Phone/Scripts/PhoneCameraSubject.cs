using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>A visual that belongs to the phone, a captured photograph, or an explicitly authored secondary camera.</summary>
[DisallowMultipleComponent]
public sealed class PhoneCameraSubject : MonoBehaviour
{
    public enum Appearance { LiveAndPhoto, PhotographOnly, LiveOnly }
    public const int Layer = 31;
    public const int Mask = 1 << Layer;

    public Appearance appearance;
    [Tooltip("Optional non-phone cameras intentionally allowed to see this subject.")]
    public Camera[] additionalViewers = Array.Empty<Camera>();
    public event Action Photographed;

    static readonly HashSet<PhoneCameraSubject> Subjects = new();
    static readonly Dictionary<Camera,bool> OriginalLayers = new();
    static Camera phone;
    static bool capture;
    Renderer[] renderers;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        Subjects.Clear();
        OriginalLayers.Clear();
        phone=null;
    }

    void OnEnable()
    {
        foreach(var item in GetComponentsInChildren<Transform>(true))item.gameObject.layer=Layer;
        foreach(var collider in GetComponentsInChildren<Collider>(true))collider.enabled=false;
        foreach(var body in GetComponentsInChildren<Rigidbody>(true)){body.detectCollisions=false;body.isKinematic=true;}
        foreach(var obstacle in GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true))obstacle.enabled=false;
        renderers=GetComponentsInChildren<Renderer>(true);
        foreach(var renderer in renderers)
        {
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.forceRenderingOff=true;
        }
        if(Subjects.Count==0)
        {
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
            RenderPipelineManager.endCameraRendering+=AfterCamera;
        }
        Subjects.Add(this);
    }

    void OnDisable()
    {
        Hide();
        Subjects.Remove(this);
        if(Subjects.Count!=0)return;
        RenderPipelineManager.beginCameraRendering-=BeforeCamera;
        RenderPipelineManager.endCameraRendering-=AfterCamera;
        foreach(var item in OriginalLayers)if(item.Key!=null)SetPhoneLayer(item.Key,item.Value);
        OriginalLayers.Clear();
    }

    bool VisibleTo(Camera camera) => camera==phone
        ? capture?appearance!=Appearance.LiveOnly:appearance!=Appearance.PhotographOnly
        : Array.IndexOf(additionalViewers,camera)>=0;

    void SetVisibility(bool visible)
    {
        if(renderers==null)return;
        foreach(var renderer in renderers)if(renderer!=null)renderer.forceRenderingOff=!visible;
    }

    void Hide()=>SetVisibility(false);

    static void BeforeCamera(ScriptableRenderContext context,Camera camera)
    {
        OriginalLayers[camera]=(camera.cullingMask&Mask)!=0;
        bool showLayer=false;
        foreach(var subject in Subjects)
        {
            bool visible=subject.VisibleTo(camera);
            subject.SetVisibility(visible);
            showLayer|=visible;
        }
        SetPhoneLayer(camera,showLayer);
    }

    static void AfterCamera(ScriptableRenderContext context,Camera camera)
    {
        if(OriginalLayers.Remove(camera,out bool saved))SetPhoneLayer(camera,saved);
        foreach(var subject in Subjects)subject.Hide();
    }

    static void SetPhoneLayer(Camera camera,bool value) =>
        camera.cullingMask=value?camera.cullingMask|Mask:camera.cullingMask&~Mask;

    internal static bool IsHandsetPass(Camera camera)=>camera!=null&&camera==phone;

    internal static void Render(Camera camera,RenderTexture target,bool photograph)
    {
        if(phone!=null)throw new InvalidOperationException("A phone capture is already rendering.");
        phone=camera;
        capture=photograph;
        try
        {
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
        }
        finally
        {
            if(OriginalLayers.Remove(camera,out bool saved))SetPhoneLayer(camera,saved);
            foreach(var subject in Subjects)subject.Hide();
            phone=null;
        }
    }

    internal static void NotifyPhotographed(Camera camera)
    {
        var planes=GeometryUtility.CalculateFrustumPlanes(camera);
        // Subscribers can deactivate a subject after a successful photograph.
        var photographed=new List<PhoneCameraSubject>();
        foreach(var subject in Subjects)
        {
            if(subject.appearance==Appearance.LiveOnly||subject.Photographed==null)continue;
            foreach(var renderer in subject.renderers)
            {
                if(renderer==null||!renderer.enabled||!renderer.gameObject.activeInHierarchy||
                    !GeometryUtility.TestPlanesAABB(planes,renderer.bounds))continue;
                Vector3 delta=renderer.bounds.center-camera.transform.position;
                if(delta.sqrMagnitude<.001f)continue;
                bool occluded=TryFindWorldOccluder(camera,renderer.bounds.center,~Mask,out _);
                if(!occluded){photographed.Add(subject);break;}
            }
        }
        foreach(var subject in photographed)subject.Photographed?.Invoke();
    }

    internal static bool TryFindWorldOccluder(Camera camera,Vector3 point,int mask,out RaycastHit nearest)
    {
        nearest=default;
        var origin=camera.transform.position;
        var direction=point-origin;
        float distance=direction.magnitude;
        if(distance<=.001f)return false;
        var player=camera.GetComponentInParent<InteractionScanner>()??InteractionScanner.Active;
        float closest=float.PositiveInfinity;
        foreach(var hit in Physics.RaycastAll(origin,direction/distance,distance,mask,QueryTriggerInteraction.Ignore))
        {
            if(player!=null&&hit.transform.IsChildOf(player.transform))continue;
            if(hit.distance>=closest)continue;
            nearest=hit;
            closest=hit.distance;
        }
        return nearest.collider!=null;
    }
}
