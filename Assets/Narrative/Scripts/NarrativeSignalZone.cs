using UnityEngine;
[RequireComponent(typeof(BoxCollider))]
public sealed class NarrativeSignalZone : MonoBehaviour
{
    public string signal;
    public bool emitWhileInside;
    bool inside;
    public bool Contains(Transform player)
    {
        if(player==null||!isActiveAndEnabled)return false;
        var box=GetComponent<BoxCollider>();
        var at=player.position;
        // The office chair lowers the controller origin below the floor.
        if(signal=="office.zone"&&player.GetComponent<AlleyStudy.AlleyWalker>()?.seated==true)
            at+=Vector3.up*.5f;
        var p=transform.InverseTransformPoint(at)-box.center;
        var h=box.size*.5f;
        return Mathf.Abs(p.x)<=h.x&&Mathf.Abs(p.y)<=h.y&&Mathf.Abs(p.z)<=h.z;
    }
    public void Check(Transform player)
    {
        bool now=Contains(player);
        if(now&&(!inside||emitWhileInside)){StoryDirector.Signal(signal);if(StoryDirector.Active!=null)StoryDirector.Active.Publish(StoryEventKind.AreaEntered,signal);}
        if(inside&&!now&&StoryDirector.Active!=null)StoryDirector.Active.Publish(StoryEventKind.AreaLeft,signal);inside=now;
    }
    void Update(){var scanner=InteractionScanner.Active;if(scanner!=null)Check(scanner.transform);}
}
