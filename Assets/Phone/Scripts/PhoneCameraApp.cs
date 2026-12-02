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
            PhoneCameraSubject.Render(rearCamera,preview,false);
            liveImage.texture=preview;
        }
    }

    public void RequestCapture()
    {
        if(IsLive)takeRequested=true;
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
        galleryImage.enabled=count!=0;
        emptyGallery.enabled=count==0;
        galleryCounter.text=count>0?$"{photoIndex+1} / {count}":"";
        previousButton.interactable=photoIndex>0;
        forwardButton.interactable=count>0&&photoIndex<count-1;
    }

    void TakePhoto()
    {
        if(!PrepareCamera())return;
        if(capture==null)capture=Frame("Phone Camera Photograph");
        PhoneCameraSubject.Render(rearCamera,capture,true);
        Album.AddCapture(capture);
        PhoneCameraSubject.NotifyPhotographed(rearCamera);
        Release(ref capture);
        if(shutterFlash!=null)flashUntil=Time.unscaledTime+.14f;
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
        rearCamera.transform.SetPositionAndRotation(rearLens.position,phone.visual.rotation);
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
        color.a=Mathf.Clamp01((flashUntil-Time.unscaledTime)/.14f)*.52f;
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
        if(liveImage!=null)liveImage.texture=null;
        if(galleryImage!=null)galleryImage.texture=null;
        Release(ref preview);
        Release(ref capture);
    }

    void OnDestroy()=>localAlbum.Clear();
}
