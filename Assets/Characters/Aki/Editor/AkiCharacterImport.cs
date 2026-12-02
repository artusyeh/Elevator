using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class AkiCharacterImport
{
    const string Folder = "Assets/Characters/Aki";
    const string Source = Folder + "/Source";
    const string ModelPath = Source + "/Aki.fbx";
    const string PrefabPath = Folder + "/Resources/Aki/Aki Player Body.prefab";

    [Serializable] sealed class MaterialList { public Surface[] materials; }
    [Serializable] sealed class Surface
    {
        public string name, baseMap, normalMap;
        public float[] color;
        public float smoothness, metallic;
        public bool twoSided;
    }

    [MenuItem("The Elevator/Characters/Reimport Aki Player Body")]
    public static void Build()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (model == null || importer == null) throw new InvalidOperationException("Aki.fbx is missing.");
        var bones = model.GetComponentsInChildren<Transform>(true).Select(bone => bone.name).ToHashSet();
        var description = importer.humanDescription;
        description.human = HumanTrait.BoneName.Select(humanName => new HumanBone
        {
            humanName = humanName,
            boneName = SourceBone(humanName),
            limit = new HumanLimit { useDefaultValues = true }
        }).Where(bone => bones.Contains(bone.boneName)).ToArray();
        description.skeleton = model.GetComponentsInChildren<Transform>(true).Select(bone => new SkeletonBone
        {
            name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale
        }).ToArray();

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.humanDescription = description;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.optimizeGameObjects = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (var material in BuildMaterials())
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), material);
        importer.SaveAndReimport();

        model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        AssetDatabase.Refresh();
        var root = new GameObject("Aki Player Body");
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.SetParent(root.transform, false);
            var animator = instance.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
                throw new InvalidOperationException("Unity could not validate Aki's Humanoid Avatar.");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var toe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var eye = animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 front = toe != null ? toe.position - foot.position : Vector3.zero;
            if (front.z < 0) instance.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (!renderers.Any(renderer => renderer.name == "Aki_FirstPersonSkin") || renderers.Any(renderer => renderer.sharedMaterials.Any(material =>
                material == null || material.shader.name != "Universal Render Pipeline/Lit")))
                throw new InvalidOperationException("One or more Aki meshes or URP material assignments are missing.");
            foreach (var renderer in renderers)
            {
                var bounds = renderer.localBounds;
                bounds.Expand(1.5f);
                renderer.localBounds = bounds;
                bool firstPerson = renderer.name == "Aki_FirstPersonSkin" || renderer.name == "Aki_FirstPersonTorso";
                renderer.shadowCastingMode = firstPerson ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.forceRenderingOff = firstPerson;
                renderer.skinnedMotionVectors = false;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
            if (!success) throw new IOException("Could not save Aki's player prefab.");
            Debug.Log($"[Aki] Humanoid valid. {description.human.Length} mapped bones, {renderers.Length} mesh groups. Head Y {eye.position.y:F3}. Feet face {front:F3} before alignment.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
    }

    static IEnumerable<Material> BuildMaterials()
    {
        string directory = Folder + "/Materials";
        Directory.CreateDirectory(directory);
        AssetDatabase.Refresh();
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("The URP Lit shader could not be found.");
        var recipe = JsonUtility.FromJson<MaterialList>(File.ReadAllText(Source + "/AkiMaterials.json"));
        foreach (var entry in recipe.materials)
        {
            string path = directory + "/" + entry.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(entry.color[0], entry.color[1], entry.color[2]));
            material.SetFloat("_Smoothness", entry.smoothness);
            material.SetFloat("_Metallic", entry.metallic);
            bool fineHair = entry.name == "Aki_HairStrands" || entry.name == "Aki_BrowRoots" ||
                entry.name.StartsWith("Aki_Brows", StringComparison.Ordinal) || entry.name.StartsWith("Aki_Lashes", StringComparison.Ordinal);
            material.SetFloat("_SpecularHighlights", fineHair ? 0 : 1);
            if (fineHair) material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            else material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_Cull", entry.twoSided ? (float)CullMode.Off : (float)CullMode.Back);
            material.doubleSidedGI = entry.twoSided;
            material.SetTexture("_BaseMap", Texture(entry.baseMap, false));
            var normal = Texture(entry.normalMap, true);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", .55f);
            if (normal != null) material.EnableKeyword("_NORMALMAP");
            else material.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
            yield return material;
        }
    }

    static Texture2D Texture(string name, bool normal)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string path = Source + "/Textures/" + name + ".png";
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            throw new FileNotFoundException("An Aki material texture is missing.", path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type || importer.maxTextureSize != 2048 || !importer.streamingMipmaps)
        {
            importer.textureType = type;
            importer.maxTextureSize = 2048;
            importer.streamingMipmaps = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static string SourceBone(string humanName)
    {
        string compact = humanName.Replace(" ", "");
        foreach (string side in new[] { "Left", "Right" })
        {
            if (!compact.StartsWith(side, StringComparison.Ordinal)) continue;
            string part = compact.Substring(side.Length);
            foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                if (!part.StartsWith(finger, StringComparison.Ordinal)) continue;
                string segment = part.Substring(finger.Length);
                return side + "Hand" + (finger == "Little" ? "Pinky" : finger) +
                    (segment == "Proximal" ? "1" : segment == "Intermediate" ? "2" : "3");
            }
            return side + (part switch
            {
                "UpperArm" => "Arm", "LowerArm" => "ForeArm", "UpperLeg" => "UpLeg",
                "LowerLeg" => "Leg", "Toes" => "ToeBase", _ => part
            });
        }
        return compact switch { "Chest" => "Spine1", "UpperChest" => "Spine2", _ => compact };
    }
}

