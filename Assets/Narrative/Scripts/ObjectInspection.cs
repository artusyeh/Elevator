using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;

public sealed class ObjectInspection : MonoBehaviour
{
    public const string PreviewLayer = "Inspection Preview";
    GameObject overlay, stage;
    RawImage preview;
    TextMeshProUGUI heading, description;
    ScrollRect scroll;
    Transform pivot;
    Camera previewCamera;
    RenderTexture target;
    Texture2D shading;
    Quaternion rotation;
    float framing;
    Canvas canvas;
    readonly List<Renderer> hiddenSource = new List<Renderer>();
    readonly List<Mesh> bakedMeshes = new List<Mesh>();

    public bool IsOpen => overlay != null && overlay.activeSelf;
    public bool ReadToEnd => scroll.content.rect.height <= scroll.viewport.rect.height + 1 ||
        scroll.verticalNormalizedPosition <= .03f;

    public void Initialize(Canvas host)
    {
        canvas = host;
        var root = Rect("Object Inspection", host.transform, Vector2.zero, Vector2.one);
        overlay = root.gameObject;

        var shade = Rect("World Shade", root, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
        shading = new Texture2D(64, 1, TextureFormat.RGBA32, false);
        shading.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < shading.width; i++)
        {
            float amount = Mathf.SmoothStep(.22f, .68f, Mathf.InverseLerp(.28f, .88f, i / 63f));
            shading.SetPixel(i, 0, new Color(.025f, .031f, .035f, amount));
        }
        shading.Apply(false, true);
        shade.texture = shading;

        var left = Rect("3D Object Preview", root, new Vector2(.05f, .14f), new Vector2(.51f, .89f));
        preview = left.gameObject.AddComponent<RawImage>();
        var drag = left.gameObject.AddComponent<InspectionDragSurface>();
        drag.Inspection = this;

        heading = Label("Object Title", root, new Vector2(.555f, .72f), new Vector2(.925f, .87f),
            32, TextAlignmentOptions.BottomLeft, UiTextRole.Heading);
        var rule = Rect("Title Rule", root, new Vector2(.555f, .69f), new Vector2(.61f, .69f));
        rule.sizeDelta = new Vector2(0, 2);
        var accent = rule.gameObject.AddComponent<Image>();
        accent.color = new Color(.82f, .81f, .75f, .4f);
        accent.raycastTarget = false;

        var textArea = Rect("Description Scroll", root, new Vector2(.555f, .17f), new Vector2(.925f, .66f));
        scroll = textArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32;
        var viewport = Rect("Viewport", textArea, Vector2.zero, Vector2.one);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        description = Label("Description", viewport, new Vector2(0, 1), Vector2.one,
            27, TextAlignmentOptions.TopLeft, UiTextRole.Body);
        description.font=GameTypography.Current.inspectionSdf;
        description.characterSpacing=7;
        description.rectTransform.pivot = new Vector2(.5f, 1);
        description.lineSpacing = 9;
        scroll.viewport = viewport;
        scroll.content = description.rectTransform;

        var hints = Rect("Inspection Controls", root, new Vector2(.05f, .04f), new Vector2(.95f, .11f));
        var row=hints.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing=30;
        row.childAlignment=TextAnchor.MiddleCenter;
        row.childControlHeight=true;
        row.childControlWidth=true;
        row.childForceExpandHeight=false;
        row.childForceExpandWidth=false;
        InputHint.Add(hints,"Rotate",InputHint.Load("Mouse_Left_Key_Dark"));
        InputHint.Add(hints,"Back",InputHint.Load("Esc_Key_Dark"));
        overlay.SetActive(false);
    }

    public bool Open(NarrativeDocument document, Transform source)
    {
        int layer = LayerMask.NameToLayer(PreviewLayer);
        if (source == null || layer < 0) return false;
        if (!string.IsNullOrEmpty(document.previewPart))
        {
            Transform part = source.Find(document.previewPart);
            if (part != null) source = part;
        }

        Hide();
        // The preview is visual-only. This distance keeps it outside all gameplay cameras and probes.
        stage = new GameObject("Inspection Studio");
        stage.transform.SetParent(transform, true);
        pivot = Node("Turntable", stage.transform, layer);
        Transform model = CopyMeshes(source, pivot, layer, document, true);
        var renderers = model.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0)
        {
            Hide();
            return false;
        }

