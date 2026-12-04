using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Building/Set Up Room 402")]
    public static void SetUpRoom402()
    {
        EnsureApartment();
        var apartment=GameObject.Find("Apartment").transform;
        var door=ApartmentRoomAudit.FindDoor(apartment,"402");
        var roomLock=door.GetComponent<RoomAccessLock>()??door.gameObject.AddComponent<RoomAccessLock>();
        roomLock.roomNumber="402";
        roomLock.requiredKeyId="Room 402";
        roomLock.locked=true;
        var plan=RoomPlan("402");
        var room=GameObject.Find("Room 402")?.transform;
        if(room==null)
        {
            room=InteriorShell(plan);
            SeparateRoomEntrance(plan);
            InteriorWindow(room,plan,1.75f);
            var table=InteriorProp("chinese_tea_table",room,plan.At(1.90f,0,.65f),0,.43f);
            InteriorCloth("Furniture Dust Sheet",room,plan.At(1.90f,.45f,.65f),new Vector3(.47f,1,.38f));
            InteriorProp("painted_wooden_chair_02",room,plan.At(.62f,0,2.55f),-22,.82f);
            HouseholdStreetProp("Delivery Carton",room,plan.At(2.35f,0,2.65f),7,.32f);
            HouseholdStreetProp("Delivery Carton",room,plan.At(1.98f,0,2.77f),-13,.25f);
            InteriorLight(room,plan,plan.At(1.35f,2.68f,1.85f),false,1.6f);
            BindCircuit(room,AssetDatabase.LoadAssetAtPath<PowerCircuit>(BuildingBase+"Circuits/"+CircuitNames[4]+".asset"));
            RoomWallSwitch(room,plan);
        }
        RoomOpening(door.parent,door);
        OperableRoomDoor(door);
        SeparateRoomEntrance(plan);
        AddRoom402Circuit(room);
        FinishInterior(room,plan);
        foreach(var board in apartment.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Key Cabinet"))
            AddRoom402Key(board);
        foreach(string path in new[]{BuildingBase+"Prefabs/Key Cabinet.prefab",Base+"Prefabs/Entrance Interior.prefab"})
        {
            var prefab=PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach(var board in prefab.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Key Cabinet"))
                    AddRoom402Key(board);
                PrefabUtility.SaveAsPrefabAsset(prefab,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
        SaveApartment();
    }

    static void AddRoom402Circuit(Transform room)
    {
        var existing=room.GetComponentInChildren<RoomCircuitPanel>(true);
        if(existing!=null&&existing.transform.Find("Terminal rail")!=null)return;
        var panel=existing!=null?existing.transform:G("Room 402 Circuit Breaker",room);
        foreach(var part in panel.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(part.gameObject);
        panel.localPosition=new Vector3(5.07f,1.40f,.88f);
        panel.localRotation=Quaternion.Euler(0,90,0);
        InteriorMaterial("402 Live Wire",new Color(.28f,.13f,.065f),.25f);
        InteriorMaterial("402 Neutral Wire",new Color(.12f,.28f,.36f),.24f);
        InteriorMaterial("402 Earth Wire",new Color(.34f,.38f,.16f),.22f);
        var copper=InteriorMaterial("402 Copper",new Color(.58f,.30f,.12f),.32f);copper.SetFloat("_Metallic",.7f);
        B("Enclosure back",panel,new Vector3(0,0,.035f),new Vector3(.44f,.57f,.025f),"Cabin Aged Steel",false,.007f);
        B("Mounting tray",panel,new Vector3(0,0,.016f),new Vector3(.38f,.49f,.012f),"Interior Pale Enamel",false,.004f);
        foreach(float x in new[]{-.212f,.212f})
            B("Enclosure side",panel,new Vector3(x,0,-.025f),new Vector3(.016f,.57f,.14f),"Cabin Aged Steel",false,.004f);
        foreach(float y in new[]{-.276f,.276f})
            B("Enclosure return",panel,new Vector3(0,y,-.025f),new Vector3(.41f,.016f,.14f),"Cabin Aged Steel",false,.004f);
        B("Terminal rail",panel,new Vector3(0,.125f,-.018f),new Vector3(.32f,.035f,.018f),"Cabin Aged Steel",false,.002f);
        foreach(float x in new[]{-.105f,-.035f,.035f,.105f})
        {
            B("Terminal block",panel,new Vector3(x,.123f,-.041f),new Vector3(.052f,.069f,.036f),"Interior Switch Bakelite",false,.003f);
            foreach(float y in new[]{.109f,.139f})
                Rod("Terminal screw",panel,new Vector3(x,y,-.057f),new Vector3(x,y,-.067f),.006f,"Cabin Aged Steel");
        }
        B("Breaker module",panel,new Vector3(.018f,-.055f,-.025f),new Vector3(.10f,.13f,.045f),"Interior Pale Enamel",false,.004f);
        B("Switch recess",panel,new Vector3(.018f,-.055f,-.052f),new Vector3(.046f,.070f,.010f),"Black Rubber",false,.002f);
        var lever=G("Breaker lever",panel);lever.localPosition=new Vector3(.018f,-.055f,-.067f);
        B("Bakelite handle",lever,Vector3.zero,new Vector3(.035f,.041f,.020f),"Interior Switch Bakelite",false,.004f);
        CommonRoute("Live supply",panel,.0045f,"Interior 402 Live Wire",new Vector3(-.10f,.27f,0),new Vector3(-.145f,.23f,-.06f),new Vector3(-.15f,.18f,-.075f),new Vector3(-.105f,.157f,-.06f));
        CommonRoute("Neutral supply",panel,.0045f,"Interior 402 Neutral Wire",new Vector3(-.075f,.27f,0),new Vector3(-.05f,.23f,-.065f),new Vector3(.01f,.21f,-.075f),new Vector3(.035f,.157f,-.06f));
        CommonRoute("Earth loop",panel,.0045f,"Interior 402 Earth Wire",new Vector3(-.05f,.27f,0),new Vector3(.15f,.23f,-.035f),new Vector3(.17f,-.17f,-.04f),new Vector3(.11f,-.23f,-.04f));
        CommonRoute("Live terminal lead",panel,.0045f,"Interior 402 Live Wire",new Vector3(-.105f,.09f,-.06f),new Vector3(-.14f,.015f,-.075f),new Vector3(-.10f,-.12f,-.085f),new Vector3(-.038f,-.15f,-.085f));
        CommonRoute("Neutral return",panel,.0045f,"Interior 402 Neutral Wire",new Vector3(.035f,.09f,-.06f),new Vector3(.105f,.04f,-.08f),new Vector3(.11f,-.185f,-.065f),new Vector3(.055f,-.255f,0));
        CommonRoute("Breaker output",panel,.0045f,"Interior 402 Live Wire",new Vector3(.018f,-.12f,-.045f),new Vector3(.018f,-.17f,-.075f),new Vector3(-.025f,-.21f,-.065f),new Vector3(-.025f,-.265f,0));
        var damaged=G("Loose terminal connection",panel);
        CommonRoute("Exposed copper tip",damaged,.0024f,"Interior 402 Copper",new Vector3(-.038f,-.15f,-.085f),new Vector3(-.025f,-.15f,-.085f));
        var repaired=G("Secured terminal connection",panel);
        CommonRoute("Reconnected lead",repaired,.0045f,"Interior 402 Live Wire",new Vector3(-.038f,-.15f,-.085f),new Vector3(-.035f,-.12f,-.072f),new Vector3(-.018f,-.105f,-.05f));
        B("Terminal sleeve",repaired,new Vector3(-.019f,-.101f,-.05f),new Vector3(.018f,.024f,.016f),"Interior Switch Bakelite",false,.003f);
        repaired.gameObject.SetActive(false);
        var cover=G("Open enclosure cover",panel);cover.localPosition=new Vector3(.22f,0,-.10f);cover.localRotation=Quaternion.Euler(0,-112,0);
        B("Steel cover",cover,new Vector3(-.21f,0,0),new Vector3(.42f,.57f,.016f),"Cabin Aged Steel",false,.006f);
        B("Cover inset",cover,new Vector3(-.21f,0,.010f),new Vector3(.35f,.48f,.009f),"Interior Pale Enamel",false,.004f);
        B("Circuit label plate",cover,new Vector3(-.21f,.16f,.017f),new Vector3(.13f,.045f,.007f),"Interior Pale Enamel",false,.002f);
        foreach(float y in new[]{-.20f,.20f})Rod("Cover hinge",panel,new Vector3(.22f,y-.025f,-.10f),new Vector3(.22f,y+.025f,-.10f),.007f,"Cabin Aged Steel");
        Rod("Conduit",panel,new Vector3(-.075f,.285f,.022f),new Vector3(-.075f,1.21f,.022f),.013f,"Cabin Aged Steel");
        var hit=panel.GetComponent<BoxCollider>()??panel.gameObject.AddComponent<BoxCollider>();hit.center=new Vector3(0,0,-.04f);hit.size=new Vector3(.45f,.58f,.21f);
        var control=existing??panel.gameObject.AddComponent<RoomCircuitPanel>();control.circuit=room.GetComponent<LightCircuit>().circuit;control.lever=lever;
        control.damagedConnection=damaged.gameObject;control.repairedConnection=repaired.gameObject;
        CommonDynamic(panel);
    }

    static void AddRoom402Key(Transform board)
    {
        if(board.GetComponentsInChildren<KeyPickup>(true).Any(k=>k.keyId=="Room 402"))return;
        var source=board.GetComponentsInChildren<KeyPickup>(true).First(k=>k.keyId=="Room 404");
        var empty=board.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Empty Hook");
        var key=UnityEngine.Object.Instantiate(source.gameObject,empty.parent).GetComponent<KeyPickup>();
        key.name="Key 402";
        key.transform.localPosition=empty.localPosition;
        key.keyId="Room 402";
        key.label="402 key";
        key.visualRoot.SetActive(true);
        foreach(var tag in key.GetComponentsInChildren<Renderer>(true).Where(r=>r.name=="Worn Room Tag"))
            tag.sharedMaterial=M("Mailbox 402 Insert");
    }
}
