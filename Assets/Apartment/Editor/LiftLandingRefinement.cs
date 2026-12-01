using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static partial class ApartmentBuilder
{
    const string LiftPrintFolder = "Assets/Building/Textures/Elevator/Weathered Labels/";

    public static void FitBlackTwinTubeLiftFixtures()
    {
        foreach (string path in OfficeScenes)
            EditOfficeScene(path, apartment =>
            {
                var lift = apartment.GetComponentInChildren<ElevatorController>(true);
                var landings = path == OfficeScenes[0] ? lift.landings :
                    new[] { apartment.Find("Ground Floor/Lobby/Elevator Landing") };
                foreach (var landing in landings)
                    FitBlackTwinTubeLiftFixture(landing.Find("Entrance Details/Ceiling batten fixture"));
            },preservePendingChanges:true);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Horror Game/Apartment/Refine Lift Entrances and Documents")]
    public static void RefineLiftEntrancesAndDocuments()
    {
        foreach (string grain in new[] { "Paper Grain.png", "Plate Grain.png" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(LiftPrintFolder + grain);
            if (importer.textureType == TextureImporterType.NormalMap) continue;
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        foreach (string path in OfficeScenes)
        {
            EditOfficeScene(path, apartment =>
            {
                var lift = apartment.GetComponentInChildren<ElevatorController>(true);
                if (path == OfficeScenes[0])
                {
                    AgeElevatorLanding(lift.landings);
                    MatchLiftLandingsToLobby(lift);
                    FinishLiftCabin(lift.cabin, true);
                    foreach (var landing in lift.landings)
                        if (landing.parent.name == "Lobby") ReduceLobbyLiftSpill(landing.parent);
                    return;
                }

                var menuLanding = apartment.Find("Ground Floor/Lobby/Elevator Landing");
                AgeElevatorLanding(new[] { menuLanding });
                FinishLiftCabin(menuLanding.Find("Elevator Cabin"), false);
            });
        }
        AssetDatabase.SaveAssets();
    }

    static Transform LiftPiece(string name, Transform parent, Vector3 position, Vector3 dimensions, Material material, float bevel = .002f)
    {
        var piece = parent.Find(name) ?? B(name, parent, position, dimensions, material.name, false, bevel);
        piece.localPosition = position;
        piece.GetComponent<MeshFilter>().sharedMesh = Rounded(dimensions, bevel);
        var renderer = piece.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.lightmapIndex = -1;
        GameObjectUtility.SetStaticEditorFlags(piece.gameObject, StaticEditorFlags.ReflectionProbeStatic);
        return piece;
    }

    static Material LiftPrint(string name, bool paper)
    {
        var material = Plain("Weathered Lift " + name, Color.white, paper ? .07f : .28f, paper ? 0 : .15f);
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(LiftPrintFolder + name + ".png"));
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(LiftPrintFolder + (paper ? "Paper Grain.png" : "Plate Grain.png")));
        material.SetFloat("_BumpScale", paper ? .23f : .16f);
        material.EnableKeyword("_NORMALMAP");
        if (paper)
        {
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", .5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static void FitBlackTwinTubeLiftFixture(Transform fitting)
    {
        const string fixtureName = "Shaded utility room fixture";
        if (fitting.Find(fixtureName) != null) return;
        var utilityFixture = AssetDatabase.LoadAssetAtPath<GameObject>(Base+"Prefabs/Fluorescent Light.prefab");
        var utilityTubes = utilityFixture.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r=>r.name == "mounted_fluorescent_lights_a" || r.name == "mounted_fluorescent_lights_b").ToArray();
        if (utilityTubes.Length != 2)
            throw new System.InvalidOperationException("The utility room fixture must contain its two original tube meshes.");

        foreach (var oldPart in fitting.Cast<Transform>().ToArray())
            UnityEngine.Object.DestroyImmediate(oldPart.gameObject);

        var shell = G(fixtureName,fitting);
        var black = Plain("Lift Twin Tube Black Housing",new Color(.046f,.046f,.040f),.31f,.30f);
        LiftPiece("Black mounting tray",shell,new Vector3(0,-.011f,0),new Vector3(.675f,.022f,.171f),black,.006f);
        foreach (float side in new[] { -1f,1f })
        {
            string end = side < 0 ? "Left" : "Right";
            LiftPiece(end+" end plate",shell,new Vector3(side*.317f,-.025f,0),
                new Vector3(.026f,.032f,.158f),black,.006f);
            end = side < 0 ? "Front" : "Rear";
            LiftPiece(end+" shade lip",shell,new Vector3(0,-.025f,side*.079f),
                new Vector3(.625f,.032f,.015f),black,.004f);
        }

        var tubeMount = G("Utility room fluorescent model",shell);
        tubeMount.localPosition = new Vector3(0,-.021f,0);
        tubeMount.localScale = Vector3.one*.68f;
        foreach (var source in utilityTubes)
        {
            var part = G(source.name,tubeMount);
            part.localPosition = utilityFixture.transform.InverseTransformPoint(source.transform.position);
            part.localRotation = Quaternion.Inverse(utilityFixture.transform.rotation)*source.transform.rotation;
            part.localScale = source.transform.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = source.shadowCastingMode;
        }
    }

    [MenuItem("Horror Game/Apartment/Match Elevator Landings to First Floor")]
    public static void MatchElevatorLandingsToFirstFloor()
    {
        var pockets = LiftPocketFinishes();
        EditOfficeScene(OfficeScenes[0], apartment =>
        {
            var lift = apartment.GetComponentInChildren<ElevatorController>(true);
            MatchLiftLandingsToLobby(lift);
            foreach (var landing in lift.landings)
                ApplyLiftPocketFinishes(landing, pockets);
        });
        EditOfficeScene(OfficeScenes[1], apartment =>
            ApplyLiftPocketFinishes(apartment.Find("Ground Floor/Lobby/Elevator Landing"), pockets));
        AssetDatabase.SaveAssets();
    }

    static void MatchLiftLandingsToLobby(ElevatorController lift)
    {
        int lobbyIndex = System.Array.IndexOf(lift.landingFloors, 1);
        var lobby = lift.landings[lobbyIndex];
        var referenceFixture = lobby.Find("Entrance Details/Ceiling batten fixture");
        var referenceLight = lobby.Find("Entrance Details/Light").GetComponent<Light>();
        var referenceSeal = lift.rightDoors[lobbyIndex].Find("Meeting Seal");
        var mood = lift.gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<LightingMoodController>(true)).Single();
        var profiles = new[] { mood.normal, mood.horror };
        int referenceIndex = System.Array.IndexOf(mood.lamps, referenceLight);
        if (referenceIndex < 0 || profiles.Any(profile => profile == null || profile.lamps.Length != mood.lamps.Length))
            throw new System.InvalidOperationException("The lobby light must be registered in both apartment lighting moods.");

        var referencePosition = referenceLight.transform.localPosition;
        var referenceDirection = referenceLight.transform.localRotation * Vector3.forward;
        var aim = referencePosition + referenceDirection * ((.02f - referencePosition.z) / referenceDirection.z);
        var referenceDisplay = referenceLight.transform.parent.InverseTransformPoint(lobby.Find("Floor Display").position);
        float referenceOffset = Vector3.Angle(referenceDirection, referenceDisplay - referencePosition);
        var neutralLight = LightingMoodPreset.Lamp.Capture(referenceLight);

        // The earlier mood profiles still hold the old narrow light. Keep the color and
        // relative dimming of horror mode while using the first-floor fixture's new beam.
        var oldNormal = mood.normal.lamps[referenceIndex];
        var oldHorror = mood.horror.lamps[referenceIndex];
        var horrorLight = neutralLight;
        horrorLight.intensity *= oldNormal.intensity > 0 ? oldHorror.intensity / oldNormal.intensity : 1;
        horrorLight.color = oldHorror.color;
        horrorLight.useTemperature = oldHorror.useTemperature;
        horrorLight.temperature = oldHorror.temperature;
        mood.normal.lamps[referenceIndex] = neutralLight;
        mood.horror.lamps[referenceIndex] = horrorLight;

        for (int i = 0; i < lift.landings.Length; i++)
        {
            if (i == lobbyIndex) continue;
            var landing = lift.landings[i];
            var fixture = landing.Find("Entrance Details/Ceiling batten fixture");
            var fixturePosition = referenceFixture.localPosition;
            fixturePosition.y = fixture.localPosition.y;
            fixture.localPosition = fixturePosition;
            fixture.localRotation = referenceFixture.localRotation;
            fixture.localScale = referenceFixture.localScale;

            var light = landing.Find("Entrance Details/Light").GetComponent<Light>();
            var lightPosition = referencePosition;
            lightPosition.y = Mathf.Min(referencePosition.y, fixturePosition.y - .008f);
            light.transform.localPosition = lightPosition;
            light.transform.localRotation = Quaternion.LookRotation(aim - lightPosition);
            var display = light.transform.parent.InverseTransformPoint(landing.Find("Floor Display").position);
            // Open the cone a little under the basement soffit so it still reaches the display.
            float widerCone = Mathf.Max(0, 2 * (Vector3.Angle(aim - lightPosition, display - lightPosition) - referenceOffset));
            var fittedLight = neutralLight;
            fittedLight.spotAngle = Mathf.Min(179, fittedLight.spotAngle + widerCone);
            fittedLight.Apply(light);

            int lightIndex = System.Array.IndexOf(mood.lamps, light);
            if (lightIndex < 0)
            {
                lightIndex = mood.lamps.Length;
                System.Array.Resize(ref mood.lamps, lightIndex + 1);
                mood.lamps[lightIndex] = light;
            }
            foreach (var profile in profiles)
            {
                if (profile.lamps.Length < mood.lamps.Length)
                    System.Array.Resize(ref profile.lamps, mood.lamps.Length);
                var fit = profile.lamps[referenceIndex];
                fit.spotAngle = Mathf.Min(179, fit.spotAngle + widerCone);
                profile.lamps[lightIndex] = fit;
                EditorUtility.SetDirty(profile);
            }

            var door = lift.rightDoors[i];
            if (door.Find(referenceSeal.name) == null)
            {
                var seal = UnityEngine.Object.Instantiate(referenceSeal.gameObject, door, false);
                seal.name = referenceSeal.name;
            }
        }
    }

    static void RefineLiftFront(Transform landing)
    {
        var details = landing.Find("Entrance Details");
        var metal = Plain("Lift Folded Edge Steel", new Color(.225f,.242f,.205f), .23f, .36f);
        metal.SetTexture("_BumpMap", M("Green Steel").GetTexture("_BumpMap"));
        metal.SetFloat("_BumpScale", .07f);
        metal.EnableKeyword("_NORMALMAP");
        var backing = Plain("Lift Notice Backplate", new Color(.20f,.202f,.17f), .22f, .30f);
        var tread = Plain("Lift Worn Integral Sill", new Color(.215f,.216f,.181f), .32f, .45f);
        tread.SetTexture("_BumpMap", M("Green Steel").GetTexture("_BumpMap"));
        tread.SetFloat("_BumpScale", .12f);
        tread.EnableKeyword("_NORMALMAP");

        bool basement = landing.parent.name == "B1";
        float front = basement ? -.111f : -.064f;
        foreach (var cover in details.Cast<Transform>().Where(t => t.name == "Door Pocket Cover").ToArray())
        {
            float side = Mathf.Sign(cover.localPosition.x);
            LiftResize(cover, new Vector3(side*.955f,1.10f,front+.018f), new Vector3(.725f,2.20f,.036f));
            LiftPiece(side < 0 ? "Left folded wall edge" : "Right folded wall edge", details,
                new Vector3(side*1.302f,1.102f,-.036f), new Vector3(.039f,2.204f,2*(-.036f-front+.006f)), metal);
            LiftPiece(side < 0 ? "Left pocket cover top" : "Right pocket cover top", details,
                new Vector3(side*.953f,2.199f,front+.009f), new Vector3(.728f,.016f,.036f), metal);
        }

        var notice = landing.Find("Inspection Certificate");
        if (notice != null)
        {
            notice.localPosition = new Vector3(1.096f,1.796f,front-.007f);
            notice.GetComponent<Renderer>().sharedMaterial = LiftPrint("Landing Inspection Certificate", true);
            LiftPiece("Notice backing", details, new Vector3(1.096f,1.796f,front-.002f),
                new Vector3(.334f,.464f,.008f), backing);
        }

        SetLiftLocalZ(landing.Find("Call Panel"), front-.022f);
        SetLiftLocalZ(details.Find("Call Buttons"), front-.050f);
        foreach (var screw in details.Cast<Transform>().Where(t => t.name == "Panel Screw"))
            SetLiftLocalZ(screw, front-.048f);

        var equipment = landing.Find("Elevator Equipment");
        if (equipment != null)
        {
            var cabinet = equipment.Find("Service Cabinet");
            var latch = equipment.Find("Cabinet Latch");
            cabinet.localPosition = new Vector3(-1.050f,1.55f,front-.059f);
            latch.localPosition = new Vector3(-.900f,1.55f,front-.188f);
            foreach (var pipe in equipment.Cast<Transform>().Where(t => t.name == "Service Pipe" || t.name == "Pipe Coupling"))
                pipe.gameObject.SetActive(false);
        }

        foreach (var rail in details.Cast<Transform>().Where(t => t.name == "Sill Track" || t.name == "Sill Screw"))
            rail.gameObject.SetActive(false);
        var threshold = landing.Find("Threshold");
        if (!threshold.TryGetComponent<BoxCollider>(out var sillCollider)) sillCollider = threshold.gameObject.AddComponent<BoxCollider>();
        LiftResize(threshold, new Vector3(0,.002f,.013f), new Vector3(1.18f,.012f,.215f));
        sillCollider.center = Vector3.zero;
        threshold.GetComponent<Renderer>().sharedMaterial = tread;
        BuildLiftIndicator(landing, metal);
        AimCeilingLiftLight(landing, basement);
    }

    static void SetLiftLocalZ(Transform part, float depth)
    {
        var position = part.localPosition;
        position.z = depth;
        part.localPosition = position;
    }

    static void BuildLiftIndicator(Transform landing, Material metal)
    {
        var display = landing.Find("Floor Display");
        var details = landing.Find("Entrance Details");
        landing.Find("Indicator Housing").gameObject.SetActive(false);
        landing.Find("Indicator Glass").gameObject.SetActive(false);
        display.Find("Display Housing")?.gameObject.SetActive(false);
        var lens = Plain("Lift Smoked Indicator Lens", new Color(.052f,.042f,.028f), .64f, .16f);
        var gasket = Plain("Lift Indicator Gasket", new Color(.071f,.063f,.051f), .25f);
        var ink = FinishLiftIndicatorInk();
        LiftPiece("Indicator mounting plate", details, new Vector3(0,2.55f,-.054f), new Vector3(.330f,.169f,.071f), metal,.006f);
        LiftPiece("Indicator seal", details, new Vector3(0,2.55f,-.088f), new Vector3(.256f,.143f,.017f), gasket,.005f);
        LiftPiece("Smoked display window", details, new Vector3(0,2.55f,-.094f), new Vector3(.220f,.126f,.009f), lens,.003f);
        var casing = details.Find("Indicator mounting plate");
        if (casing.Find("Screw") == null)
            foreach (float x in new[] { -.146f,.146f })
                foreach (float y in new[] { -.063f,.063f })
                    CabinScrew(casing, new Vector3(x,y,-.035f), Quaternion.identity);
        foreach (var segment in display.Cast<Transform>().Where(t => t.name == "LED Segment" || t.name == "Up Arrow" || t.name == "Down Arrow"))
            segment.GetComponent<Renderer>().sharedMaterial = ink;
        if (display.Find("B")?.GetComponent<TextMesh>() is TextMesh prefix)
            prefix.color = new Color(.93f,.44f,.19f);
        ShieldLiftIndicator(landing, gasket);
    }

    static void ShieldLiftIndicator(Transform landing, Material material)
    {
        var details = landing.Find("Entrance Details");
        // Recess the display segments behind an opaque hood and back.
        const float displayHeight = 2.55f;
        LiftPiece("Indicator opaque back", details, new Vector3(0,displayHeight,-.079f),
            new Vector3(.256f,.144f,.022f),material);
        foreach (float side in new[] { -1f,1f })
        {
            string edge = side < 0 ? "Lower" : "Upper";
            LiftPiece(edge+" indicator hood", details, new Vector3(0,displayHeight+side*.065f,-.106f),
                new Vector3(.240f,.008f,.030f),material);
            edge = side < 0 ? "Left" : "Right";
            LiftPiece(edge+" indicator hood", details, new Vector3(side*.119f,displayHeight,-.106f),
                new Vector3(.008f,.127f,.030f),material);
        }
    }

    public static void ApplyLiftIndicatorFinish()
    {
        FinishLiftIndicatorInk();
        AssetDatabase.SaveAssets();
    }

    public static void FitCabinIndicatorWindows()
    {
        foreach (string path in OfficeScenes)
            EditOfficeScene(path, apartment =>
            {
                var cabin = apartment.GetComponentInChildren<ElevatorController>(true)?.cabin ??
                    apartment.Find("Ground Floor/Lobby/Elevator Landing/Elevator Cabin");
                FitCabinIndicatorWindow(cabin);
            },preservePendingChanges:true);

        const string prefab = Base + "Prefabs/Elevator Cabin.prefab";
        var contents = PrefabUtility.LoadPrefabContents(prefab);
        try
        {
            FitCabinIndicatorWindow(contents.transform);
            PrefabUtility.SaveAsPrefabAsset(contents,prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        AssetDatabase.SaveAssets();
    }

    static void FitCabinIndicatorWindow(Transform cabin)
    {
        var display = cabin?.Find("Control Panel/Floor Display");
        if (display == null) return;
        SetLiftLocalZ(display,-.0185f);
        var backing = Plain("Cabin Display Black Acrylic",new Color(.029f,.025f,.024f),.28f);
        var trim = Plain("Cabin Display Dark Bezel",new Color(.074f,.067f,.062f),.28f,.20f);
        var ink = FinishLiftIndicatorInk();
        LiftPiece("Display Housing",display,new Vector3(0,.0000f,.0025f),
            new Vector3(.190f,.133f,.009f),backing);
        foreach (float side in new[] { -1f,1f })
        {
            LiftPiece(side < 0 ? "Lower bezel" : "Upper bezel",display,new Vector3(0,side*.060f,-.0038f),
                new Vector3(.181f,.011f,.0094f),trim);
            LiftPiece(side < 0 ? "Left bezel" : "Right bezel",display,new Vector3(side*.086f,0,-.0038f),
                new Vector3(.010f,.112f,.0094f),trim);
        }

        const float digitPlane = -.0045f;
        foreach (var part in display.Cast<Transform>().Where(t => t.name == "LED Segment" || t.name == "Up Arrow" || t.name == "Down Arrow"))
        {
            SetLiftLocalZ(part,digitPlane);
            if (part.name == "LED Segment")
            {
                bool horizontal = Mathf.Abs(part.localPosition.y)<.001f || Mathf.Abs(part.localPosition.y)>.04f;
                part.GetComponent<MeshFilter>().sharedMesh = FlatCabinDigit(horizontal);
            }
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        var prefix = display.Find("B");
        if (prefix != null) SetLiftLocalZ(prefix,digitPlane);

        string glassPath = Base + "Materials/Cabin Display Smoked Window.mat";
        var glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
        if (glass == null)
        {
            glass = new Material(M("Dirty Glass"));
            AssetDatabase.CreateAsset(glass,glassPath);
        }
        glass.SetColor("_BaseColor",new Color(.12f,.10f,.09f,.12f));
        glass.SetFloat("_Smoothness",.72f);
        glass.renderQueue = (int)RenderQueue.Transparent+10;
        EditorUtility.SetDirty(glass);
        if (display.Find("Smoked display cover") == null)
            Q("Smoked display cover",display,new Vector3(0,0,-.0071f),new Vector2(.163f,.110f),glass,Quaternion.identity);
        foreach (var renderer in display.GetComponentsInChildren<Renderer>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,0);
            renderer.lightmapIndex = -1;
        }
    }

    static Mesh FlatCabinDigit(bool horizontal)
    {
        string name = horizontal ? "Cabin Display Horizontal Segment" : "Cabin Display Vertical Segment";
        string path = Base+"Models/"+name+".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        float length = horizontal ? .044f : .039f;
        const float side = .0036f;
        float end = length*.5f;
        float inset = end-side;
        var vertices = new[]
        {
            new Vector3(-end,0,0),new Vector3(-inset,side,0),new Vector3(inset,side,0),
            new Vector3(end,0,0),new Vector3(inset,-side,0),new Vector3(-inset,-side,0)
        };
        if (!horizontal)
            for (int i=0;i<vertices.Length;i++)
                vertices[i] = new Vector3(-vertices[i].y,vertices[i].x,0);
        var mesh = new Mesh
        {
            name=name,
            vertices=vertices,
            triangles=new[] { 0,1,2,0,2,3,0,3,4,0,4,5 }
        };
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh,path);
        return mesh;
    }

    static Material FinishLiftIndicatorInk()
    {
        const string name = "Lift Amber Segment";
        string path = Base + "Materials/" + name + ".mat";
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material,path);
        }
        else if (material.shader != shader) material.shader = shader;
        material.SetColor("_BaseColor",new Color(.51f,.44f,.35f));
        material.SetFloat("_Metallic",0);
        material.SetFloat("_Smoothness",.15f);
        material.SetColor("_EmissionColor",new Color(.42f,.025f,.018f));
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        material.EnableKeyword("_EMISSION");
        mats[name] = material;
        EditorUtility.SetDirty(material);
        return material;
    }

    static void AimCeilingLiftLight(Transform landing, bool basement)
    {
        var details = landing.Find("Entrance Details");
        foreach (string name in new[] { "Entrance Light Housing", "Entrance Light Cover", "Old fixture mounts", "Reflected corridor light" })
            details.Find(name)?.gameObject.SetActive(false);

        float ceiling = basement ? 2.60f : landing.parent.name == "Lobby" ? 2.78f : 2.68f;
        var fitting = details.Find("Ceiling batten fixture") ?? G("Ceiling batten fixture", details);
        fitting.localPosition = new Vector3(0,ceiling,-.268f);
        FitBlackTwinTubeLiftFixture(fitting);

        var light = details.Find("Light").GetComponent<Light>();
        light.transform.localPosition = new Vector3(0,ceiling-.109f,-.70f);
        light.transform.rotation = Quaternion.LookRotation(landing.TransformPoint(new Vector3(0,1.70f,.02f))-light.transform.position);
        light.type = LightType.Spot;
        light.range = 3.1f;
        light.spotAngle = 84;
        light.innerSpotAngle = 61;
        light.intensity = 5.0f;
        light.useColorTemperature = true;
        light.colorTemperature = landing.gameObject.scene.name == "Menu Apartment" ? 4700 : 3690;
        light.shadows = LightShadows.Soft;
        light.shadowNearPlane = .06f;
        light.shadowBias = .018f;
        light.shadowNormalBias = .11f;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        if (!light.TryGetComponent<UniversalAdditionalLightData>(out _))
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
    }

    static void ReduceLobbyLiftSpill(Transform lobby)
    {
        var lamp = lobby.Cast<Transform>().Where(t => t.name == "Fluorescent Light")
            .OrderBy(t => Mathf.Abs(t.position.z-10.8f)).FirstOrDefault();
        if (lamp == null) return;
        foreach (var light in lamp.GetComponentsInChildren<Light>())
        {
            if (light.type == LightType.Spot) { light.intensity = 2.60f; light.range = 3.55f; }
            else if (light.name == "Tube Spill") light.intensity = .085f;
        }
    }

    static void FinishLiftCabin(Transform cabin, bool gameplay)
    {
        if (cabin == null) return;
        foreach (var label in cabin.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "Printed Paper" || r.name == "Lettering"))
        {
            string name = label.transform.parent.name;
            if (name != "Inspection Certificate" && name != "Maintenance Notice" && name != "Capacity Plate" && name != "Manufacturer Plate") continue;
            label.sharedMaterial = LiftPrint(name, label.name == "Printed Paper");
        }
        var returns = cabin.Find("Doorway Returns");
        if (returns != null)
        {
            var floor = cabin.Find("Cabin Floor");
            LiftResize(floor,new Vector3(0,-.055f,.804f),new Vector3(1.54f,.11f,1.592f));
            floor.GetComponent<BoxCollider>().center = Vector3.zero;
            foreach (var overlay in returns.Cast<Transform>().Where(t => t.name == "Floor Apron" || t.name == "Inner Sill" || t.name == "Sill Groove"))
                overlay.gameObject.SetActive(false);
        }
        if (!gameplay) return;
        foreach (var light in cabin.Find("Fluorescent Light").GetComponentsInChildren<Light>())
            if (light.type == LightType.Spot) light.intensity = 1.30f;
        foreach (var light in cabin.Find("Cabin Details").GetComponentsInChildren<Light>())
            if (light.type == LightType.Point) light.intensity = .20f;
    }
}
