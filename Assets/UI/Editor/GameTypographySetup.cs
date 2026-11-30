using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public static class GameTypographySetup
{
    const string FontFolder = "Assets/UI/Typography/";
    const string ResourceFolder = "Assets/UI/Resources/Typography";
    const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
    static readonly string[] PlayerPrefabs = {
        "Assets/Interaction/Prefabs/Interaction UI.prefab",
        "Assets/Narrative/Resources/Narrative/Narrative Runtime.prefab",
        "Assets/Phone/Resources/Phone/Phone.prefab"
    };

    [MenuItem("Horror Game/UI/Apply Game Typography")]
    public static void Install()
    {
        var settings=AssetDatabase.LoadAssetAtPath<TMP_Settings>(SettingsPath);
        if(settings==null)throw new InvalidOperationException("Import the Unity TextMeshPro Essential Resources first.");
        if(!AssetDatabase.IsValidFolder("Assets/UI/Resources"))
            AssetDatabase.CreateFolder("Assets/UI","Resources");
        if(!AssetDatabase.IsValidFolder(ResourceFolder))
            AssetDatabase.CreateFolder("Assets/UI/Resources","Typography");
        string profilePath=ResourceFolder+"/Game Typography.asset";
        var profile=AssetDatabase.LoadAssetAtPath<GameTypography>(profilePath);
        if(profile==null)
        {
            profile=ScriptableObject.CreateInstance<GameTypography>();
            AssetDatabase.CreateAsset(profile,profilePath);
        }
        // Barlow leaves a few UI symbols uncovered. Preserve existing arrows and
        // receipt ticks through the existing licensed fallback without changing copy.
        var symbolFont=AssetDatabase.LoadAssetAtPath<Font>(FontFolder+"IBMPlexSans-Regular.ttf");
        var symbolSdf=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder+"IBMPlexSans-Regular SDF.asset");
        if(symbolFont==null||symbolSdf==null)throw new InvalidOperationException("Missing UI symbol fallback.");
        for(int i=0;i<symbolSdf.fontWeightTable.Length;i++)
            symbolSdf.fontWeightTable[i]=default;
        EditorUtility.SetDirty(symbolSdf);
        profile.regular=LoadFont("BarlowSemiCondensed-Regular",symbolFont,symbolSdf,out profile.regularSdf);
        profile.light=LoadFont("BarlowSemiCondensed-Light",symbolFont,symbolSdf,out profile.lightSdf);
        profile.medium=LoadFont("BarlowSemiCondensed-Medium",symbolFont,symbolSdf,out profile.mediumSdf);
        profile.semiBold=LoadFont("BarlowSemiCondensed-SemiBold",symbolFont,symbolSdf,out profile.semiBoldSdf);
        LoadFont("BarlowCondensed-Regular",symbolFont,symbolSdf,out profile.inspectionSdf);
        profile.primary=new Color(.87f,.86f,.82f);
        profile.muted=new Color(.67f,.67f,.63f);
        foreach(var asset in new[]{profile.regularSdf,profile.lightSdf,profile.mediumSdf,profile.semiBoldSdf})
        {
            var weights=asset.fontWeightTable;
            weights[3].regularTypeface=profile.lightSdf;
            weights[4].regularTypeface=profile.regularSdf;
            weights[5].regularTypeface=profile.mediumSdf;
            weights[6].regularTypeface=profile.semiBoldSdf;
            weights[7].regularTypeface=profile.mediumSdf;
            EditorUtility.SetDirty(asset);
        }
        TMP_Settings.defaultFontAsset=profile.regularSdf;
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(profile);

        foreach(string prefab in PlayerPrefabs)
        {
            var root=PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var texts=root.GetComponentsInChildren<Text>(true);
                foreach(var text in texts)profile.ApplyLegacy(text);
                foreach(var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))profile.ApplyNew(text);
                foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))
                    if(canvas.GetComponent<GameTypographyScope>()==null)canvas.gameObject.AddComponent<GameTypographyScope>();
                PrefabUtility.SaveAsPrefabAsset(root,prefab);
                Debug.Log($"Typography: updated {texts.Length} labels and text fields in {Path.GetFileName(prefab)}.");
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        var phone=AssetDatabase.LoadAssetAtPath<PhoneUiTheme>("Assets/Phone/Modern UI Theme.asset");
        if(phone!=null)
        {
            phone.font=profile.regular;
            phone.text=profile.primary;
            phone.muted=profile.muted;
            EditorUtility.SetDirty(phone);
        }
        AssetDatabase.SaveAssets();
    }

    static Font LoadFont(string name, Font symbolFont, TMP_FontAsset symbolSdf, out TMP_FontAsset sdf)
    {
        string fontPath=FontFolder+name+".ttf";
        var importer=AssetImporter.GetAtPath(fontPath) as TrueTypeFontImporter;
        if(importer==null)throw new InvalidOperationException("Missing official Barlow font: "+name);
        string symbolFamily=symbolFont.fontNames[0];
        if(!importer.fontNames.Contains(symbolFamily)||importer.fontReferences==null||!importer.fontReferences.Contains(symbolFont))
        {
            importer.fontNames=new[]{importer.fontNames[0],symbolFamily};
            importer.fontReferences=new[]{symbolFont};
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }
        var font=AssetDatabase.LoadAssetAtPath<Font>(fontPath);
        string path=FontFolder+name+" SDF.asset";
        sdf=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if(sdf!=null)return font;
        sdf=TMP_FontAsset.CreateFontAsset(font,64,7,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
        if(sdf==null||sdf.material==null)throw new InvalidOperationException("Could not create TMP font asset for "+name);
        sdf.name=name+" SDF";
        var characters=Enumerable.Range(32,95).Select(value=>(uint)value)
            .Concat("¥·–—…“”‘’×".Select(c=>(uint)c)).ToArray();
        if(!sdf.TryAddCharacters(characters,out uint[] missing))
            Debug.LogWarning(name+" missing glyphs: "+string.Join(", ",missing.Select(c=>"U+"+c.ToString("X4"))));
        AssetDatabase.CreateAsset(sdf,path);
        foreach(var atlas in sdf.atlasTextures)
        {
            atlas.name=name+" Atlas";
            AssetDatabase.AddObjectToAsset(atlas,sdf);
        }
        sdf.material.name=name+" Material";
        AssetDatabase.AddObjectToAsset(sdf.material,sdf);
        sdf.fallbackFontAssetTable=new System.Collections.Generic.List<TMP_FontAsset>{symbolSdf};
        EditorUtility.SetDirty(sdf);
        return font;
    }
}
