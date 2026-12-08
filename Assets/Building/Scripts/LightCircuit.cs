using System.Collections.Generic;
using UnityEngine;

public sealed class LightCircuit : MonoBehaviour
{
    public PowerCircuit circuit;
    [Tooltip("Optional upstream supply, such as the floor breaker, for a local room switch.")]
    public PowerCircuit supplyCircuit;
    public Light[] lights;
    public Renderer[] emitters;
    struct Surface{public Renderer renderer;public int slot;public Color emission,color;}
    readonly List<Surface> surfaces=new List<Surface>();
    bool[] original;
    float sceneLevel=1;
    float[] sceneIntensities;
    public bool Powered=>BuildingPower.IsPowered(circuit)&&BuildingPower.IsPowered(supplyCircuit);
    public void SetSceneLevel(float value)
    {
        value=Mathf.Clamp01(value);
        if(Mathf.Approximately(value,sceneLevel))return;
        if(sceneIntensities==null)
        {
            sceneIntensities=new float[lights.Length];
            for(int i=0;i<lights.Length;i++)if(lights[i]!=null)sceneIntensities[i]=lights[i].intensity;
        }
        sceneLevel=value;
        for(int i=0;i<lights.Length;i++)if(lights[i]!=null)lights[i].intensity=sceneIntensities[i]*sceneLevel;
        if(Mathf.Approximately(sceneLevel,1))sceneIntensities=null;
        Apply();
    }
    void OnEnable()
    {
        if(!Application.isPlaying)return;
        if(original==null)
        {
            original=new bool[lights.Length];for(int i=0;i<lights.Length;i++)original[i]=lights[i]!=null&&lights[i].enabled;
            CaptureEmissionSurfaces();
        }
        BuildingPower.Changed+=Apply;Apply();
    }
    void OnDisable(){BuildingPower.Changed-=Apply;}
    void CaptureEmissionSurfaces()
    {
        surfaces.Clear();if(emitters==null)return;
        foreach(var r in emitters)if(r!=null)for(int i=0;i<r.sharedMaterials.Length;i++)
        {var m=r.sharedMaterials[i];if(m!=null&&m.HasProperty("_EmissionColor")&&m.GetColor("_EmissionColor").maxColorComponent>.001f)surfaces.Add(new Surface{renderer=r,slot=i,emission=m.GetColor("_EmissionColor"),color=m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):Color.white});}
    }
    public void RefreshEmissionSurfaces(){if(!Application.isPlaying||original==null)return;CaptureEmissionSurfaces();Apply();}
    public void Apply()
    {
        if(original==null)return;bool on=Powered;
        for(int i=0;i<lights.Length;i++)if(lights[i]!=null)lights[i].enabled=on&&original[i]&&sceneLevel>.04f;
        var block=new MaterialPropertyBlock();foreach(var surface in surfaces)if(surface.renderer!=null)
        {surface.renderer.GetPropertyBlock(block,surface.slot);block.SetColor("_EmissionColor",on?surface.emission*sceneLevel:Color.black);block.SetColor("_BaseColor",surface.color*(on?Mathf.Lerp(.28f,1,sceneLevel):.28f));surface.renderer.SetPropertyBlock(block,surface.slot);block.Clear();}
    }
}
