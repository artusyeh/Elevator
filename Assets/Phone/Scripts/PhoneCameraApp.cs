using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DefaultExecutionOrder(380)]
[RequireComponent(typeof(PhoneApplications),typeof(PhonePresentation),typeof(PhoneControls))]
public sealed class PhoneCameraApp : MonoBehaviour
{
    [SerializeField] internal Transform rearLens;
    [SerializeField] internal RawImage liveImage, galleryImage;
    [SerializeField] internal Image shutterFlash;
    [SerializeField] internal Text zoomLabel, galleryCounter, emptyGallery;
    [SerializeField] internal Button takeButton,zoomButton,forwardButton,previousButton;

    Camera eyes, rearCamera;
    PhoneApplications apps;
    PhonePresentation phone;
    PhoneControls controls;
    RenderTexture preview, capture;
    readonly PhonePhotoAlbum localAlbum=new();
    PhonePhotoAlbum Album=>StoryDirector.Active!=null?StoryDirector.Active.PhonePhotos:localAlbum;
    bool takeRequested,aiming;
    int photoIndex=-1;
    float nextFrame,flashUntil;
    float zoom=1;
    Transform anomalousView;
    System.Action anomalousCapture;
    Light anomalousFill;
    Renderer[] hiddenFromAnomalousView;
    bool[] previousVisibility;
    Text evidenceCaption;
    float galleryChangeAt;
    Light worldFlash;

    public Camera ViewCamera=>rearCamera;
    public bool IsLive=>eyes!=null&&controls.IsOpen&&phone.Amount>=.94f&&!GameShell.Paused&&
        !GameTransitions.Busy&&Time.timeScale>0&&apps.CurrentPage==PhoneApplications.Page.Camera;
    internal float Zoom=>zoom;
    internal RenderTexture Preview=>preview;
    public bool WantsAim=>IsLive&&Mouse.current?.rightButton.isPressed==true;

    void Awake()
    {
        eyes=GetComponentInParent<Camera>();
        apps=GetComponent<PhoneApplications>();
        phone=GetComponent<PhonePresentation>();
        controls=GetComponent<PhoneControls>();
    }

    void LateUpdate()
    {
        UpdateAimCursor(WantsAim);
        if(takeButton!=null)takeButton.interactable=IsLive;
        if(zoomButton!=null)zoomButton.interactable=IsLive;
        FadeShutter();
        if(worldFlash!=null)worldFlash.intensity=Mathf.Max(0,worldFlash.intensity-Time.deltaTime*5.1f);
        if(galleryChangeAt>0&&Time.unscaledTime>=galleryChangeAt)
        {
            galleryChangeAt=0;
            if(controls.IsOpen&&apps.CurrentPage==PhoneApplications.Page.Gallery&&
               !GameOptions.Current.reducedFlashing&&Album.ChangeAt(photoIndex) is { } changed)
                galleryImage.texture=changed;
        }
        if(!IsLive)
        {
            takeRequested=false;
            return;
        }
        if(takeRequested)
        {
            takeRequested=false;
            TakePhoto();
            nextFrame=Time.unscaledTime+.055f;
        }
        else if(Time.unscaledTime>=nextFrame)
        {
            nextFrame=Time.unscaledTime+.0667f;
            if(!PrepareCamera())return;
            if(preview==null)preview=Frame("Phone Camera Live");
            RenderCamera(preview,false);
            liveImage.texture=preview;
        }
    }

    public void RequestCapture()
    {
        if(IsLive)takeRequested=true;
    }

    internal void SetAnomalousView(Transform viewpoint,System.Action photographed=null,Light fill=null,
        Renderer[] hideFromView=null)
    {
        anomalousView=viewpoint;
        anomalousCapture=photographed;
        anomalousFill=fill;
        hiddenFromAnomalousView=hideFromView;
        previousVisibility=hideFromView!=null?new bool[hideFromView.Length]:null;
        nextFrame=0;
    }

    public void ToggleZoom()
    {
        zoom=zoom>1?1:2;
        if(zoomLabel!=null)zoomLabel.text=zoom>1?"2×":"1×";
        nextFrame=0;
    }

