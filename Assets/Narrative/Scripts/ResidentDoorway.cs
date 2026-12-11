using System;
using System.Collections;
using UnityEngine;

internal static class ResidentDoorway
{
    internal static IEnumerator Answer(RoomAccessLock access,Transform resident,Func<IEnumerator> speak) =>
        UseDoorway(access,resident,speak,null);

    internal static IEnumerator ReturnHome(RoomAccessLock access,NarrativeActor resident,Vector3[] approach) =>
        UseDoorway(access,resident.transform,null,approach);

    static IEnumerator UseDoorway(RoomAccessLock access,Transform resident,Func<IEnumerator> speak,Vector3[] approach)
    {
        var inner=access?.entrance;
        if(inner==null||resident==null)yield break;
        var gate=access.gate;
        var actor=resident.GetComponent<NarrativeActor>();
        var sato=resident.GetComponentInChildren<SatoAppearance>(true);
        bool doorClosed=!inner.open,doorLocked=inner.locked;
        bool gateClosed=gate!=null&&!gate.open,gateLocked=gate!=null&&gate.locked;
        Vector3 sill=access.transform.position;
        var outward=sill.x<0?Vector3.right:Vector3.left;
        var inside=sill-outward*.72f+Vector3.up*.09f;
        var clearOfDoor=access.roomNumber=="503"?inside-outward*.52f:inside;
        var hallway=sill+outward*.58f+Vector3.up*.025f;
        try
        {
            if(speak!=null)
            {
                if(actor!=null){actor.Restore(inside,0,false);actor.model.SetActive(true);}
                else resident.position=inside;
                resident.rotation=Quaternion.LookRotation(outward);
                resident.gameObject.SetActive(true);
                if(actor==null)NightTwoScene.PlayClip(resident.gameObject,"Idle");

                yield return new WaitForSeconds(.29f);
                yield return OpenDoor(inner);
                yield return OpenGate(gate);
                yield return Walk(resident,actor,hallway);
                if(Vector3.Dot(resident.position-hallway,outward)<-.13f&&Vector3.Distance(resident.position,sill)>.42f)
                    StoryDirector.Active?.Presentation.Notify("Give them room to open the door, then knock again.");
                else if(sato!=null)
                {
                    for(float t=0;t<.90f;t+=Time.deltaTime)
                    {
                        if(sato.TurnToPlayer(Time.deltaTime))break;
                        yield return null;
                    }
                    sato.LookingAtPlayer=true;
                    yield return speak();
                    sato.LookingAtPlayer=false;
                }
                else yield return speak();
            }
            else
            {
                foreach(var point in approach)
                    yield return Walk(resident,actor,point,waitForClearance:true);
                yield return Walk(resident,actor,hallway,waitForClearance:true);
                yield return OpenGate(gate);
                yield return OpenDoor(inner);
            }
            if(Vector3.Dot(resident.position-sill,outward)>.18f&&Mathf.Abs(resident.position.z-sill.z)>.18f)
                yield return Walk(resident,actor,hallway,waitForClearance:true);
            yield return Walk(resident,actor,clearOfDoor,waitForClearance:true);
            if(gateClosed&&gate!=null)
            {
                gate.open=false;
                yield return WaitForLeaf(gate.leaf,0,gate.degreesPerSecond);
            }
            if(doorClosed)
            {
                inner.open=false;
                yield return WaitForLeaf(inner.leaf,0,inner.degreesPerSecond);
            }
        }
        finally
        {
            if(sato!=null)sato.LookingAtPlayer=false;
            if(resident!=null)
            {
                if(actor!=null)actor.StopWalking();
                resident.gameObject.SetActive(false);
            }
            if(inner!=null){inner.SetLocked(doorLocked);inner.open=!doorClosed;}
            if(gate!=null){gate.open=!gateClosed;gate.locked=gateLocked;}
        }
    }

    static IEnumerator OpenDoor(StairAccessDoor door)
    {
        door.SetLocked(false);
        door.open=true;
        yield return WaitForLeaf(door.leaf,door.openingAngle,door.degreesPerSecond);
    }

    static IEnumerator OpenGate(RoomGateLatch gate)
    {
        if(gate==null)yield break;
        gate.locked=false;
        gate.open=true;
        yield return WaitForLeaf(gate.leaf,gate.openingAngle,gate.degreesPerSecond);
    }

    static IEnumerator WaitForLeaf(Transform leaf,float angle,float speed)
    {
        var rotation=Quaternion.Euler(0,angle,0);
        float time=leaf!=null?Quaternion.Angle(leaf.localRotation,rotation)/Mathf.Max(speed,1)+.35f:0;
        for(float t=0;leaf!=null&&Quaternion.Angle(leaf.localRotation,rotation)>4&&t<time;t+=Time.deltaTime)
            yield return null;
    }

    static IEnumerator Walk(Transform resident,NarrativeActor actor,Vector3 destination,bool waitForClearance=false)
    {
        if(actor!=null)
        {
            actor.Follow(new[]{destination},tolerance:.065f);
            for(float t=0;actor.Walking&&(waitForClearance||t<3.1f);t+=Time.deltaTime)yield return null;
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
