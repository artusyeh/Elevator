using UnityEngine;

internal static class NarrativeSfx
{
    internal static float Level(float authoredLevel)=>Mathf.Min(1,Mathf.Max(0,authoredLevel)*1.60f);

    internal static void Route(AudioSource source)=>GameOptions.Route(source,"Spatial Events","Effects");

    internal static void RouteIfSpatial(AudioSource source)
    {
        if(source!=null&&source.spatialBlend>0)Route(source);
    }
}
