using System;
using UnityEngine;

public sealed class MenuSetMark : MonoBehaviour
{
    public string shotId;
    public Transform eye,lookAt;
    public Light featured;
    public AudioSource ambience,roomTone;
    public TextMesh indicator;
    public MenuSetVariant[] variants;
    public Transform curtain;
    Vector3 curtainHome;
    float ambienceLevel,roomLevel,started;
    string normalIndicator;
    MenuShot playing;
    public float LightIntensity {get;private set;}
    public Color LightTint {get;private set;}
    void Awake()
    {
        if(featured!=null){LightIntensity=featured.intensity;LightTint=featured.color;}
        if(ambience!=null)ambienceLevel=ambience.volume;
        if(roomTone!=null)roomLevel=roomTone.volume;
        if(curtain!=null)curtainHome=curtain.localPosition;
        if(indicator!=null)normalIndicator=indicator.text;
        foreach(var variant in variants??Array.Empty<MenuSetVariant>())variant.Initialize();
    }
    public void ApplyShot(MenuShot shot)
    {
        playing=shot;
        started=Time.unscaledTime;
        foreach(var variant in variants??Array.Empty<MenuSetVariant>())variant.Apply(shot?.id);
        UpdateAudio(ambience,ambienceLevel);
        UpdateAudio(roomTone,roomLevel);
        if(indicator!=null)indicator.text=normalIndicator;
    }
    void UpdateAudio(AudioSource source,float volume)
    {
        if(source==null)return;
        GameOptions.Route(source,"Ambient");
        if(playing!=null)
        {
            source.volume=volume*playing.ambienceScale;
            if(!source.isPlaying)source.Play();
        }
        else if(source.isPlaying)source.Stop();
    }
    void Update()
    {
        if(playing==null)return;
        float time=Time.unscaledTime-started;
        if(curtain!=null&&curtain.gameObject.activeInHierarchy)
            curtain.localPosition=curtainHome+Vector3.right*(Mathf.Sin(time*.68f)*.035f);
        if(indicator!=null&&playing.indicatorFault)
            indicator.text=time%16>9&&time%16<11.3f&&!GameOptions.Current.reducedFlashing?"–":normalIndicator;
    }
}

[Serializable]
public sealed class MenuSetVariant
{
    public string[] shots;
    public GameObject detail;
    public Transform moved;
    public Vector3 moveBy,turnBy;
    Vector3 position;
    Quaternion rotation;
    public void Initialize()
    {
        if(moved==null)return;
        position=moved.localPosition;
        rotation=moved.localRotation;
    }
    public void Apply(string id)
    {
        bool show=id!=null&&Array.IndexOf(shots,id)>=0;
        if(detail!=null)detail.SetActive(show);
        if(moved==null)return;
        moved.localPosition=show?position+moveBy:position;
        moved.localRotation=show?rotation*Quaternion.Euler(turnBy):rotation;
    }
}
