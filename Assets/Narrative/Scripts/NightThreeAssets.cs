using UnityEngine;

public sealed class NightThreeAssets : ScriptableObject
{
    public GameObject figure,passenger;
    public AudioClip infant,breathing,impact,knock,po;
    [SerializeField] internal HorrorScore.Cue alleyAppearance, officeAppearance;
    public AudioClip[] figureFootsteps;
    [SerializeField] Material closeHair;
    [SerializeField] Mesh closeHairCurtain,closeHairClumps;

    internal void FitCloseHair(GameObject model,bool openFace=false)
    {
        if(closeHair==null||closeHairCurtain==null||closeHairClumps==null)return;
        foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(!renderer.name.StartsWith("Hair - ",System.StringComparison.Ordinal))continue;
            var mesh=renderer.name switch
            {
                "Hair - dense inner curtain surface" when !openFace=>closeHairCurtain,
                "Hair - middle clumps surface"=>closeHairClumps,
                _=>null
            };
            if(mesh==null){renderer.enabled=false;continue;}
            renderer.sharedMaterial=closeHair;
            renderer.sharedMesh=mesh;
            // The imported walk bounds miss the head during the bowed, close-range attack.
            renderer.updateWhenOffscreen=true;
            renderer.allowOcclusionWhenDynamic=false;
        }
    }
}
