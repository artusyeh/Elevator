using UnityEngine;
using System.Collections.Generic;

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

    internal static void OpenCorridorWall(Transform opening,Transform wallGroup,Vector3 sill,float halfWidth,float height,
        List<(Collider collider,Renderer renderer,bool visible)> sections,float halfDepth=.30f)
    {
        if(wallGroup==null)return;
        foreach(var part in wallGroup.GetComponentsInChildren<BoxCollider>())
        {
            if(!part.enabled||part.name is not ("Plaster Wall" or "Tiled Wall" or "Skirting" or "Room Wall"))continue;
            var bounds=part.bounds;
            float front=Mathf.Max(bounds.min.x,sill.x-halfDepth);
            float back=Mathf.Min(bounds.max.x,sill.x+halfDepth);
            float bottom=Mathf.Max(bounds.min.y,sill.y);
            float top=Mathf.Min(bounds.max.y,sill.y+height);
            float left=Mathf.Max(bounds.min.z,sill.z-halfWidth);
            float right=Mathf.Min(bounds.max.z,sill.z+halfWidth);
            if(front>=back||bottom>=top||left>=right||!part.TryGetComponent<Renderer>(out var surface))continue;
            bool visible=surface.enabled;
            sections.Add((part,surface,visible));
            surface.enabled=false;
            part.enabled=false;
            Piece(bounds.min.x,bounds.max.x,bounds.min.y,bounds.max.y,bounds.min.z,left);
            Piece(bounds.min.x,bounds.max.x,bounds.min.y,bounds.max.y,right,bounds.max.z);
            Piece(bounds.min.x,bounds.max.x,bounds.min.y,bottom,left,right);
            Piece(bounds.min.x,bounds.max.x,top,bounds.max.y,left,right);
            Piece(bounds.min.x,front,bottom,top,left,right);
            Piece(back,bounds.max.x,bottom,top,left,right);

            void Piece(float xmin,float xmax,float ymin,float ymax,float zmin,float zmax)
            {
                if(xmax-xmin<.008f||ymax-ymin<.008f||zmax-zmin<.008f)return;
                var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name="Door opening · "+part.name;
                panel.transform.SetParent(opening,true);
                panel.transform.SetPositionAndRotation(new Vector3((xmin+xmax)*.5f,(ymin+ymax)*.5f,(zmin+zmax)*.5f),
                    Quaternion.identity);
                panel.transform.localScale=new Vector3(xmax-xmin,ymax-ymin,zmax-zmin);
                var renderer=panel.GetComponent<Renderer>();
                renderer.sharedMaterials=surface.sharedMaterials;
                renderer.enabled=visible;
            }
        }
        Physics.SyncTransforms();
    }

    internal static void RestoreCorridorWall(List<(Collider collider,Renderer renderer,bool visible)> sections)
    {
        foreach(var (collider,renderer,visible) in sections)
        {
            if(collider!=null)collider.enabled=true;
            if(renderer!=null)renderer.enabled=visible;
        }
        sections.Clear();
    }
}
