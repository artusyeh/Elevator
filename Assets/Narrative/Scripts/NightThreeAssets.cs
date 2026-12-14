using System.Linq;
using UnityEngine;

public sealed class NightThreeAssets : ScriptableObject
{
    public GameObject figure,passenger;
    public SkinnedMeshRenderer uprightGown;
    public AudioClip infant,breathing,impact,knock,po;
    [SerializeField] internal HorrorScore.Cue alleyAppearance, officeAppearance;
    public AudioClip[] figureFootsteps;
    [SerializeField] Material closeHair;
    [SerializeField] Mesh closeHairCurtain,closeHairClumps;

    internal bool FitUprightGown(GameObject model)
    {
        if(uprightGown==null)return false;
        var dress=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(item=>item.name==uprightGown.name);
        if(dress==null)return false;
        var rig=model.GetComponentsInChildren<Transform>(true).GroupBy(bone=>bone.name)
            .Where(matches=>matches.Count()==1).ToDictionary(matches=>matches.Key,matches=>matches.First());
        var bones=uprightGown.bones.Select(bone=>rig.TryGetValue(bone.name,out var joint)?joint:null).ToArray();
        if(bones.Any(bone=>bone==null))return false;
        dress.sharedMesh=uprightGown.sharedMesh;
        dress.bones=bones;
        dress.localBounds=uprightGown.localBounds;
        return true;
    }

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
