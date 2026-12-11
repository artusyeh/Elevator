using System;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(340)]
internal sealed class SatoAppearance : MonoBehaviour
{
    internal const float Height=1.43f;
    internal bool LookingAtPlayer {get;set;}
    Transform facingRoot,upperSpine,head;
    NarrativeActor walker;
    Quaternion unposedSpine,posedSpine;
    Quaternion unposedHead,posedHead;
    bool hasPose;
    bool hasHeadPose;

    internal static void Fit(GameObject model,Transform facingRoot)
    {
        var meshes=model.GetComponentsInChildren<Renderer>();
        if(meshes.Length==0)return;
        var bounds=meshes[0].bounds;
        foreach(var mesh in meshes)bounds.Encapsulate(mesh.bounds);
        var unitScale=model.transform.localScale*(Height/Mathf.Max(.10f,bounds.size.y));
        model.transform.localScale=Vector3.Scale(unitScale,new Vector3(1.20f,1,1.24f));
        var appearance=model.AddComponent<SatoAppearance>();
        appearance.facingRoot=facingRoot;
        var parts=model.GetComponentsInChildren<Transform>(true);
        appearance.upperSpine=parts.FirstOrDefault(part=>part.name.EndsWith("Spine1",StringComparison.OrdinalIgnoreCase)||
            part.name.EndsWith("Spine01",StringComparison.OrdinalIgnoreCase)||part.name.EndsWith("Spine02",StringComparison.OrdinalIgnoreCase)||
            part.name.Equals("Chest",StringComparison.OrdinalIgnoreCase));
        appearance.head=parts.FirstOrDefault(part=>part.name.Equals("Head",StringComparison.OrdinalIgnoreCase));
    }

    internal bool TurnToPlayer(float seconds)
    {
        var player=InteractionScanner.Active;
        if(player==null||facingRoot==null)return true;
        var direction=Vector3.ProjectOnPlane(player.transform.position-facingRoot.position,Vector3.up);
        if(direction.sqrMagnitude<.14f||direction.sqrMagnitude>18f)return true;
        var facing=Quaternion.LookRotation(direction);
        facingRoot.rotation=Quaternion.RotateTowards(facingRoot.rotation,facing,185*seconds);
        return Quaternion.Angle(facingRoot.rotation,facing)<12f;
    }

    void LateUpdate()
    {
        if(facingRoot==null)return;
        if(walker==null)walker=facingRoot.GetComponent<NarrativeActor>();
        if(LookingAtPlayer&&walker?.Walking!=true)TurnToPlayer(Time.deltaTime);
        Lean(upperSpine,9f,ref unposedSpine,ref posedSpine,ref hasPose);
        Lean(head,-6f,ref unposedHead,ref posedHead,ref hasHeadPose);
    }

    void Lean(Transform joint,float degrees,ref Quaternion original,ref Quaternion result,ref bool sampled)
    {
        if(joint==null)return;
        var current=joint.localRotation;
        if(!sampled||Quaternion.Angle(result,current)>.05f)original=current;
        joint.localRotation=original;
        joint.rotation=Quaternion.AngleAxis(degrees,facingRoot.right)*joint.rotation;
        result=joint.localRotation;
        sampled=true;
    }
}