// The first-person skin includes the chest visible inside the shirt collar.
// Build a collar-only copy for device views while the source mesh is readable.
internal sealed class AkiDeviceViewImport : AssetPostprocessor
{
    void OnPostprocessModel(GameObject root)
    {
        if (assetPath != "Assets/Characters/Aki/Source/Aki.fbx") return;
        var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .First(r => r.name == "Aki_FirstPersonSkin");
        var skinSlot = Array.FindIndex(skin.sharedMaterials, material => material.name == "Aki_Skin");
        var mesh = BuildTorso(skin, skinSlot);
        context.AddObjectToAsset(mesh.name, mesh);
        var obj = new GameObject(mesh.name);
        obj.transform.SetParent(skin.transform, false);
        var torso = obj.AddComponent<SkinnedMeshRenderer>();
        torso.sharedMesh = mesh;
        torso.bones = skin.bones;
        torso.rootBone = skin.rootBone;
        torso.sharedMaterial = skin.sharedMaterials[skinSlot];
        torso.localBounds = skin.localBounds;
        torso.shadowCastingMode = ShadowCastingMode.Off;
        torso.enabled = false;
    }

    static Mesh BuildTorso(SkinnedMeshRenderer skin, int skinSlot)
    {
        var source = skin.sharedMesh;
        var bones = skin.bones;
        var left = bones.First(b => b.name == "LeftArm");
        var right = bones.First(b => b.name == "RightArm");
        var arm = bones.Select(b => b.IsChildOf(left) || b.IsChildOf(right)).ToArray();
        var weights = source.boneWeights;
        using var data = MeshUtility.AcquireReadOnlyMeshData(source);
        var src = data[0];
        using var triangles = new Unity.Collections.NativeArray<int>(src.GetSubMesh(skinSlot).indexCount, Unity.Collections.Allocator.Temp);
        src.GetIndices(triangles, skinSlot);
        var indices = new List<int>();
        var original = new List<int>();
        var remap = new Dictionary<int, int>();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            if (arm[weights[triangles[i]].boneIndex0] || arm[weights[triangles[i + 1]].boneIndex0] ||
                arm[weights[triangles[i + 2]].boneIndex0]) continue;
            for (int j = i; j < i + 3; j++)
            {
                int vertex = triangles[j];
                if (!remap.TryGetValue(vertex, out int index))
                {
                    index = original.Count;
                    original.Add(vertex);
                    remap.Add(vertex, index);
                }
                indices.Add(index);
            }
        }
        using var points = new Unity.Collections.NativeArray<Vector3>(src.vertexCount, Unity.Collections.Allocator.Temp);
        using var normals = new Unity.Collections.NativeArray<Vector3>(src.vertexCount, Unity.Collections.Allocator.Temp);
        using var uv = new Unity.Collections.NativeArray<Vector2>(src.vertexCount, Unity.Collections.Allocator.Temp);
        src.GetVertices(points);
        src.GetNormals(normals);
        src.GetUVs(0, uv);
        var mesh = new Mesh
        {
            name = "Aki_FirstPersonTorso",
            vertices = original.Select(i => points[i]).ToArray(),
            normals = original.Select(i => normals[i]).ToArray(),
            uv = original.Select(i => uv[i]).ToArray(),
            boneWeights = original.Select(i => weights[i]).ToArray(),
            bindposes = source.bindposes
        };
        if (src.HasVertexAttribute(VertexAttribute.Tangent))
        {
            using var tangents = new Unity.Collections.NativeArray<Vector4>(src.vertexCount, Unity.Collections.Allocator.Temp);
            src.GetTangents(tangents);
            mesh.tangents = original.Select(i => tangents[i]).ToArray();
        }
        mesh.SetTriangles(indices, 0);
        return mesh;
    }
}
