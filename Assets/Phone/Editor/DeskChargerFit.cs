using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ApartmentBuilder
{
    public static string RefitDeskChargers()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Use Edit Mode to fit desk props.");
        var results=new System.Collections.Generic.List<string>();
        foreach(string path in new[]{"Assets/Scenes/Apartment.unity","Assets/Scenes/Alley.unity"})
        {
            var scene=SceneManager.GetSceneByPath(path);
            bool opened=!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var station=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<PhoneChargingStation>(true))
                    .Single(item=>item.stationId=="security-office-desk");
                results.Add(scene.name+": "+RefitDeskCharger(station));
                if(path.EndsWith("/Apartment.unity",StringComparison.Ordinal))
                    PrefabUtility.SaveAsPrefabAsset(station.gameObject,"Assets/Phone/Desk Phone Charger.prefab");
                EditorSceneManager.SaveScene(scene);
            }
            finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
        }
        AssetDatabase.SaveAssets();
        return string.Join("\n",results);
    }

    static string RefitDeskCharger(PhoneChargingStation charger)
    {
        var station=charger.transform;
        var office=station.parent;
        var pen=office.GetComponentsInChildren<Transform>(true).Single(item=>item.name=="Pen");
        var desktop=office.GetComponentsInChildren<MeshRenderer>(true).Single(renderer=>
            renderer.name=="metal_office_desk"&&OverFootprint(renderer.bounds,station.position)).bounds;
        var phone=charger.dockedPhone.transform;
        var body=phone.GetComponentsInChildren<MeshRenderer>(true).Single(renderer=>renderer.name=="Rounded Body");
        var plug=station.Find("Mains Plug");
        var plugWorld=plug!=null?plug.position:station.TransformPoint(new Vector3(1.19f,-.439f,1.61f));

        foreach(string old in new[]{"USB Charger","Charging Cable","USB Connector","Charger Supply Lead","Charging Pad"})
        {
            var previous=station.Find(old);
            if(previous!=null)UnityEngine.Object.DestroyImmediate(previous.gameObject);
        }
        var origin=station.position;
        origin.y=desktop.max.y+.0003f;
        station.position=origin;
        if(plug==null)
        {
            PhonePart("Mains Plug",station,station.InverseTransformPoint(plugWorld),new Vector3(.032f,.030f,.024f),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Phone/Materials/Black Body.mat"),.004f);
            plug=station.Find("Mains Plug");
            plug.gameObject.layer=0;
        }
        else plug.position=plugWorld;
        pen.position+=Vector3.up*(desktop.max.y-BoundsOf(pen).min.y+.0002f);

        // Fit the casing to the phone silhouette and keep an exposed edge around the screen.
        float width=body.bounds.size.x+.029f;
        float depth=body.bounds.size.z+.031f;
        const float housingHeight=.012f;
        const float topHeight=.002f;
        var pad=G("Charging Pad",station);
        var housing=PhoneMaterial("Charging Pad Graphite",new Color(.061f,.070f,.071f),.24f,.08f);
        var rubber=PhoneMaterial("Charging Pad Rubber",new Color(.115f,.128f,.128f),.20f);
        var indicator=PhoneMaterial("Charging Pad Indicator",new Color(.35f,.68f,.56f),.45f);
        indicator.EnableKeyword("_EMISSION");
        indicator.SetColor("_EmissionColor",new Color(.20f,.61f,.40f)*.5f);
        var port=PhoneMaterial("Charging Pad Cable Boot",new Color(.023f,.027f,.028f),.31f);
        PhonePart("Graphite housing",pad,new Vector3(0,housingHeight*.5f,0),new Vector3(width,housingHeight,depth),housing,.006f);
        PhonePart("Non-slip top",pad,new Vector3(0,housingHeight+topHeight*.5f,0),
            new Vector3(width-.006f,topHeight,depth-.006f),rubber,.002f);
        PhonePart("Status light",pad,new Vector3(-width*.5f+.003f,.010f,-depth*.20f),
            new Vector3(.003f,.002f,.013f),indicator,.001f);
        PhonePart("Cable strain relief",pad,new Vector3(0,.005f,-depth*.5f-.006f),
            new Vector3(.010f,.007f,.015f),port,.002f);

        // Center the actual model over the pad and put its back against the rubber surface.
        var phoneBounds=WorldModelBounds(phone);
        var p=charger.phonePlacement.position;
        p+=new Vector3(origin.x-phoneBounds.center.x,origin.y+housingHeight+topHeight-phoneBounds.min.y+.0002f,origin.z-phoneBounds.center.z);
        charger.phonePlacement.position=p;
        var hit=station.GetComponent<BoxCollider>();
        hit.center=new Vector3(0,.025f,0);
        hit.size=new Vector3(Mathf.Max(.17f,width),.06f,Mathf.Max(.23f,depth));
        var socket=station.InverseTransformPoint(plugWorld);
        float edge=station.InverseTransformPoint(new Vector3(origin.x,origin.y,desktop.min.z)).z;
        CommonRoute("Charger Supply Lead",station,.0022f,"Black Rubber",
            new Vector3(0,.005f,-depth*.5f-.011f),new Vector3(.008f,.0028f,edge+.022f),
            new Vector3(.012f,.0028f,edge-.009f),new Vector3(.012f,-.068f,edge-.009f),
            new Vector3(.020f,-.52f,edge-.005f),new Vector3(socket.x-.06f,-.52f,edge-.005f),
            new Vector3(socket.x-.06f,-.52f,socket.z),socket);
        foreach(var renderer in pad.GetComponentsInChildren<Renderer>(true))
        {
            renderer.gameObject.layer=0;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows=true;
        }
        return $"desk {desktop.max.y:F4} m, pen gap {(BoundsOf(pen).min.y-desktop.max.y)*1000:F1} mm, phone-to-pad gap {(WorldModelBounds(phone).min.y-(origin.y+housingHeight+topHeight))*1000:F1} mm";
    }

    static bool OverFootprint(Bounds bounds,Vector3 point) =>
        point.x>=bounds.min.x&&point.x<=bounds.max.x&&point.z>=bounds.min.z&&point.z<=bounds.max.z;

    static Bounds WorldModelBounds(Transform model)
    {
        var bounds=new Bounds();
        bool first=true;
        foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh=filter.sharedMesh;
            if(mesh==null)continue;
            for(int corner=0;corner<8;corner++)
            {
                var signs=new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1);
                var point=filter.transform.TransformPoint(mesh.bounds.center+Vector3.Scale(mesh.bounds.extents,signs));
                if(first){bounds=new Bounds(point,Vector3.zero);first=false;}
                else bounds.Encapsulate(point);
            }
        }
        if(first)throw new InvalidOperationException("The docked phone has no model.");
        return bounds;
    }
}
