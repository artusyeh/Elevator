using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Retains the physical actor and the building collision needed to finish its route after
// the existing entrance changes scenes. Coordinates use the same offset as the player.
internal sealed class FinalPursuitTransfer : MonoBehaviour
{
    static FinalPursuitTransfer pending;
    internal HallwayEntity Figure;
    internal EntityPatrol Patrol;

    internal static void Prepare(HallwayEntity figure,EntityPatrol patrol,Vector3 offset,Scene source)
    {
        if(figure==null||patrol==null)return;
        if(pending!=null)Destroy(pending.gameObject);
        var root=new GameObject("Continuous final pursuit · scene handoff");
        var transfer=root.AddComponent<FinalPursuitTransfer>();
        transfer.Figure=figure;transfer.Patrol=patrol;
        var doors=Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None)
            .Where(door=>door.gameObject.scene==source&&door.name=="Stairwell Door").ToArray();
        foreach(var collider in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if(collider.gameObject.scene!=source||!collider.enabled||collider.isTrigger||
               collider is CharacterController||collider.GetComponentInParent<AlleyStudy.AlleyWalker>()!=null||
               doors.Any(door=>collider.transform.IsChildOf(door.transform)))continue;
            // Only the building interior is needed; the Alley already has the shared exterior.
            var center=collider.bounds.center;
            if(center.z<.25f||center.z>14.3f||center.x< -6.2f||center.x>5.3f)continue;
            var copy=new GameObject(collider.name+" · retained collision");
            copy.layer=collider.gameObject.layer;
            copy.transform.SetParent(root.transform,false);
            copy.transform.SetPositionAndRotation(collider.transform.position+offset,collider.transform.rotation);
            copy.transform.localScale=collider.transform.lossyScale;
            Collider shape=null;
            switch(collider)
            {
                case BoxCollider box:
                    var b=copy.AddComponent<BoxCollider>();b.center=box.center;b.size=box.size;shape=b;break;
                case MeshCollider mesh:
                    var m=copy.AddComponent<MeshCollider>();m.sharedMesh=mesh.sharedMesh;m.convex=mesh.convex;shape=m;break;
                case CapsuleCollider capsule:
                    var c=copy.AddComponent<CapsuleCollider>();c.center=capsule.center;c.radius=capsule.radius;
                    c.height=capsule.height;c.direction=capsule.direction;shape=c;break;
                case SphereCollider sphere:
                    var s=copy.AddComponent<SphereCollider>();s.center=sphere.center;s.radius=sphere.radius;shape=s;break;
            }
            if(shape!=null)shape.sharedMaterial=collider.sharedMaterial;
            else Destroy(copy);
        }
        // Keep actual hinged doors, including their current opening angle and motor speed.
        foreach(var door in doors)
        {
            door.transform.SetParent(root.transform,true);
            door.transform.position+=offset;
        }
        figure.transform.SetParent(root.transform,true);
        patrol.ContinueIntoAlley(offset);
        DontDestroyOnLoad(root);
        pending=transfer;
    }

    internal static FinalPursuitTransfer Adopt(Transform owner)
    {
        var transfer=pending;
        pending=null;
        if(transfer==null)return null;
        transfer.transform.SetParent(owner,true);
        return transfer;
    }

    void OnDestroy(){if(pending==this)pending=null;}
}
