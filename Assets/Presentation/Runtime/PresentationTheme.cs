using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public enum LoadingStyle { Brush, Indicator, Seam, NightMarks, Chapter }
public enum ElevatorGlimpse { Fabric, PartialFace, Face, Lingering }

[CreateAssetMenu(menuName="Elevator/Presentation Theme")]
public sealed class PresentationTheme : ScriptableObject
{
    public Font logo, serif, smallCaps;
    public Texture2D brush, shade, scratch, track, seam;
    public AudioMixer mixer;
    public Color paper=new Color(.88f,.845f,.75f);
    public Color muted=new Color(.62f,.62f,.55f);
    public Color ink=new Color(.48f,.16f,.14f);
    public MenuShot[] backgrounds;
    public static PresentationTheme Current=>Resources.Load<PresentationTheme>("Presentation/Game Presentation");
}

[Serializable]public sealed class MenuShot
{
    public string id,scene,anchor;
    [Range(0,7)]public int reachedNight;
    [Range(0,7)]public int completedNight;
    public float weight=1, fieldOfView=54;
    public Vector3 eye,lookAt;
    public float exposure,contrast,saturation,drift=1,ambienceScale=1;
    public Color lightTint=Color.white;
    [Range(0,2)]public float lightScale=1;
    public string revealObject;
    [Min(0)] public float revealDelay=12;
    [Min(.25f)] public float revealSeconds=3;
    public ElevatorGlimpse glimpse;
    public bool indicatorFault;
}

internal static class PresentationUI
{
    public static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max,Vector2 offset,Vector2 size)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin=min;rect.anchorMax=max;rect.pivot=new Vector2(.5f,.5f);
        rect.anchoredPosition=offset;rect.sizeDelta=size;
        return rect;
    }

    public static RectTransform Fill(string name,Transform parent)=>
        Rect(name,parent,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);

    public static Text Text(RectTransform rect,Font font,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {
        var label=rect.gameObject.AddComponent<Text>();
        label.font=font;label.text=value;label.fontSize=size;label.alignment=align;
        label.color=color;label.raycastTarget=false;
        return label;
    }
    public static RawImage Ink(RectTransform rect,Texture texture,Color color)
    {
        var image=rect.gameObject.AddComponent<RawImage>();
        image.texture=texture;image.color=color;image.raycastTarget=false;
        return image;
    }
    public static Material RevealMaterial(RawImage ink)
    {
        var shader=Resources.Load<Shader>("Presentation/Dry Ink Reveal");
        if(shader==null)return null;
        var material=new Material(shader);
        material.SetFloat("_Sweep",0);
        ink.material=material;
        return material;
    }
    public static Canvas Canvas(GameObject host,int order)
    {
        var obj=new GameObject("Presentation Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        obj.transform.SetParent(host.transform,false);
        var canvas=obj.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=order;
        var scaler=obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight=.5f;
        return canvas;
    }
}
