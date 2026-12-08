using UnityEngine;
using System.Collections.Generic;

internal sealed class HasshakuPlacement : MonoBehaviour
{
    static readonly HashSet<HasshakuPlacement> present=new();
    internal bool reactionEnabled=true;
    internal static bool AnyPresent
    {
        get{foreach(var item in present)if(item!=null&&item.isActiveAndEnabled&&item.reactionEnabled)return true;return false;}
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPresence(){present.Clear();}
    void OnEnable(){present.Add(this);}
    void OnDisable(){present.Remove(this);}
    internal const float OutdoorHeight=5.65f;
    internal const float IndoorHeight=3.32f;
    float soleOffset,shoeReference;
    Transform leftFoot,rightFoot;

    internal static HasshakuPlacement Fit(GameObject model,float metres)
    {
        var anchor=model.AddComponent<HasshakuPlacement>();
        var renderers=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var baked=new Mesh();
        float bottom=float.PositiveInfinity,top=float.NegativeInfinity;
        foreach(var renderer in renderers)
        {
            if(renderer.name!="Body")continue;
            renderer.BakeMesh(baked,true);
            foreach(var vertex in baked.vertices)
            {
                float height=renderer.transform.TransformPoint(vertex).y-model.transform.position.y;
                bottom=Mathf.Min(bottom,height);
                top=Mathf.Max(top,height);
            }
        }
        Destroy(baked);
        foreach(var hat in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            if(hat.name=="Hat")top=Mathf.Max(top,hat.bounds.max.y-model.transform.position.y);
        }
        if(top-bottom>.10f&&float.IsFinite(bottom))
        {
            float scale=metres/(top-bottom);
            model.transform.localScale*=scale;
            anchor.soleOffset=-bottom*scale;
        }
        foreach(var joint in model.GetComponentsInChildren<Transform>(true))
        {
            if(joint.name=="DEF_Toes.L")anchor.leftFoot=joint;
            if(joint.name=="DEF_Toes.R")anchor.rightFoot=joint;
        }
        anchor.shoeReference=anchor.LowestFoot();
        return anchor;
    }

    float LowestFoot()
        => leftFoot!=null&&rightFoot!=null?Mathf.Min(leftFoot.position.y,rightFoot.position.y)-transform.position.y:0;

    internal void PlaceOnSurface(Vector3 point,Vector3 normal)
        =>transform.position=point+normal*soleOffset;

    internal void Place(Vector3 point,bool sampleStreet=false)
    {
        if(sampleStreet&&Physics.Raycast(point+Vector3.up*.44f,Vector3.down,out var ground,.85f,
            ~PhoneCameraSubject.Mask,QueryTriggerInteraction.Ignore)&&ground.normal.y>.72f&&Mathf.Abs(ground.point.y-point.y)<.23f)
            point.y=ground.point.y;
        // Keep the planted foot near its calibrated sole height without canceling the lifted step.
        float adjustment=Mathf.Clamp(shoeReference-LowestFoot(),-.12f,.12f);
        transform.position=point+Vector3.up*(soleOffset+adjustment);
    }
}
