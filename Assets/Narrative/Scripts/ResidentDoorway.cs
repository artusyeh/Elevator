using System;
using System.Collections;
using UnityEngine;

internal static class ResidentDoorway
{
    internal static IEnumerator Answer(RoomAccessLock access,Transform resident,Func<IEnumerator> speak)
    {
        var inner=access?.entrance;
        if(inner==null||resident==null)yield break;
        var gate=access.gate;
        var actor=resident.GetComponent<NarrativeActor>();
        var original=resident.position;
        bool doorClosed=!inner.open,doorLocked=inner.locked;
        bool gateClosed=gate!=null&&!gate.open,gateLocked=gate!=null&&gate.locked;
        Vector3 sill=access.transform.position;
        var outward=sill.x<0?Vector3.right:Vector3.left;
        var inside=sill-outward*.72f+Vector3.up*.09f;
        var hallway=sill+outward*.58f+Vector3.up*.025f;
        try
        {
            if(actor!=null){actor.Restore(inside,0,false);actor.model.SetActive(true);}
            else resident.position=inside;
            resident.rotation=Quaternion.LookRotation(outward);
            resident.gameObject.SetActive(true);
            if(actor==null)NightTwoScene.PlayClip(resident.gameObject,"Idle");

            yield return new WaitForSeconds(.29f);
            inner.SetLocked(false);
            inner.open=true;
            yield return WaitForLeaf(inner.leaf,inner.openingAngle,inner.degreesPerSecond);
            if(gate!=null)
            {
                gate.locked=false;
                gate.open=true;
                yield return WaitForLeaf(gate.leaf,gate.openingAngle,gate.degreesPerSecond);
            }
            yield return Walk(resident,actor,hallway);
            if(Vector3.Dot(resident.position-hallway,outward)<-.13f)
            {
                // Allow the conversation at the threshold if Aki is standing in the doorway.
                if(Vector3.Distance(resident.position,sill)>.42f)
                {
                    StoryDirector.Active?.Presentation.Notify("Give them room to open the door, then knock again.");
                    yield break;
                }
            }
            yield return speak();
            yield return Walk(resident,actor,new Vector3(hallway.x,hallway.y,sill.z));
            yield return Walk(resident,actor,inside);
            if(gateClosed&&gate!=null)
            {
                gate.open=false;
                yield return WaitForLeaf(gate.leaf,0,gate.degreesPerSecond);
            }
        }
        finally
        {
            if(resident!=null)
            {
                if(actor!=null){actor.StopWalking();actor.Restore(original,0,false);}
                else resident.position=original;
                resident.gameObject.SetActive(false);
            }
            if(inner!=null){inner.SetLocked(doorLocked);inner.open=!doorClosed;}
            if(gate!=null){gate.open=!gateClosed;gate.locked=gateLocked;}
        }
    }

    static IEnumerator WaitForLeaf(Transform leaf,float angle,float speed)
    {
        var rotation=Quaternion.Euler(0,angle,0);
        for(float t=0;leaf!=null&&Quaternion.Angle(leaf.localRotation,rotation)>4&&t<Mathf.Abs(angle)/Mathf.Max(speed,1)+1.45f;t+=Time.deltaTime)
            yield return null;
    }

    static IEnumerator Walk(Transform resident,NarrativeActor actor,Vector3 destination)
    {
        if(actor!=null)
        {
            actor.Follow(new[]{destination},tolerance:.065f);
            for(float t=0;actor.Walking&&t<3.1f;t+=Time.deltaTime)yield return null;
            actor.StopWalking();
            yield break;
        }
        var direction=Vector3.ProjectOnPlane(destination-resident.position,Vector3.up);
        if(direction.sqrMagnitude<.008f)yield break;
        resident.rotation=Quaternion.LookRotation(direction);
        NightTwoScene.PlayClip(resident.gameObject,"Walk");
        while(Vector3.Distance(resident.position,destination)>.025f)
        {
            resident.position=Vector3.MoveTowards(resident.position,destination,Time.deltaTime*.92f);
            yield return null;
        }
        NightTwoScene.PlayClip(resident.gameObject,"Idle");
    }

    internal static IEnumerator Talk(StoryDirector story,string id,Transform speaker,Action started=null,Action finished=null)
    {
        if(!story.PlayConversation(id,speaker,finished))yield break;
        started?.Invoke();
        while(story.Dialogue.Has(id))yield return null;
    }
}
