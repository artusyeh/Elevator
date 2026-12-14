using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HasshakuImport
{
    const string Folder="Assets/Presentation/Hasshaku/";
    public const string PrefabPath=Folder+"Hasshaku-sama.prefab";
    internal const string Fbx=Folder+"Hasshaku-sama.fbx";
    const string Motion=Folder+"Hasshaku Motion.fbx";
    [Serializable]sealed class Materials { public MaterialSource[] materials; }
    [Serializable]sealed class MaterialSource { public string name,image;public float[] color;public float roughness;public bool alpha; }
    [Serializable]sealed class Corrections { public string[] names;public CorrectiveClip[] clips; }
    [Serializable]sealed class CorrectiveClip { public string name;public float[] times;public CurveSample[] samples; }
    [Serializable]sealed class CurveSample { public float[] weights; }
    static readonly string[] Actions={"Idle","SlowWalk","BendDown","StraightenUp","HeadTilt"};

    [MenuItem("Horror Game/Presentation/Import Hasshaku-sama")]
    public static void BuildAsset()
    {
        if(!File.Exists(Fbx))throw new InvalidOperationException("The converted source FBX is missing.");
        if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)!=null)return;
        var importer=(ModelImporter)AssetImporter.GetAtPath(Fbx);
        importer.animationType=ModelImporterAnimationType.Generic;
        importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation=false;
        importer.importBlendShapes=true;
        importer.preserveHierarchy=true;
        importer.importCameras=false;importer.importLights=false;
        importer.skinWeights=ModelImporterSkinWeights.Standard;
        importer.SaveAndReimport();
        var motionImporter=(ModelImporter)AssetImporter.GetAtPath(Motion);
        if(motionImporter==null)throw new InvalidOperationException("The converted motion FBX is missing.");
        motionImporter.animationType=ModelImporterAnimationType.Generic;
        motionImporter.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        motionImporter.importAnimation=true;
        motionImporter.preserveHierarchy=true;
        var definitions=motionImporter.defaultClipAnimations;
        foreach(var take in definitions)
            take.loopTime=take.name.EndsWith("Idle",StringComparison.OrdinalIgnoreCase)||take.name.EndsWith("SlowWalk",StringComparison.OrdinalIgnoreCase);
        motionImporter.clipAnimations=definitions;
        motionImporter.SaveAndReimport();
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var available=AssetDatabase.LoadAllAssetsAtPath(Motion).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
        if(Actions.Any(action=>!available.Any(clip=>clip.name.EndsWith(action,StringComparison.Ordinal))))
            throw new InvalidOperationException("Not all five authored Blender actions reached Unity: "+string.Join(", ",available.Select(c=>c.name)));
        var materialFile=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"Source Materials.json");
        var materials=JsonUtility.FromJson<Materials>(materialFile.text).materials;
        var correctionFile=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"Dress Corrections.json");
        var correctives=correctionFile==null?null:JsonUtility.FromJson<Corrections>(correctionFile.text);
        if(!AssetDatabase.IsValidFolder(Folder+"Materials"))AssetDatabase.CreateFolder(Folder.TrimEnd('/'),"Materials");
        var root=new GameObject("Hasshaku-sama");
        try
        {
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source);
            model.transform.SetParent(root.transform,false);
            model.name="Hasshaku-sama Model";
            var animator=model.GetComponent<Animator>()??model.AddComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            var geometry=model.GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in geometry)
                renderer.sharedMaterials=renderer.sharedMaterials.Select(input=>ConvertMaterial(input,materials)).ToArray();
            var dress=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(item=>item.name=="Dress");
            if(dress!=null)
            {
                for(int i=0;i<dress.sharedMesh.blendShapeCount;i++)
                    if(dress.sharedMesh.GetBlendShapeName(i).EndsWith("Rig clearance - Stand"))dress.SetBlendShapeWeight(i,100);
            }
            var controller=AnimatorController.CreateAnimatorControllerAtPath(Folder+"Hasshaku Motion.controller");
            var machine=controller.layers[0].stateMachine;
            foreach(var action in Actions)
            {
                var raw=available.Single(c=>c.name.EndsWith(action,StringComparison.Ordinal));
                var state=machine.AddState(action);
                state.motion=MakeClip(raw,action,correctives,dress,model.transform);
                if(action=="Idle")machine.defaultState=state;
            }
            animator.runtimeAnimatorController=controller;
            var body=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(renderer=>renderer.name=="Body");
            model.transform.localPosition=Vector3.down*BakedBounds(body).min.y;
            PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Hasshaku-sama imported as Generic with five actions and "+
                (dress!=null?dress.sharedMesh.blendShapeCount:0)+" dress corrective shapes.");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    [MenuItem("Horror Game/Presentation/Refresh Hasshaku-sama Prefab")]
    public static void RefreshPrefab()
    {
        var materialFile=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"Source Materials.json");
        var materials=JsonUtility.FromJson<Materials>(materialFile.text).materials;
        var importer=(ModelImporter)AssetImporter.GetAtPath(Fbx);
        foreach(var source in materials)
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(source.name));
            if(material!=null)importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),source.name),material);
        }
        importer.SaveAndReimport();
        var prefab=PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var model=prefab.GetComponentInChildren<Animator>(true).transform;
            foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials=renderer.sharedMaterials.Select(material=>ConvertMaterial(material,materials)).ToArray();
            var body=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(renderer=>renderer.name=="Body");
            model.localPosition+=Vector3.down*BakedBounds(body).min.y;
            PrefabUtility.SaveAsPrefabAsset(prefab,PrefabPath);
        }
        finally{PrefabUtility.UnloadPrefabContents(prefab);}
    }

    internal static Bounds BakedBounds(SkinnedMeshRenderer renderer)
    {
        var mesh=new Mesh();
        try
        {
            renderer.BakeMesh(mesh);
            var vertices=mesh.vertices;
            var rotation=renderer.transform.rotation;
            var origin=renderer.transform.position;
            var bounds=new Bounds(origin+rotation*vertices[0],Vector3.zero);
            foreach(var vertex in vertices)bounds.Encapsulate(origin+rotation*vertex);
            return bounds;
        }
        finally{UnityEngine.Object.DestroyImmediate(mesh);}
    }

    static AnimationClip MakeClip(AnimationClip source,string action,Corrections corrections,
        SkinnedMeshRenderer dress,Transform model)
    {
        var clip=UnityEngine.Object.Instantiate(source);
        clip.name=action;
        var transforms=model.GetComponentsInChildren<Transform>(true);
        foreach(var binding in AnimationUtility.GetCurveBindings(source))
        {
            if(binding.type!=typeof(Transform)||string.IsNullOrEmpty(binding.path)||model.Find(binding.path)!=null)continue;
            string last=binding.path.Split('/').Last();
            var match=transforms.FirstOrDefault(item=>item.name==last);
            if(match==null)continue;
            var fixedBinding=binding;
            fixedBinding.path=AnimationUtility.CalculateTransformPath(match,model);
            AnimationUtility.SetEditorCurve(clip,binding,null);
            AnimationUtility.SetEditorCurve(clip,fixedBinding,AnimationUtility.GetEditorCurve(source,binding));
        }
        if(action=="SlowWalk")MakeWalkInPlace(clip);
        var data=corrections?.clips.FirstOrDefault(item=>item.name==action);
        if(data==null||data.samples.Length==0||dress==null||dress.sharedMesh.blendShapeCount==0)
        {
            AssetDatabase.CreateAsset(clip,Folder+action+".anim");
            return clip;
        }
        var path=AnimationUtility.CalculateTransformPath(dress.transform,model);
        for(int index=0;index<corrections.names.Length;index++)
        {
            string name=corrections.names[index];
            var mesh=dress.sharedMesh;
            string shape=Enumerable.Range(0,mesh.blendShapeCount).Select(mesh.GetBlendShapeName)
                .FirstOrDefault(item=>item.EndsWith(name,StringComparison.Ordinal));
            if(shape==null)continue;
            int channel=index;
            var keys=data.times.Select((time,i)=>new Keyframe(time,data.samples[i].weights[channel]*100)).ToArray();
            var curve=new AnimationCurve(keys);
            for(int i=0;i<curve.length;i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Linear);
            }
            AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(SkinnedMeshRenderer),"blendShape."+shape),curve);
        }
        AssetDatabase.CreateAsset(clip,Folder+action+".anim");
        return clip;
    }

    internal static void MakeWalkInPlace(AnimationClip clip)
    {
        // The FBX rig is rotated 90 degrees. This local Y channel advances the
        // model along the floor, then jumps back when SlowWalk loops.
        var travel=EditorCurveBinding.FloatCurve("Hasshaku_Rig/Root",typeof(Transform),"m_LocalPosition.y");
        var curve=AnimationUtility.GetEditorCurve(clip,travel);
        if(curve==null)return;
        AnimationUtility.SetEditorCurve(clip,travel,AnimationCurve.Constant(0,clip.length,curve.Evaluate(0)));
    }

    static Material ConvertMaterial(Material original,MaterialSource[] sources)
    {
        if(original==null)return null;
        var source=sources.FirstOrDefault(mat=>mat.name==original.name);
        var file=MaterialPath(original.name);
        var existing=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(existing!=null)return existing;
        var unity=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        bool texture=source!=null&&!string.IsNullOrEmpty(source.image);
        var tint=source?.color;
        unity.SetColor("_BaseColor",texture?Color.white:tint!=null?new Color(tint[0],tint[1],tint[2],tint[3]).gamma:
            original.HasProperty("_Color")?original.color:Color.white);
        if(texture)unity.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+source.image));
        if(original.name.Contains("ivory"))unity.SetTextureScale("_BaseMap",Vector2.one*16);
        unity.SetFloat("_Smoothness",1-(source?.roughness??.65f));
        if(source?.alpha==true)
        {
            unity.SetFloat("_AlphaClip",1);unity.SetFloat("_Cutoff",.32f);
            unity.EnableKeyword("_ALPHATEST_ON");
            unity.renderQueue=(int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        if(original.name.Contains("ivory")||original.name.Contains("eyelash"))unity.SetFloat("_Cull",0);
        if(original.name.Contains("ivory")||original.name.Contains("Woven pale"))
        {
            string normalPath=Folder+"Fabric077_2K-JPG_NormalGL.jpg";
            var importer=AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if(importer!=null&&importer.textureType!=TextureImporterType.NormalMap)
            {
                importer.textureType=TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if(normal!=null)
            {
                unity.SetTexture("_BumpMap",normal);
                unity.SetFloat("_BumpScale",.42f);
                unity.EnableKeyword("_NORMALMAP");
            }
        }
        AssetDatabase.CreateAsset(unity,file);
        return unity;
    }
    static string MaterialPath(string name)=>Folder+"Materials/"+
        string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c))+".mat";
}
