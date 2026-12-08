using System;
using System.Collections;
using UnityEngine;

internal static class GuardDouble
{
    internal static GameObject Place(Transform owner,string name,Vector3 floor,Vector3 heading,Camera viewer=null)
    {
        var prefab=Resources.Load<GameObject>("Aki/Aki Player Body");
        if(prefab==null)return null;
        var clone=UnityEngine.Object.Instantiate(prefab,owner,false);
        clone.name=name;
        var forward=Vector3.ProjectOnPlane(heading,Vector3.up);
        clone.transform.SetPositionAndRotation(floor,forward.sqrMagnitude>.001f?Quaternion.LookRotation(forward):Quaternion.identity);
        var rest=Resources.Load<AnimationClip>("Narrative/Deaths/Aki Distortion");
        if(rest!=null)rest.SampleAnimation(clone,0);
        foreach(var animator in clone.GetComponentsInChildren<Animator>())animator.enabled=false;
        foreach(var mesh in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(mesh.name.StartsWith("Aki_FirstPerson",StringComparison.Ordinal))mesh.enabled=false;
        foreach(var collider in clone.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        if(viewer!=null)
        {
            var subject=clone.AddComponent<PhoneCameraSubject>();
            subject.appearance=PhoneCameraSubject.Appearance.PhotographOnly;
            subject.additionalViewers=new[]{viewer};
        }
        return clone;
    }

    internal static IEnumerator Approach(GameObject clone,float seconds)
    {
        var body=clone.transform;
        var animator=clone.GetComponentInChildren<Animator>();
        if(animator==null||!animator.isHuman)yield break;
        var left=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var right=animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        var leftKnee=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        var rightKnee=animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        if(left==null||right==null||leftKnee==null||rightKnee==null)yield break;
        var leftRest=left.localRotation;
        var rightRest=right.localRotation;
        var leftKneeRest=leftKnee.localRotation;
        var rightKneeRest=rightKnee.localRotation;
        var leftAxis=left.InverseTransformDirection(body.right);
        var rightAxis=right.InverseTransformDirection(body.right);
        var leftKneeAxis=leftKnee.InverseTransformDirection(body.right);
        var rightKneeAxis=rightKnee.InverseTransformDirection(body.right);
        for(float t=0;t<seconds;t+=Time.deltaTime)
        {
            float stride=Mathf.Min(.06f,Time.deltaTime*.78f);
            var next=body.position+body.forward*stride;
            if(Physics.CapsuleCast(body.position+Vector3.up*.31f,body.position+Vector3.up*1.50f,.22f,body.forward,stride+.13f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
               !Physics.Raycast(next+Vector3.up*.24f,Vector3.down,out var ground,.47f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||ground.normal.y<.72f)break;
            body.position=ground.point;
            float phase=Mathf.Sin(t*7.8f)*Mathf.Min(Mathf.Clamp01(t/.19f),Mathf.Clamp01((seconds-t)/.22f));
            left.localRotation=leftRest*Quaternion.AngleAxis(phase*13,leftAxis);
            right.localRotation=rightRest*Quaternion.AngleAxis(-phase*13,rightAxis);
            leftKnee.localRotation=leftKneeRest*Quaternion.AngleAxis(Mathf.Max(0,phase)*11,leftKneeAxis);
            rightKnee.localRotation=rightKneeRest*Quaternion.AngleAxis(Mathf.Max(0,-phase)*11,rightKneeAxis);
            yield return null;
        }
        left.localRotation=leftRest;
        right.localRotation=rightRest;
        leftKnee.localRotation=leftKneeRest;
        rightKnee.localRotation=rightKneeRest;
    }
}
