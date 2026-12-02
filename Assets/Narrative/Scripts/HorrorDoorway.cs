using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class HorrorDoorway : MonoBehaviour
{
    [SerializeField] string entryId;
    [SerializeField] string retreatId;
    [SerializeField,Min(0)] float retreatDistance;
    BoxCollider threshold;
    InteractionScanner trackedPlayer;
    Vector3 previous;
    bool retreated;

    public void Configure(string entry,string retreat,float distance)
    {
        entryId=entry;
        retreatId=retreat;
        retreatDistance=distance;
    }

    void Awake()
    {
        threshold=GetComponent<BoxCollider>();
        threshold.isTrigger=true;
    }

    void LateUpdate()
    {
        var player=InteractionScanner.Active;
        var story=StoryDirector.Active;
        if(player==null||story==null||!story.Running||story.FatalSequenceActive||GameTransitions.Busy)return;
        // Sweep the player's center across the trigger plane. Touching it with the
        // capsule rim or opening the leaf never counts as entering the doorway.
        var point=transform.InverseTransformPoint(player.transform.position+Vector3.up*.8f);
        var last=previous;
        previous=point;
        if(trackedPlayer!=player){trackedPlayer=player;return;}
        if((point-last).sqrMagnitude<1 && CrossedThreshold(last,point,threshold.center,threshold.size))
            story.Publish(StoryEventKind.AreaEntered,entryId);
        if(!retreated && !string.IsNullOrEmpty(retreatId) && retreatDistance>0 &&
            new Vector2(point.x,point.z).sqrMagnitude>=retreatDistance*retreatDistance)
        {
            retreated=true;
            story.Publish(StoryEventKind.AreaLeft,retreatId);
        }
    }

    internal static bool CrossedThreshold(Vector3 from,Vector3 to,Vector3 center,Vector3 size)
    {
        if(from.z>=center.z || to.z<center.z)return false;
        var crossing=Vector3.Lerp(from,to,(center.z-from.z)/(to.z-from.z))-center;
        return Mathf.Abs(crossing.x)<size.x*.5f && Mathf.Abs(crossing.y)<size.y*.5f;
    }
}
