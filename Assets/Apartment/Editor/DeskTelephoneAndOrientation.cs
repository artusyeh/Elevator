using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class ApartmentBuilder
{
    static readonly string[] OfficeScenes={"Assets/Scenes/Apartment.unity","Assets/Presentation/Scenes/Menu Apartment.unity"};

    [MenuItem("Horror Game/Apartment/Update Desk Telephone and Orientation")]
    public static void UpdateDeskTelephoneAndOrientation()
    {
        foreach(string path in OfficeScenes)
        {
            EditOfficeScene(path,apartment=>
            {
                var room=apartment.Find("Ground Floor/Management Room");
                SetDeskTelephoneAndOrientation(room,BoundsOf(room.Find("Workstation/Management Desk")).max.y);
            });
        }
        AssetDatabase.SaveAssets();
    }

    static void EditOfficeScene(string path,Action<Transform> change,bool preservePendingChanges=false)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode before editing the office.");
        var old=SceneManager.GetActiveScene();
        var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            if(scene.isDirty&&!preservePendingChanges)throw new InvalidOperationException("Save the open scene before updating its layout.");
            SceneManager.SetActiveScene(scene);
            change(scene.GetRootGameObjects().Single(root=>root.name=="Apartment").transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            SceneManager.SetActiveScene(old);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }

    static void SetDeskTelephoneAndOrientation(Transform room,float deskTop)
    {
        var desk=room.Find("Workstation/Management Desk");
        var center=BoundsOf(desk).center;
        desk.localRotation=Quaternion.Euler(0,270,0);
        var offset=center-BoundsOf(desk).center;
        desk.position+=new Vector3(offset.x,0,offset.z);
        RecordPose(desk);

        var station=room.Find("Workstation/Desk Items/Telephone Station");
        var alternate=station.Find("Push-button Desk Telephone");
        if(alternate!=null)UnityEngine.Object.DestroyImmediate(alternate.gameObject);
        var model=station.Find("Telephone");
        model.gameObject.SetActive(true);
        foreach(Transform part in model)
            if(part.name=="Coiled Cord")part.gameObject.SetActive(false);
        model.position+=Vector3.up*(deskTop+.001f-BoundsOf(model).min.y);
        RecordPose(model);
        if(station.TryGetComponent<BoxCollider>(out var hit))
        {
            var bounds=BoundsOf(model);
            hit.center=station.InverseTransformPoint(bounds.center);
            hit.size=new Vector3(bounds.size.z+.02f,bounds.size.y+.02f,bounds.size.x+.02f);
        }

        var pad=room.Find("Security Office Story Props/Current Shift Sign In Pad");
        pad.SetPositionAndRotation(new Vector3(-2.802f,deskTop+.0015f,3.040f),Quaternion.Euler(0,90,0));
        foreach(Transform child in pad)
            if(child.name!="Shift sign-in sheet")child.gameObject.SetActive(false);
        var sheet=pad.Find("Shift sign-in sheet");
        if(sheet==null)
        {
            var stock=Plain("Office Shift Sign-in Sheet",new Color(.93f,.90f,.82f),.22f);
            stock.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Narrative/Whiteboard/Desk Shift Sheet.png"));
            sheet=Q("Shift sign-in sheet",pad,Vector3.zero,new Vector2(.110f,.142f),stock,Quaternion.Euler(90,0,0));
        }
        if(pad.TryGetComponent<BoxCollider>(out var binding))
        {
            binding.center=new Vector3(0,.006f,0);
            binding.size=new Vector3(.112f,.012f,.144f);
        }
        RecordPose(pad);
    }
}
