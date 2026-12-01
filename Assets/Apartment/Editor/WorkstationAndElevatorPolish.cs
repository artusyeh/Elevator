using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ApartmentBuilder
{
    [MenuItem("Horror Game/Apartment/Polish Desk and Lift Frontage")]
    public static void PolishDeskAndLiftFrontage()
    {
        var original=SceneManager.GetActiveScene();
        const string path="Assets/Scenes/Apartment.unity";
        var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var root=scene.GetRootGameObjects().Single(item=>item.name=="Apartment").transform;
            ArrangeSecurityDesk(root.Find("Ground Floor/Management Room"),true);
            var lift=root.GetComponentInChildren<ElevatorController>(true);
            AgeElevatorLanding(lift.landings);
            MatchLiftLandingsToLobby(lift);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }

    public static void ArrangeSecurityDesk(Transform room,bool live)
    {
        var workstation=room.Find("Workstation");
        var items=workstation.Find("Desk Items");
        float top=BoundsOf(workstation.Find("Management Desk")).max.y;
        var monitors=items.Cast<Transform>().Where(t=>t.name=="CRT Monitor")
            .OrderBy(t=>t.position.y).ThenBy(t=>t.position.z).ToArray();
        if(monitors.Length!=4)throw new InvalidOperationException("The desk expects its four existing CRT monitors.");
        SeatOn(monitors[0],new Vector3(-3.027f,top+.020f,3.506f),-99);
        SeatOn(monitors[1],new Vector3(-2.992f,top+.020f,4.014f),-96);
        SeatOn(monitors[2],new Vector3(-2.991f,top+.360f,3.489f),-94);
        SeatOn(monitors[3],new Vector3(-3.034f,top+.360f,4.031f),-98);
        var panel=items.Find("CCTV Console");
        panel.position=new Vector3(-3.404f,top+.030f,3.780f);
        RecordPose(panel);
        var added=room.Find("Desk Cable Routing");
        if(added==null)
        {
            added=G("Desk Cable Routing",room);
            foreach(float z in new[]{3.53f,4.035f})
                Lead(added,new Vector3(-2.795f,top+.48f,z),new Vector3(-2.766f,top+.44f,z+.01f),
                    new Vector3(-2.751f,top+.14f,z+.024f),new Vector3(-2.761f,top+.039f,z+.038f));
            Lead(added,new Vector3(-2.761f,top+.039f,3.568f),new Vector3(-2.739f,top+.025f,3.654f),
                new Vector3(-2.751f,top+.026f,4.041f),new Vector3(-2.78f,top+.006f,4.20f));
        }

        var register=room.Find("Desk Duty/Visitor Register Book");
        register.SetPositionAndRotation(new Vector3(-3.384f,top+.001f,3.125f),Quaternion.Euler(0,90,0));
        var notebook=items.Find("Maintenance Logbook");
        notebook.SetPositionAndRotation(new Vector3(-3.065f,top+.002f,3.005f),Quaternion.Euler(0,86,0));
        RefineDutyNotebook(notebook);
        var pen=items.Find("Pen");
        PlaceClickPen(pen,new Vector3(-3.375f,top+.0056f,2.907f));
        var note=room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Supervisor desk note");
        if(note!=null)
        {
            note.position=new Vector3(-3.432f,top+.004f,2.756f);
            RecordPose(note);
        }
        var oldNotes=room.Find("Security Office Story Props/Unfinished Handwritten Note");
        if(oldNotes!=null)
        {
            oldNotes.position=new Vector3(-4.45f,.988f,1.78f);
            RecordPose(oldNotes);
        }
        var pad=room.Find("Security Office Story Props/Current Shift Sign In Pad");
        if(pad!=null)SeatOn(pad,new Vector3(-2.80f,top,3.037f),81);
        var id=room.Find("Security Office Story Props/Employee Identification Card");
        if(id!=null){id.position=new Vector3(-3.443f,top+.003f,3.343f);RecordPose(id);}

        var phone=items.Find("Telephone Station");
        phone.position=new Vector3(-2.992f,top+.003f,2.598f);
        RecordPose(phone);
        var mug=room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Caretaker Mug");
        if(mug!=null)SeatOn(mug,new Vector3(-3.246f,top,2.765f),27);
        var lamp=items.Find("Desk Light").GetComponent<Light>();
        lamp.transform.position=new Vector3(-3.101f,top+.318f,2.976f);
        lamp.transform.LookAt(new Vector3(-3.33f,top+.018f,3.14f));
        lamp.type=LightType.Spot;lamp.range=1.65f;lamp.spotAngle=80;lamp.innerSpotAngle=43;lamp.intensity=.65f;
        lamp.useColorTemperature=true;lamp.colorTemperature=3150;
        lamp.shadows=LightShadows.Soft;lamp.lightmapBakeType=LightmapBakeType.Realtime;

        var storage=room.Find("Archive Shelves");
        var shelf=storage.Cast<Transform>().Where(t=>t.name=="Storage Shelf")
            .OrderBy(t=>Mathf.Abs(t.position.y-1.15f)).First();
        if(live&&storage.TryGetComponent<BoxCollider>(out var barrier)&&barrier.enabled)
        {
            barrier.enabled=false;
            foreach(var member in storage.Cast<Transform>().Where(t=>t.name is "Storage Shelf" or "Shelf Upright"))
            {
                if(!member.TryGetComponent<BoxCollider>(out var collision))collision=member.gameObject.AddComponent<BoxCollider>();
                var bounds=member.GetComponent<MeshFilter>().sharedMesh.bounds;
                collision.center=bounds.center;collision.size=bounds.size;
            }
        }
        float surface=BoundsOf(shelf).max.y;
        var radio=room.Find("Desk Duty/Portable AM FM Radio");
        radio.SetPositionAndRotation(new Vector3(-5.58f,surface+.003f,3.05f),Quaternion.Euler(0,90,0));
        var lead=radio.Find("Rear power lead");
        if(lead==null)
        {
            lead=G("Rear power lead",radio);
            Lead(lead,new Vector3(-.09f,.028f,-.065f),new Vector3(-.09f,.014f,-.14f),
                new Vector3(-.047f,.006f,-.28f),new Vector3(-.037f,-.115f,-.37f),
                new Vector3(-.031f,-.201f,-.394f));
        }
        FitRegisterPaper(register);
        if(live)RecordPose(register);
        SetDeskTelephoneAndOrientation(room,top);
        var notebookBounds=BoundsOf(notebook);
        var penBounds=BoundsOf(pen);
        if(monitors.Any(monitor=>BoundsOf(monitor).Intersects(notebookBounds))||
            notebookBounds.Intersects(penBounds)||BoundsOf(register).Intersects(penBounds))
            throw new InvalidOperationException("The CRTs and desk stationery need more clearance.");
        if(id!=null&&(BoundsOf(id).Intersects(notebookBounds)||BoundsOf(id).Intersects(BoundsOf(register))))
            throw new InvalidOperationException("The employee card is obscured by a book.");
    }

    static void FitRegisterPaper(Transform register)
    {
        if(!register.TryGetComponent<DeskPageInk>(out var ink))ink=register.gameObject.AddComponent<DeskPageInk>();
        var parts=register.Cast<Transform>().ToArray();
        ink.paper=parts.Where(t=>t.name=="Aged paper leaf").Select(t=>t.GetComponent<Renderer>()).ToArray();
        ink.printedRules=parts.Where(t=>t.name.StartsWith("Printed ",StringComparison.Ordinal)).Select(t=>t.GetComponent<Renderer>()).ToArray();
        ink.lettering=register.GetComponentsInChildren<TextMesh>(true);
        ink.paperTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Narrative/Whiteboard/Note Paper.png");
        foreach(var renderer in ink.printedRules.Concat(ink.lettering.Select(field=>field.GetComponent<Renderer>())))
            renderer.enabled=false;
    }

    public static void AgeElevatorLanding(Transform[] landings)
    {
        var (jamb, lintel, leaf, right) = LiftLandingFinishes();
        var pockets = LiftPocketFinishes();
        var seal=Plain("Lift Old Door Gasket",new Color(.071f,.073f,.059f),.19f,.04f);
        foreach(var landing in landings.Where(item=>item!=null))
        {
            foreach(var post in landing.Cast<Transform>().Where(t=>t.name=="Door Jamb"))post.GetComponent<Renderer>().sharedMaterial=jamb;
            landing.Find("Door Header").GetComponent<Renderer>().sharedMaterial=lintel;
            var details=landing.Find("Entrance Details");
            foreach(var divider in details.Cast<Transform>())
            {
                if(divider.name=="Pocket Seal")divider.GetComponent<Renderer>().sharedMaterial=seal;
                if(divider.name=="Door Reveal")divider.GetComponent<Renderer>().sharedMaterial=jamb;
            }
            landing.Find("Left Elevator Door").GetComponent<Renderer>().sharedMaterial=leaf;
            landing.Find("Right Elevator Door").GetComponent<Renderer>().sharedMaterial=right;
            RefineLiftFront(landing);
            ApplyLiftPocketFinishes(landing, pockets);
        }
    }

    static (Material jamb, Material lintel, Material left, Material right) LiftLandingFinishes()
    {
        var enamel = M("Cabin Door Enamel");
        var paint = enamel.GetColor("_BaseColor");
        var frame = new Color(paint.r * .92f, paint.g * .94f, paint.b * .93f);
        return (
            LandingPaint(enamel, "Lift Jamb Aged Enamel", frame, new Vector2(.36f, 1.10f),
                new Vector2(.16f, .07f), new Vector2(.56f, .49f), .36f, .59f, 0),
            LandingPaint(enamel, "Lift Lintel Aged Enamel", frame, new Vector2(.69f, .06f),
                new Vector2(.31f, .18f), new Vector2(.54f, .82f), .36f, .50f, 0),
            LandingPaint(enamel, "Lift Door Aged Enamel", paint, new Vector2(.275f, 1.05f),
                new Vector2(.23f, .13f), new Vector2(.44f, .518f), .42f, .86f, 1),
            LandingPaint(enamel, "Lift Right Door Finish", paint, new Vector2(.275f, 1.05f),
                new Vector2(-.37f, .44f), new Vector2(.632f, .47f), .42f, .84f, .82f)
        );
    }

    static (Material left, Material right) LiftPocketFinishes()
    {
        var enamel = M("Cabin Door Enamel");
        var paint = enamel.GetColor("_BaseColor");
        var panel = new Color(paint.r * .92f, paint.g * .94f, paint.b * .93f);
        return (
            LandingPaint(enamel, "Lift Left Pocket Enamel", panel, new Vector2(.3625f, 1.10f),
                new Vector2(.39f, .64f), new Vector2(.49f, .53f), .37f, .81f, .90f),
            LandingPaint(enamel, "Lift Right Pocket Enamel", panel, new Vector2(.3625f, 1.10f),
                new Vector2(-.31f, .24f), new Vector2(.61f, .47f), .37f, .87f, 1f)
        );
    }

    static void ApplyLiftPocketFinishes(Transform landing, (Material left, Material right) pockets)
    {
        var details = landing.Find("Entrance Details");
        foreach (var cover in details.Cast<Transform>().Where(part => part.name == "Door Pocket Cover"))
            cover.GetComponent<Renderer>().sharedMaterial = cover.localPosition.x < 0 ? pockets.left : pockets.right;
    }

    static Material LandingPaint(Material enamel, string name, Color paint, Vector2 halfSize, Vector2 variation,
        Vector2 scanCenter, float smoothness, float wear, float contactWear)
    {
        var shader = enamel.shader;
        var path = Base + "Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        else if (material.shader != shader)
        {
            var replacement = new Material(shader) { name = name };
            EditorUtility.CopySerialized(replacement, material);
            UnityEngine.Object.DestroyImmediate(replacement);
        }

        material.SetColor("_BaseColor", paint);
        material.SetTexture("_BaseMap", enamel.GetTexture("_BaseMap"));
        material.SetTexture("_BumpMap", enamel.GetTexture("_BumpMap"));
        // Keep the projection inside the flat strip between the two seams in the source scan.
        float scanWidth = 2 * Mathf.Min(scanCenter.x - .32f, .755f - scanCenter.x);
        material.SetTextureScale("_BaseMap", new Vector2(Mathf.Min(.41f, scanWidth / (2 * halfSize.x)), .41f));
        material.SetTextureOffset("_BaseMap", scanCenter);
        material.SetFloat("_BumpScale", .30f);
        material.SetVector("_PanelHalfSize", new Vector4(halfSize.x, halfSize.y, 0, 0));
        material.SetVector("_UVOffset", new Vector4(variation.x, variation.y, 0, 0));
        material.SetFloat("_Mode", 3);
        material.SetFloat("_Metallic", .035f);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Wear", wear);
        material.SetFloat("_TouchWear", contactWear);
        EditorUtility.SetDirty(material);
        return material;
    }
}