    public void PageOpened(PhoneApplications.Page page)
    {
        if(page==PhoneApplications.Page.Gallery)
        {
            photoIndex=Album.Count-1;
            RefreshGallery();
        }
        if(page==PhoneApplications.Page.Camera)nextFrame=0;
    }

    public void StepGallery(int direction)
    {
        if(Album.Count==0)return;
        photoIndex=Mathf.Clamp(photoIndex+direction,0,Album.Count-1);
        RefreshGallery();
    }

    void RefreshGallery()
    {
        int count=Album.Count;
        galleryImage.texture=Album.PhotoAt(photoIndex);
        galleryChangeAt=Album.ChangeAt(photoIndex)!=null?Time.unscaledTime+1.65f:0;
        galleryImage.enabled=count!=0;
        emptyGallery.enabled=count==0;
        galleryCounter.text=count>0?$"{photoIndex+1} / {count}":"";
        if(evidenceCaption==null)
        {
            evidenceCaption=Instantiate(galleryCounter,galleryCounter.transform.parent);
            evidenceCaption.name="Evidence caption";
            evidenceCaption.rectTransform.sizeDelta=new Vector2(610,42);
            evidenceCaption.rectTransform.anchoredPosition=new Vector2(0,-413);
            evidenceCaption.fontSize=27;
            evidenceCaption.raycastTarget=false;
        }
        evidenceCaption.text=Album.CaptionAt(photoIndex);
        previousButton.interactable=photoIndex>0;
        forwardButton.interactable=count>0&&photoIndex<count-1;
    }

    void TakePhoto()
    {
        if(!PrepareCamera())return;
        var story=StoryDirector.Active;
        var evidence=anomalousView==null?MaintenancePhotography.Match(story,rearCamera):null;
        if(capture==null)capture=Frame("Phone Camera Photograph");
        var anomaly=MaintenancePhotography.StageCapture(rearCamera,evidence,story?.state?.night??0);
        if(evidence?.Task=="n4.402")LightPanelPhoto();
        try
        {
            RenderCamera(capture,true);
            Album.AddCapture(capture,evidence,evidence?.Task=="n3.yuri"?"02:13 AM":null);
            if(anomaly!=null&&evidence?.Task=="n7.protection")
            {
                anomaly.transform.position+=anomaly.transform.right*.33f;
                anomaly.transform.localScale*=1.13f;
                RenderCamera(capture,true);
                Album.AddMovement(capture);
            }
        }
        finally
        {
            if(anomaly!=null){anomaly.SetActive(false);Destroy(anomaly);}
        }
        if(evidence!=null)story.RecordMaintenanceEvidence(evidence);
        else if(story?.Working==true&&gameObject.scene.name=="Apartment"&&anomalousView==null&&
            MaintenancePhotography.Pending(story).Any())
            story.Presentation.Notify("Photo saved. Frame the assigned item for evidence.");
        PhoneCameraSubject.NotifyPhotographed(rearCamera);
        story?.CloseScarePhoto();
        if(anomalousView!=null)anomalousCapture?.Invoke();
        if(evidence?.Task=="n6.patrol")CaptureUnknownPhoto();
        if(shutterFlash!=null)flashUntil=Time.unscaledTime+.14f;
    }

    void LightPanelPhoto()
    {
        if(GameOptions.Current.reducedFlashing)return;
        if(worldFlash==null)
        {
            worldFlash=new GameObject("Maintenance camera flash").AddComponent<Light>();
            worldFlash.transform.SetParent(rearLens,false);
            worldFlash.type=LightType.Spot;
            worldFlash.range=3.2f;
            worldFlash.spotAngle=67;
            worldFlash.color=new Color(.80f,.85f,.90f);
        }
        worldFlash.transform.SetPositionAndRotation(rearCamera.transform.position,rearCamera.transform.rotation);
        worldFlash.intensity=.60f;
    }