        // Measure at the origin, then normalize to the same studio size for a card or a coat.
        // Individual mesh corners give a tighter all-angle radius than the combined box corners.
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        float radius = 0;
        foreach (var renderer in renderers)
        {
            var b = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
            for(int i=0;i<8;i++)
            {
                var sign=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                var corner=renderer.transform.TransformPoint(b.center+Vector3.Scale(b.extents,sign));
                radius=Mathf.Max(radius,Vector3.Distance(bounds.center,corner));
            }
        }
        radius=Mathf.Max(.0001f,radius);
        model.localPosition=-bounds.center/radius;
        model.localScale/=radius;
        stage.transform.position=new Vector3(0,-5000,0);
        framing = Mathf.Clamp(document.previewFraming, .7f, 1.2f);
        rotation = Quaternion.Euler(document.previewEuler);
        pivot.localRotation = rotation;

        CreateCamera(layer);
        float lightScale=document.previewLightScale>0?document.previewLightScale:1f;
        AddLight("Soft Key", layer, new Vector3(-1.6f, 2.2f, -2.4f), new Color(1, .92f, .82f), 42*lightScale);
        AddLight("Cool Fill", layer, new Vector3(1.9f, .65f, -1.5f), new Color(.76f, .86f, 1), 22*lightScale);
        AddLight("Rim", layer, new Vector3(.65f, 1.2f, 2), new Color(.83f, .9f, 1), 31*lightScale);
        heading.text = document.title;
        description.text = document.body;
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        LayoutText();
        ResizeTarget();
        // The player sees the item in the preview rather than two copies in the same view.
        foreach(var renderer in source.GetComponentsInChildren<Renderer>())
        {
            if(!renderer.enabled||renderer.forceRenderingOff)continue;
            renderer.forceRenderingOff=true;
            hiddenSource.Add(renderer);
        }
        return true;
    }

    Transform CopyMeshes(Transform source, Transform parent, int layer, NarrativeDocument document, bool root)
    {
        var copy = Node(source.name, parent, layer);
        copy.localPosition = root ? Vector3.zero : source.localPosition;
        copy.localRotation = root ? Quaternion.identity : source.localRotation;
        copy.localScale = root ? source.lossyScale : source.localScale;
        if (source.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null &&
            source.TryGetComponent(out MeshRenderer renderer) && renderer.enabled && !renderer.isPartOfStaticBatch)
        {
            AddMesh(copy, filter.sharedMesh, renderer.sharedMaterials, renderer);
            if (root && document.previewSheetBack)
            {
                // Existing paper props use a one-sided quad. Give the inspection copy a physical reverse.
                var back = Node("Reverse Side", copy, layer);
                back.localPosition = Vector3.forward * .001f;
                back.localRotation = Quaternion.Euler(0, 180, 0);
                var materials = document.previewBackMaterial != null
                    ? new[] { document.previewBackMaterial } : renderer.sharedMaterials;
                AddMesh(back, filter.sharedMesh, materials);
            }
        }
        if(source.TryGetComponent(out SkinnedMeshRenderer skin)&&skin.enabled&&skin.sharedMesh!=null)
        {
            var mesh=new Mesh {name=skin.sharedMesh.name+" (inspection)"};
            skin.BakeMesh(mesh);
            bakedMeshes.Add(mesh);
            AddMesh(copy,mesh,skin.sharedMaterials,skin);
        }
        foreach (Transform child in source)
            if (child.gameObject.activeSelf) CopyMeshes(child, copy, layer, document, false);
        return copy;
    }

    static void AddMesh(Transform node, Mesh mesh, Material[] materials, Renderer source = null)
    {
        node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = node.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        if (source != null && source.HasPropertyBlock())
        {
            var properties = new MaterialPropertyBlock();
            source.GetPropertyBlock(properties);
            renderer.SetPropertyBlock(properties);
            for(int i=0;i<materials.Length;i++)
            {
                source.GetPropertyBlock(properties,i);
                if(!properties.isEmpty)renderer.SetPropertyBlock(properties,i);
            }
        }
    }

    void CreateCamera(int layer)
    {
        var rig = Node("Inspection Camera", stage.transform, layer);
        rig.localPosition = Vector3.back * 3.4f;
        previewCamera = rig.gameObject.AddComponent<Camera>();
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = Color.clear;
        previewCamera.orthographic = true;
        previewCamera.nearClipPlane = .1f;
        previewCamera.farClipPlane = 7;
        previewCamera.cullingMask = 1 << layer;
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = false;
        previewCamera.useOcclusionCulling = false;
        var data = previewCamera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.volumeLayerMask = 0;
    }

    void AddLight(string label, int layer, Vector3 offset, Color color, float intensity)
    {
        var node = Node(label, stage.transform, layer);
        node.localPosition = offset;
        var light = node.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = 8;
        light.intensity = intensity;
        light.cullingMask = 1 << layer;
        light.shadows = LightShadows.None;
    }

    public void Rotate(Vector2 pointerDelta)
    {
        if (!IsOpen || pivot == null) return;
        Vector2 delta = pointerDelta * (.55f / Mathf.Max(.4f, canvas.scaleFactor));
        rotation = Quaternion.AngleAxis(-delta.x, Vector3.up) *
            Quaternion.AngleAxis(delta.y, Vector3.right) * rotation;
    }

    void LateUpdate()
    {
        if (!IsOpen || pivot == null) return;
        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, rotation, 1 - Mathf.Exp(-25 * Time.unscaledDeltaTime));
        ResizeTarget();
    }

    void LayoutText()
    {
        var area = description.rectTransform;
        description.fontSize = 27;
        while (description.fontSize > 24 && PreferredDescriptionHeight() > scroll.viewport.rect.height)
            description.fontSize--;
        area.sizeDelta = new Vector2(0, Mathf.Max(scroll.viewport.rect.height, PreferredDescriptionHeight() + 2));
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1;
    }

    float PreferredDescriptionHeight() =>
        description.GetPreferredValues(description.text, scroll.viewport.rect.width, 0).y;

    void ResizeTarget()
    {
        Vector2 size = preview.rectTransform.rect.size * canvas.scaleFactor;
        if (size.x <= 1 || size.y <= 1) return;
        float factor = Mathf.Min(1, 1080 / Mathf.Max(size.x, size.y));
        int width = Mathf.Max(1, Mathf.RoundToInt(size.x * factor));
        int height = Mathf.Max(1, Mathf.RoundToInt(size.y * factor));
        if (target != null && target.width == width && target.height == height) return;
        ReleaseTarget();
        target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Inspection View" };
        preview.texture = target;
        previewCamera.targetTexture = target;
        previewCamera.aspect = (float)width / height;
        previewCamera.orthographicSize = 1.2f / (Mathf.Min(1, previewCamera.aspect) * framing);
        LayoutText();
    }

    public void Hide()
    {
        if (overlay != null) overlay.SetActive(false);
        foreach(var renderer in hiddenSource)
            if(renderer!=null)renderer.forceRenderingOff=false;
        hiddenSource.Clear();
        if (stage != null)
        {
            stage.SetActive(false);
            Destroy(stage);
            stage = null;
        }
        ReleaseTarget();
        foreach(var mesh in bakedMeshes)Destroy(mesh);
        bakedMeshes.Clear();
        previewCamera = null;
        pivot = null;
    }

    void ReleaseTarget()
    {
        if (target == null) return;
        if (previewCamera != null) previewCamera.targetTexture = null;
        if (preview != null) preview.texture = null;
        target.Release();
        Destroy(target);
        target = null;
    }

    void OnDestroy()
    {
        Hide();
        if (shading != null) Destroy(shading);
    }

    static Transform Node(string label, Transform parent, int layer)
    {
        var node = new GameObject(label) { layer = layer };
        node.transform.SetParent(parent, false);
        return node.transform;
    }

    static RectTransform Rect(string label, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    static TextMeshProUGUI Label(string label, Transform parent, Vector2 min, Vector2 max, int size,
        TextAlignmentOptions alignment, UiTextRole role)
    {
        var text = Rect(label, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        GameTypography.Current.Style(text,role);
        text.fontSize = size;
        text.alignment = alignment;
        text.richText = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
