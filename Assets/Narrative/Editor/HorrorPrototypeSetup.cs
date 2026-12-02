using UnityEditor;
using UnityEngine;

internal static class HorrorPrototypeSetup
{
    const string Path = "Assets/Narrative/Editor/Horror Prototypes.asset";
    public const string RoomBinding = "dev.room.000";
    public static HorrorProfile Load() => AssetDatabase.LoadAssetAtPath<HorrorProfile>(Path);

    public static bool Arm(StoryDirector story,HorrorProfile profile,string id)
    {
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Apartment")return false;
        if(id!="room-000")return story.StartHorrorPrototype(profile,id);
        var player=InteractionScanner.Active;
        if(player==null)return false;
        if(story.Binding(RoomBinding)?.gameObject.activeInHierarchy==true)return false;
        var door=MakeDoor(player);
        if(door==null)return false;
        Physics.SyncTransforms();
        story.Rebind();
        void RemoveDoor()
        {
            if(door==null)return;
            door.SetActive(false);
            Object.Destroy(door);
        }
        if(story.StartHorrorPrototype(profile,id,RemoveDoor))return true;
        RemoveDoor();
        return false;
    }

    static GameObject MakeDoor(InteractionScanner player)
    {
        var forward=Vector3.ProjectOnPlane(player.transform.forward,Vector3.up).normalized;
        float distance=1.95f;
        if(Physics.Raycast(player.eyes.transform.position,forward,out var obstacle,distance+.25f,~0,QueryTriggerInteraction.Ignore))
            distance=Mathf.Min(distance,obstacle.distance-.25f);
        if(distance<1.1f)return null;
        var door=new GameObject("Room 000 (development only)");
        door.transform.SetPositionAndRotation(player.transform.position+forward*distance+Vector3.down*.035f,Quaternion.LookRotation(forward));
        var edge=AssetDatabase.LoadAssetAtPath<Material>("Assets/Apartment/Materials/Ledger Cover Cloth.mat");
        var wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Apartment/Materials/Cardboard.mat");
        Box("Left jamb",door.transform,new Vector3(-.52f,1.05f,0),new Vector3(.09f,2.1f,.14f),edge,false);
        Box("Right jamb",door.transform,new Vector3(.52f,1.05f,0),new Vector3(.09f,2.1f,.14f),edge,false);
        Box("Head jamb",door.transform,new Vector3(0,2.12f,0),new Vector3(1.13f,.08f,.14f),edge,false);
        var hinge=new GameObject("Leaf hinge").transform;
        hinge.SetParent(door.transform,false);
        hinge.localPosition=new Vector3(-.48f,0,0);
        var leaf=Box("Room 000 door",hinge,new Vector3(.48f,1.04f,0),new Vector3(.95f,2.08f,.085f),wood,true);
        Box("Room number plate",leaf,new Vector3(0,.28f,-.58f),new Vector3(.24f,.055f,.12f),edge,false);
        var label=new GameObject("000",typeof(TextMesh));
        label.transform.SetParent(hinge,false);
        label.transform.localPosition=new Vector3(.48f,1.62f,-.055f);
        var text=label.GetComponent<TextMesh>();
        text.text="000";text.anchor=TextAnchor.MiddleCenter;text.fontSize=70;text.characterSize=.022f;text.color=new Color(.82f,.76f,.63f);
        Box("Door handle",hinge,new Vector3(.82f,1.02f,-.083f),new Vector3(.13f,.035f,.065f),edge,false);
        var handle=door.AddComponent<MaintenanceDoor>();handle.leaf=hinge;
        var binding=door.AddComponent<NarrativeBinding>();binding.id=RoomBinding;binding.target=door;
        var threshold=door.AddComponent<BoxCollider>();
        threshold.center=new Vector3(0,1.02f,.12f);
        threshold.size=new Vector3(.94f,2.04f,.18f);
        threshold.isTrigger=true;
        door.AddComponent<HorrorDoorway>().Configure(RoomBinding,RoomBinding+".approach",4.2f);

        // Removable foreshortened interior for the prototype. The final corridor can
        // use its own doorway trigger, level geometry and voice introduction.
        var recess=new GameObject("Room 000 recess");
        recess.transform.SetParent(door.transform,false);
        var shadow=AssetDatabase.LoadAssetAtPath<Material>("Assets/Phone/Materials/Black Body.mat");
        Box("Receding floor",recess.transform,new Vector3(0,.005f,.98f),new Vector3(.96f,.02f,1.96f),shadow,false);
        Box("Low ceiling",recess.transform,new Vector3(0,2.07f,.98f),new Vector3(.96f,.05f,1.96f),shadow,false);
        Box("Left return",recess.transform,new Vector3(-.49f,1.03f,.98f),new Vector3(.045f,2.1f,1.96f),shadow,true);
        Box("Right return",recess.transform,new Vector3(.49f,1.03f,.98f),new Vector3(.045f,2.1f,1.96f),shadow,true);
        Box("Blind end",recess.transform,new Vector3(0,1.03f,1.96f),new Vector3(.98f,2.1f,.04f),shadow,false);
        for(int i=0;i<3;i++)
        {
            float z=.48f+i*.44f;
            float inset=.43f-i*.061f;
            Box("Receding jamb",recess.transform,new Vector3(-inset,1.04f,z),new Vector3(.065f,2.08f,.085f),edge,false);
            Box("Receding jamb",recess.transform,new Vector3(inset,1.04f,z),new Vector3(.065f,2.08f,.085f),edge,false);
            Box("Receding lintel",recess.transform,new Vector3(0,1.99f-i*.13f,z),new Vector3(inset*2,.065f,.085f),edge,false);
        }
        return door;
    }

    static Transform Box(string name,Transform parent,Vector3 position,Vector3 size,Material finish,bool interactable)
    {
        var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name=name;
        item.transform.SetParent(parent,false);
        item.transform.localPosition=position;item.transform.localScale=size;
        if(finish!=null)item.GetComponent<Renderer>().sharedMaterial=finish;
        if(!interactable)item.GetComponent<Collider>().enabled=false;
        return item.transform;
    }
}