    void CaptureUnknownPhoto()
    {
        var avatar=InteractionScanner.Active?.transform;
        if(avatar==null)return;
        Vector3 feet=avatar.position;
        Vector3 point=feet-avatar.forward*1.46f+Vector3.up*1.46f;
        if(Physics.Linecast(feet+Vector3.up*1.35f,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            point=feet-avatar.forward*.79f+avatar.right*.55f+Vector3.up*1.46f;
        if(Physics.Linecast(feet+Vector3.up*1.35f,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            return;
        rearCamera.transform.SetPositionAndRotation(point,Quaternion.LookRotation(feet+Vector3.up*1.25f-point));
        RenderCamera(capture,true);
        Album.AddScriptedPhoto("n6.unknown.photograph",capture);
    }

    void RenderCamera(RenderTexture target,bool photograph)
    {
        if(anomalousFill!=null)anomalousFill.enabled=true;
        if(hiddenFromAnomalousView!=null)
            for(int i=0;i<hiddenFromAnomalousView.Length;i++)
            {
                var item=hiddenFromAnomalousView[i];
                if(item==null)continue;
                previousVisibility[i]=item.forceRenderingOff;
                item.forceRenderingOff=true;
            }
        try{PhoneCameraSubject.Render(rearCamera,target,photograph);}
        finally
        {
            if(anomalousFill!=null)anomalousFill.enabled=false;
            if(hiddenFromAnomalousView!=null)
                for(int i=0;i<hiddenFromAnomalousView.Length;i++)
                    if(hiddenFromAnomalousView[i]!=null)hiddenFromAnomalousView[i].forceRenderingOff=previousVisibility[i];
        }
    }

    bool PrepareCamera()
    {
        if(eyes==null||rearLens==null||liveImage==null)return false;
        if(rearCamera==null)
        {
            var host=new GameObject("Phone rear camera");
            host.transform.SetParent(transform,false);
            rearCamera=host.AddComponent<Camera>();
            rearCamera.CopyFrom(eyes);
            rearCamera.enabled=false;
            rearCamera.targetTexture=null;
            rearCamera.allowMSAA=false;
            rearCamera.useOcclusionCulling=false;
            rearCamera.clearFlags=eyes.clearFlags;
            rearCamera.nearClipPlane=.033f;
            rearCamera.aspect=(float)PhonePhotoAlbum.Width/PhonePhotoAlbum.Height;
            var owner=eyes.GetUniversalAdditionalCameraData();
            var settings=rearCamera.GetUniversalAdditionalCameraData();
            settings.renderPostProcessing=owner.renderPostProcessing;
            settings.volumeLayerMask=owner.volumeLayerMask;
            settings.volumeTrigger=rearCamera.transform;
        }
        rearCamera.cullingMask=(eyes.cullingMask&~(1<<5)&~(1<<30))|PhoneCameraSubject.Mask;
        if(anomalousView!=null)rearCamera.transform.SetPositionAndRotation(anomalousView.position,anomalousView.rotation);
        else
        {
            phone.RearPose(rearLens,out Vector3 position,out Quaternion rotation);
            rearCamera.transform.SetPositionAndRotation(position,rotation);
        }
        rearCamera.fieldOfView=2*Mathf.Atan(Mathf.Tan(31*Mathf.Deg2Rad)/zoom)*Mathf.Rad2Deg;
        return true;
    }

    static RenderTexture Frame(string title)
    {
        var frame=new RenderTexture(PhonePhotoAlbum.Width,PhonePhotoAlbum.Height,24,RenderTextureFormat.ARGB32){name=title};
        frame.Create();
        return frame;
    }

    void FadeShutter()
    {
        if(shutterFlash==null)return;
        var color=shutterFlash.color;
        color.a=Mathf.Clamp01((flashUntil-Time.unscaledTime)/.14f)*(GameOptions.Current.reducedFlashing?.12f:.52f);
        shutterFlash.color=color;
    }

    void UpdateAimCursor(bool active)
    {
        if(aiming==active)return;
        aiming=active;
        if(active){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;return;}
        if(controls!=null&&controls.IsOpen&&!GameShell.Paused&&InteractionScanner.Active?.documentOpen!=true)
        {
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }
    }

    static void Release(ref RenderTexture target)
    {
        if(target==null)return;
        target.Release();
        Destroy(target);
        target=null;
    }

    void OnDisable()
    {
        UpdateAimCursor(false);
        takeRequested=false;
        if(worldFlash!=null)worldFlash.intensity=0;
        if(liveImage!=null)liveImage.texture=null;
        if(galleryImage!=null)galleryImage.texture=null;
        Release(ref preview);
        Release(ref capture);
    }

    void OnDestroy()=>localAlbum.Clear();
}
