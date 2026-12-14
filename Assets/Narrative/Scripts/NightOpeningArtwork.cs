using UnityEngine;
using UnityEngine.UI;

// Only enabled by NarrativePresentation.Opening; closing and other fades stay black.
public sealed class NightOpeningArtwork : MonoBehaviour
{
    [Header("Opening motion")]
    [Min(.01f)] public float fadeInSeconds=.9f;
    [Range(1,1.25f)] public float endZoom=1.225f;
    [Header("Overlay flicker")]
    public Vector2 flickerGapSeconds=new Vector2(1.1f,2.4f);
    public Vector2 flickerOnSeconds=new Vector2(.065f,.14f);
    RectTransform surface;
    CanvasGroup artworkFade;
    RawImage baseArt,overlay;
    bool playing,overlayOn,ownsMute;
    float untilFlicker,previousVolume;
    float motionTime,zoomDuration,currentZoom=1;
    internal bool FadedIn=>!playing||motionTime>=Mathf.Max(.01f,fadeInSeconds);

    internal void Begin(int night,float duration=12)
    {
        End();
        EnsureSurface();
        baseArt.texture=Resources.Load<Texture2D>("Night Openings/N"+night);
        overlay.texture=Resources.Load<Texture2D>("Night Openings/N"+night+"-1");
        overlay.enabled=false;overlayOn=false;
        untilFlicker=.8f;
        motionTime=0;currentZoom=1;zoomDuration=Mathf.Max(.1f,duration);
        artworkFade.alpha=0;
        surface.gameObject.SetActive(baseArt.texture!=null);
        playing=true;
        previousVolume=AudioListener.volume;
        ownsMute=true;
        AudioListener.volume=0;
        UpdateCrop();
    }

    void EnsureSurface()
    {
        // Older scene prefabs use a fixed-size blackout. Stretch it so both opening and closing
        // cover the entire canvas on ultrawide and narrower displays as well.
        Stretch((RectTransform)transform);
        if(transform.Find("Black") is RectTransform black)Stretch(black);
        if(surface!=null)return;
        surface=new GameObject("Night opening illustration",typeof(RectTransform)).GetComponent<RectTransform>();
        surface.SetParent(transform,false);Stretch(surface);
        artworkFade=surface.gameObject.AddComponent<CanvasGroup>();
        artworkFade.interactable=false;artworkFade.blocksRaycasts=false;
        surface.SetSiblingIndex(1); // Above the black backing, below the existing monologue.
        baseArt=Image("Base artwork",surface);
        overlay=Image("Flicker overlay",surface);
    }

    static RawImage Image(string name,Transform parent)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);Stretch(rect);
        var image=rect.gameObject.AddComponent<RawImage>();
        image.color=Color.white;image.raycastTarget=false;
        return image;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        rect.offsetMin=rect.offsetMax=Vector2.zero;
    }

    void Update()
    {
        if(!playing)return;
        // Muting rather than pausing lets opening dialogue/voice timers complete normally.
        AudioListener.volume=0;
        TickMotion(Time.deltaTime);
    }

    internal void TickMotion(float dt)
    {
        if(!playing)return;
        dt=Mathf.Max(0,dt);
        motionTime+=dt;
        float fadeDuration=Mathf.Max(.01f,fadeInSeconds);
        artworkFade.alpha=Mathf.Clamp01(motionTime/fadeDuration);
        float zoomTime=Mathf.Max(0,motionTime-fadeDuration);
        // Linear scale, without easing or overshoot. Skipping keeps the current framing.
        currentZoom=Mathf.Lerp(1,Mathf.Clamp(endZoom,1,1.25f),Mathf.Clamp01(zoomTime/zoomDuration));
        UpdateCrop();
        if(zoomTime>0)TickFlicker(Mathf.Min(dt,zoomTime));
    }

    internal void TickFlicker(float dt)
    {
        if(!playing||overlay.texture==null||dt<=0)return;
        untilFlicker-=dt;
        if(untilFlicker>0)return;
        overlayOn=!overlayOn;
        overlay.enabled=overlayOn;
        var interval=overlayOn?flickerOnSeconds:flickerGapSeconds;
        float min=Mathf.Max(.03f,interval.x);
        untilFlicker=Random.Range(min,Mathf.Max(min,interval.y));
    }

    void UpdateCrop()
    {
        if(baseArt.texture==null)return;
        var crop=CoverUV(surface.rect.size,new Vector2(baseArt.texture.width,baseArt.texture.height));
        // The layers share the same viewport and crop; flickering never changes framing.
        float width=crop.width/currentZoom,height=crop.height/currentZoom;
        baseArt.uvRect=overlay.uvRect=new Rect((1-width)*.5f,(1-height)*.5f,width,height);
    }

    internal static Rect CoverUV(Vector2 viewport,Vector2 image)
    {
        if(viewport.x<=0||viewport.y<=0||image.x<=0||image.y<=0)return new Rect(0,0,1,1);
        float viewAspect=viewport.x/viewport.y,imageAspect=image.x/image.y;
        if(viewAspect>imageAspect)
        {
            float height=imageAspect/viewAspect;
            return new Rect(0,(1-height)*.5f,1,height);
        }
        float width=viewAspect/imageAspect;
        return new Rect((1-width)*.5f,0,width,1);
    }

    internal void End()
    {
        playing=false;overlayOn=false;
        motionTime=0;currentZoom=1;
        if(artworkFade!=null)artworkFade.alpha=0;
        if(overlay!=null){overlay.enabled=false;overlay.texture=null;}
        if(baseArt!=null)baseArt.texture=null;
        if(surface!=null)surface.gameObject.SetActive(false);
        if(!ownsMute)return;
        ownsMute=false;
        AudioListener.volume=previousVolume;
    }

    void OnDisable(){End();}
    void OnDestroy(){End();}
}
