using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class YuriUniversityImport
{
    const string Folder="Assets/Narrative/Resources/Night 2/";
    const string ModelPath=Folder+"Yuri University.fbx";

    [MenuItem("Horror Game/Narrative/Configure Yuri Character")]
    public static void Configure()
    {
        if(AssetImporter.GetAtPath(ModelPath) is not ModelImporter importer)return;
        importer.animationType=ModelImporterAnimationType.Legacy;
        importer.importAnimation=true;
        importer.importCameras=false;
        importer.importLights=false;
        importer.materialLocation=ModelImporterMaterialLocation.InPrefab;
        importer.SaveAndReimport();
        importer=(ModelImporter)AssetImporter.GetAtPath(ModelPath);
        var clips=importer.defaultClipAnimations;
        foreach(var clip in clips)
        {
            clip.loopTime=true;
            clip.wrapMode=WrapMode.Loop;
        }
        importer.clipAnimations=clips;
        var character=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var sourceMaterials=character.GetComponentsInChildren<Renderer>(true)
            .SelectMany(renderer=>renderer.sharedMaterials).Where(material=>material!=null).Distinct().ToArray();
        foreach(var source in sourceMaterials)
        {
            const string prefix="Yuri University ";
            string key=source.name.StartsWith(prefix,StringComparison.Ordinal)?source.name.Substring(prefix.Length):source.name;
            string path=Folder+"Materials/"+prefix+key+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material,path);
            }
            Color tone=key switch
            {
                "Yuri_Hair"=>new Color(.21f,.196f,.19f),
                "Skin_1"=>new Color(.89f,.762f,.700f),
                "Face_F"=>new Color(.96f,.98f,1),
                "Sweater_Cream"=>new Color(.82f,.84f,.78f),
                "Leggings_Grey"=>new Color(.31f,.37f,.43f),
                "Sneaker_Grey"=>new Color(.63f,.60f,.58f),
                "Sole_Coral"=>new Color(.30f,.268f,.24f),
                _=>new Color(.77f,.75f,.72f)
            };
            material.SetColor("_BaseColor",tone);
            material.SetFloat("_Smoothness",key=="Yuri_Hair"?.35f:.21f);
            string textures=Folder+"Textures/"+prefix+key;
            var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(textures+" Albedo.png");
            if(albedo!=null)material.SetTexture("_BaseMap",albedo);
            if(AssetImporter.GetAtPath(textures+" Normal.png") is TextureImporter normal)
            {
                if(normal.textureType!=TextureImporterType.NormalMap)
                {
                    normal.textureType=TextureImporterType.NormalMap;
                    normal.SaveAndReimport();
                }
                material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(textures+" Normal.png"));
                material.SetFloat("_BumpScale",key=="Yuri_Hair"?.66f:.48f);
                material.EnableKeyword("_NORMALMAP");
            }
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),key),material);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
        importer.SaveAndReimport();
    }
}
