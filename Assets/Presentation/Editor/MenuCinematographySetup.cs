using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class GamePresentationSetup
{
    [MenuItem("Horror Game/Presentation/Apply Menu Polish")]
    public static void ApplyMenuPolish()
    {
        var theme=AssetDatabase.LoadAssetAtPath<PresentationTheme>(ThemePath);
        theme.track=Art<Texture2D>("Engraved Track.png");
        theme.seam=Art<Texture2D>("Door Seam Edges.png");
        theme.backgrounds=Shots();
        EditorUtility.SetDirty(theme);
        foreach(var texture in new[]{theme.brush,theme.scratch,theme.track,theme.seam})
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;
            importer.filterMode=FilterMode.Bilinear;importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        ConfigureElevatorPeek();
        EditMenuScene(ApartmentPath,PolishApartmentMenu);
        EditMenuScene(StreetPath,PolishStreetMenu);
        AssetDatabase.SaveAssets();
    }

    static void EditMenuScene(string path,Action<Scene> configure)
    {
        var previous=SceneManager.GetActiveScene();
        var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            configure(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }

    static GameObject MenuObject(Transform parent,string name)
    {
        var child=parent.Find(name);
        if(child!=null)return child.gameObject;
        var item=new GameObject(name);
        item.transform.SetParent(parent,false);
        return item;
    }

    static Material MenuMaterial(string assetName,string texture,Color tint,bool transparent=false)
    {
        string path=Root+"Art/"+assetName+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material==null)
        {
            material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material,path);
        }
        material.SetColor("_BaseColor",tint);
        material.SetTexture("_BaseMap",Art<Texture2D>(texture));
        if(transparent)
        {
            material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static GameObject MenuPanel(Transform parent,string name,Material material,Vector3 at,Vector2 size,Quaternion facing)
    {
        var existing=parent.Find(name);
        var panel=existing!=null?existing.gameObject:GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name=name;
        panel.transform.SetParent(parent,false);
        panel.transform.SetPositionAndRotation(at,facing);
        panel.transform.localScale=new Vector3(size.x,size.y,1);
        if(panel.TryGetComponent<Collider>(out var collider))UnityEngine.Object.DestroyImmediate(collider);
        var renderer=panel.GetComponent<Renderer>();
        renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
        return panel;
    }

    static Light MenuLight(Transform parent,string name,Vector3 position,Vector3 target,float intensity,float range,Color color,float angle=75)
    {
        var node=MenuObject(parent,name);
        if(!node.TryGetComponent<Light>(out var light))light=node.AddComponent<Light>();
        node.transform.position=position;node.transform.LookAt(target);
        light.type=LightType.Spot;light.intensity=intensity;light.range=range;light.color=color;
        light.spotAngle=angle;light.innerSpotAngle=angle*.53f;light.shadows=LightShadows.None;
        return light;
    }

    static void PolishApartmentMenu(Scene scene)
    {
        var apartment=scene.GetRootGameObjects().Single(root=>root.name=="Apartment").transform;
        var landing=apartment.Find("Ground Floor/Lobby/Elevator Landing");
        ApartmentBuilder.AgeElevatorLanding(new[]{landing});
        var elevator=FindMark(scene,"elevator");
        elevator.ambience.clip=Art<AudioClip>("Elevator Motor.wav");elevator.ambience.volume=.42f;
        elevator.indicator=landing.Find("Floor Display").GetComponentInChildren<TextMesh>(true);
        var cabinLight=landing.Find("Elevator Cabin/Fluorescent Light").GetComponentsInChildren<Light>(true).First();
        cabinLight.intensity=.68f;
        SoftenHair(scene.GetRootGameObjects().Single(root=>root.name==Presence));

        var mark=FindMark(scene,"office");
        mark.ambience.clip=Art<AudioClip>("Office Room Tone.wav");mark.ambience.volume=.33f;
        var radio=MenuObject(mark.transform,"Quiet radio");
        if(!radio.TryGetComponent<AudioSource>(out var source))source=radio.AddComponent<AudioSource>();
        source.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Narrative/Desk Audio/Late Night Talk.wav");
        source.playOnAwake=false;source.loop=true;source.volume=.055f;
        mark.roomTone=source;
        var room=apartment.Find("Ground Floor/Management Room");
        ApartmentBuilder.ArrangeSecurityDesk(room,false);
        var chair=room.Find("Workstation/Office Chair");
        var register=room.Find("Desk Duty/Visitor Register Book");
        var displays=room.GetComponentsInChildren<Renderer>(true).Where(r=>r.name=="Surveillance Screen")
            .OrderByDescending(r=>r.bounds.center.y).ThenBy(r=>r.bounds.center.z).ToArray();
        GameObject Raster(string name,Renderer screen,Color tint)
        {
            var area=screen.bounds;
            var material=MenuMaterial(name,"Monitor Interference.png",tint);
            return MenuPanel(mark.transform,name,material,area.center+Vector3.left*(area.extents.x+.002f),
                new Vector2(area.size.z*.95f,area.size.y*.94f),Quaternion.Euler(0,90,0));
        }
        Raster("CRT standby raster",displays[0],new Color(.16f,.21f,.18f));
        var snow=Raster("Muted CRT interference",displays[^1],new Color(.82f,.92f,.86f));
        mark.variants=new[]{
            new MenuSetVariant{shots=new[]{"office-late"},detail=snow,moved=chair,moveBy=new Vector3(-.24f,0,.13f),turnBy=new Vector3(0,18,0)},
            new MenuSetVariant{shots=new[]{"office-late"},moved=register,moveBy=new Vector3(-.075f,0,.038f),turnBy=new Vector3(0,-10,0)}};
        snow.SetActive(false);
        mark.featured=OfficeLamp(scene);
        if(mark.featured!=null){mark.featured.intensity=1.06f;mark.featured.color=new Color(1,.77f,.49f);}
        MenuLight(mark.transform,"Cool light through office glass",new Vector3(-2.17f,2.35f,4.65f),
            new Vector3(-4.12f,1.18f,3.30f),1.25f,4.2f,new Color(.57f,.68f,.67f),85);
        MenuLight(mark.transform,"Office warm ceiling bounce",new Vector3(-5.05f,2.45f,5.1f),
            new Vector3(-3.37f,.85f,3.5f),1.15f,4.1f,new Color(.89f,.80f,.63f),86);
        SetFraming(scene,"office",new Vector3(-5.21f,1.62f,5.60f),new Vector3(-3.66f,1.01f,2.85f));
    }

    static void SoftenHair(GameObject actor)
    {
        string folder=Root+"Hasshaku/";
        var source=AssetDatabase.LoadAssetAtPath<Material>(folder+"Materials/Reference hair - opaque black fibers.mat");
        var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"Materials/Menu hair - matte fibers.mat");
        if(material==null)
        {
            material=new Material(source);
            AssetDatabase.CreateAsset(material,folder+"Materials/Menu hair - matte fibers.mat");
        }
        material.SetFloat("_Smoothness",.15f);material.SetFloat("_AlphaClip",0);
        material.SetFloat("_SpecularHighlights",0);material.SetFloat("_EnvironmentReflections",0);
        material.DisableKeyword("_ALPHATEST_ON");material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(material);
        foreach(var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.name.StartsWith("Hair - ")))
        {
            renderer.sharedMaterial=material;
            string path=folder+renderer.name+" Menu.asset";
            var dense=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(dense==null)
            {
                var original=renderer.sharedMesh;
                dense=UnityEngine.Object.Instantiate(original);
                var vertices=original.vertices;
                var normals=original.normals;
                float padding=.00047f/renderer.transform.lossyScale.x;
                for(int i=0;i<vertices.Length;i++)vertices[i]+=normals[i]*padding;
                dense.vertices=vertices;dense.RecalculateBounds();
                AssetDatabase.CreateAsset(dense,path);
            }
            renderer.sharedMesh=dense;renderer.skinnedMotionVectors=true;
        }
    }

    static void PolishStreetMenu(Scene scene)
    {
        var facade=scene.GetRootGameObjects().Single(root=>root.name=="Aoba Exterior").transform.Find("Building Facade");
        var apartment=FindMark(scene,"apartment");
        var alley=FindMark(scene,"alley");
        apartment.ambience.clip=Art<AudioClip>("Apartment Night.wav");apartment.ambience.volume=.37f;
        alley.ambience.clip=Art<AudioClip>("Alley Night.wav");alley.ambience.volume=.35f;
        SetFraming(scene,"apartment",new Vector3(20.10f,1.73f,56.7f),new Vector3(20.55f,4.20f,64));
        SetFraming(scene,"alley",new Vector3(.14f,1.60f,9.76f),new Vector3(-1.95f,1.86f,23));
        LightFacade(apartment);
        var panes=facade.Cast<Transform>().Where(t=>t.name=="Window Glass").Select(t=>t.GetComponent<Renderer>().bounds).ToArray();
        var warm=MenuMaterial("Apartment window light","Occupied Window.png",new Color(.80f,.75f,.66f));
        var dark=MenuMaterial("Apartment window unlit","Quiet Window.png",Color.white);
        var silhouette=MenuMaterial("Apartment window shadow","Late Window.png",new Color(.85f,.91f,.88f));
        var cloth=MenuMaterial("Thin window curtain","Moving Curtain.png",Color.white,true);
        var livedIn=MenuObject(apartment.transform,"Occupied apartment windows");
        var quiet=MenuObject(apartment.transform,"Darkened apartment windows");
        var late=MenuObject(apartment.transform,"Shape behind the window");
        Bounds Pane(float x,float y)=>panes.OrderBy(p=>Vector2.Distance(new Vector2(p.center.x,p.center.y),new Vector2(x,y))).First();
        void Insert(Transform group,string name,Material material,Bounds pane)
        {
            MenuPanel(group,name,material,pane.center+Vector3.back*.009f,new Vector2(pane.size.x*.97f,pane.size.y*.97f),Quaternion.identity);
        }
        var left=Pane(17.8f,4.42f);var right=Pane(25.7f,4.42f);var high=Pane(25.7f,7.32f);
        Insert(apartment.transform,"Warm stair-side window",warm,Pane(17.8f,1.52f));
        Insert(livedIn.transform,"West second-floor light",warm,left);
        Insert(livedIn.transform,"East third-floor light",warm,high);
        Insert(quiet.transform,"West window at rest",dark,left);
        Insert(quiet.transform,"Higher unlit apartment",dark,high);
        Insert(apartment.transform,"East second-floor light",warm,right);
        apartment.curtain=MenuPanel(quiet.transform,"Sheer curtain",cloth,right.center+new Vector3(.31f,0,-.013f),
            new Vector2(right.size.x*.56f,right.size.y*.96f),Quaternion.identity).transform;
        Insert(late.transform,"Backlit apartment curtain",silhouette,new Bounds(right.center+Vector3.back*.017f,right.size));
        apartment.variants=new[]{new MenuSetVariant{shots=new[]{"apartment"},detail=livedIn},
            new MenuSetVariant{shots=new[]{"apartment-mid","apartment-late"},detail=quiet},
            new MenuSetVariant{shots=new[]{"apartment-late"},detail=late}};
        livedIn.SetActive(false);quiet.SetActive(false);late.SetActive(false);
        alley.featured=MenuLight(alley.transform,"Vending machine street bounce",new Vector3(2.61f,1.7f,12.97f),
            new Vector3(.4f,.25f,14.0f),2.2f,5.7f,new Color(.57f,.74f,.79f),89);
        MenuLight(alley.transform,"Warm storefront spill",new Vector3(-2.49f,2.35f,16.55f),
            new Vector3(-.45f,.22f,16.86f),1.66f,8,new Color(.98f,.73f,.48f),76);
        AddDistantFigure(scene);
    }

    static void AddDistantFigure(Scene scene)
    {
        var actor=scene.GetRootGameObjects().FirstOrDefault(obj=>obj.name=="Figure at the junction");
        if(actor==null)
        {
            actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HasshakuImport.PrefabPath),scene);
            actor.name="Figure at the junction";
        }
        actor.transform.SetPositionAndRotation(new Vector3(.20f,.014f,53.4f),Quaternion.Euler(0,188,0));
        var rig=actor.GetComponentInChildren<Animator>(true);
        rig.runtimeAnimatorController.animationClips.Single(clip=>clip.name=="Idle").SampleAnimation(rig.gameObject,0);
        rig.enabled=false;
        foreach(var renderer in actor.GetComponentsInChildren<Renderer>(true))
        {
            if(renderer.name.Contains("surface"))renderer.enabled=false;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        MenuLight(actor.transform,"Distant streetlight bounce",new Vector3(.65f,2.85f,52.42f),
            new Vector3(.2f,1.4f,53.4f),.65f,3.2f,new Color(.58f,.64f,.63f),51);
        actor.SetActive(false);
    }
}
