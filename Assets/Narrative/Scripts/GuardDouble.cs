using System;
using System.Collections;
using UnityEngine;
using AlleyStudy;

internal static class GuardDouble
{
    internal static GameObject Place(Transform owner,string name,Vector3 floor,Vector3 heading,Camera viewer=null)
    {
        var prefab=Resources.Load<GameObject>("Aki/Aki Player Body");
        if(prefab==null)return null;
        var clone=UnityEngine.Object.Instantiate(prefab,owner,false);
        clone.name=name;
        AkiPlayerVisual.MatchPlayerScale(clone.transform);
        var forward=Vector3.ProjectOnPlane(heading,Vector3.up);
        clone.transform.SetPositionAndRotation(floor,forward.sqrMagnitude>.001f?Quaternion.LookRotation(forward):Quaternion.identity);
        foreach(var animator in clone.GetComponentsInChildren<Animator>())animator.enabled=false;
        foreach(var mesh in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(mesh.name.StartsWith("Aki_FirstPerson",StringComparison.Ordinal))mesh.enabled=false;
        foreach(var collider in clone.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        AkiPlayerVisual.BindDouble(clone);
        if(viewer!=null)
        {
            var subject=clone.AddComponent<PhoneCameraSubject>();
            subject.appearance=PhoneCameraSubject.Appearance.PhotographOnly;
            subject.additionalViewers=new[]{viewer};
        }
        return clone;
    }

    internal static IEnumerator Approach(GameObject clone,float seconds,Vector3? destination=null,bool bootSounds=false)
    {
        var body=clone.transform;
        var visual=clone.GetComponent<AkiPlayerVisual>();
        var feet=bootSounds?(clone.GetComponent<AkiFootsteps>()??clone.AddComponent<AkiFootsteps>()):null;
        for(float t=0;t<seconds;t+=Time.deltaTime)
        {
            float dt=Time.deltaTime;
            if(dt<=0){yield return null;continue;}
            var offset=destination.HasValue?Vector3.ProjectOnPlane(destination.Value-body.position,Vector3.up):body.forward;
            if(offset.sqrMagnitude<.011f)break;
            var direction=offset.normalized;
            body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(direction),210*dt);
            if(Vector3.Angle(body.forward,direction)>26){yield return null;continue;}
            float ease=Mathf.Min(Mathf.SmoothStep(.35f,1,t/.26f),Mathf.SmoothStep(.32f,1,(seconds-t)/.24f));
            float step=Mathf.Min(offset.magnitude,1.17f*ease*dt);
            var heading=body.forward;
            if(!TryStep(body.position,heading,step,out var next))break;
            body.position=next;
            if(visual!=null)
            {
                int before=Mathf.FloorToInt(visual.GaitPhase*2);
                visual.PoseDouble(step/dt,dt);
                if(feet!=null&&before!=Mathf.FloorToInt(visual.GaitPhase*2))feet.Plant(body.position,false,false);
            }
            yield return null;
        }
        visual?.PoseDouble(0,0);
    }

    internal static void StartPhoneCall(GameObject clone)
    {
        var phone=Resources.Load<GameObject>("Phone/Phone");
        var handset=phone?.transform.Find("Presentation Rig/Replaceable Phone Model");
        clone.GetComponent<AkiPlayerVisual>()?.HoldPhoneToEar(handset);
    }

    internal static Vector3 ClearApproach(Vector3 from,Vector3 destination,float limit)
    {
        var path=Vector3.ProjectOnPlane(destination-from,Vector3.up);
        if(path.sqrMagnitude<.02f)return from;
        float length=Mathf.Min(path.magnitude,limit);
        var best=from;
        float bestProgress=0;
        foreach(float angle in new[]{0f,18f,-18f,36f,-36f,57f,-57f,76f,-76f})
        {
            var direction=Quaternion.Euler(0,angle,0)*path.normalized;
            var point=from;
            for(float travelled=0;travelled<length;)
            {
                float step=Mathf.Min(.29f,length-travelled);
                if(!TryStep(point,direction,step,out var next))break;
                travelled+=step;
                point=next;
            }
            float progress=Vector3.Dot(point-from,path.normalized);
            if(progress<=bestProgress)continue;
            best=point;
            bestProgress=progress;
        }
        return best;
    }

    static bool TryStep(Vector3 from,Vector3 direction,float distance,out Vector3 next)
    {
        next=from+direction*distance;
        if(Physics.CapsuleCast(from+Vector3.up*.31f,from+Vector3.up*1.50f,.22f,direction,distance+.055f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
           !Physics.Raycast(next+Vector3.up*.33f,Vector3.down,out var ground,.65f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||ground.normal.y<.69f)return false;
        next=ground.point;
        return true;
    }
}
