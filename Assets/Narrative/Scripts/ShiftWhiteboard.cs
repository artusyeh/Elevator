using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class ShiftWhiteboard : MonoBehaviour, IInteractionTarget
{
    public const string ReadSignal = "handover.board.read";
    static readonly Vector2 BoardSize = new Vector2(1200, 780);
    static readonly int FaceColor = Shader.PropertyToID("_BaseColor");

    public Font handwriting;
    public Material boardFace;
    public Texture paperTexture;
    public PowerCircuit lightingCircuit;
    [Min(.2f)] public float interactionRange = 1.55f;

    MeshRenderer surface;
    Material originalFace;
    MaterialPropertyBlock originalProperties, lightingProperties;
    RectTransform writing;
    public ShiftBoardContent Content { get; private set; }
    public string InteractionPrompt => StoryDirector.Active?.Has(ReadSignal) == true ? "Read Whiteboard" : "Check Whiteboard";
    public float InteractionRange => interactionRange;

    void Awake()
    {
        if (surface != null) return;
        surface = GetComponent<MeshRenderer>();
        originalFace = surface.sharedMaterial;
        originalProperties = new MaterialPropertyBlock();
        lightingProperties = new MaterialPropertyBlock();
        surface.GetPropertyBlock(originalProperties);
    }

    void OnEnable() => BuildingPower.Changed += RefreshLighting;
    void OnDisable() => BuildingPower.Changed -= RefreshLighting;

    public bool CanInteract(InteractionScanner source) => isActiveAndEnabled && Content != null &&
        StoryDirector.Active != null && !StoryDirector.Active.Opening;

    public void Interact(InteractionScanner source)
    {
        if (CanInteract(source) && !StoryDirector.Active.Has(ReadSignal)) StoryDirector.Signal(ReadSignal);
    }

    public void Display(ShiftBoardContent content)
    {
        if (content == Content) return;
        if (surface == null) Awake();
        if (writing != null)
        {
            writing.gameObject.SetActive(false);
            Destroy(writing.gameObject);
            writing = null;
        }
        Content = content;
        surface.sharedMaterial = content != null ? boardFace : originalFace;
        if (content == null) surface.SetPropertyBlock(originalProperties);
        else RefreshLighting();
        if (content == null || handwriting == null) return;

        writing = new GameObject("Handwritten handover", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
        writing.SetParent(transform, false);
        writing.sizeDelta = BoardSize;
        writing.localPosition = new Vector3(0, 0, -.004f);
        writing.localScale = new Vector3(1 / BoardSize.x, 1 / BoardSize.y, .001f);
        writing.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        foreach (var entry in content.entries)
            if (entry != null && !string.IsNullOrWhiteSpace(entry.text)) Draw(entry);
    }

    void RefreshLighting()
    {
        if (Content == null || boardFace == null || !boardFace.HasProperty(FaceColor)) return;
        surface.GetPropertyBlock(lightingProperties);
        var color = boardFace.GetColor(FaceColor);
        if (!BuildingPower.IsPowered(lightingCircuit)) color *= .23f;
        color.a = 1;
        lightingProperties.SetColor(FaceColor, color);
        surface.SetPropertyBlock(lightingProperties);
    }

    void Draw(ShiftBoardContent.Entry entry)
    {
        var panel = Rectangle(entry.paper ? "Attached paper note" : "Marker writing", writing, entry.area);
        panel.localRotation = Quaternion.Euler(0, 0, entry.tilt);

        var margin = entry.paper ? new Vector2(20, 23) : Vector2.zero;
        if (entry.paper)
        {
            var shadow = Rectangle("Paper edge shadow", panel, new Rect(4, 6, entry.area.width, entry.area.height));
            Graphic(shadow, new Color(.15f, .14f, .11f, .30f));
            var sheet = Rectangle("Paper", panel, new Rect(Vector2.zero, entry.area.size)).gameObject.AddComponent<RawImage>();
            sheet.texture = paperTexture;
            sheet.color = new Color(.96f, .89f, .72f);
            sheet.raycastTarget = false;
            var tape = Rectangle("Masking tape", panel, new Rect(entry.area.width * .35f, -12, 85, 25));
            tape.localRotation = Quaternion.Euler(0, 0, 5);
            Graphic(tape, new Color(.74f, .65f, .46f, .78f));
        }

        var letters = Rectangle("Handwriting", panel, new Rect(margin, entry.area.size - margin * 2));
        var text = letters.gameObject.AddComponent<Text>();
        text.font = handwriting;
        text.fontSize = entry.letteringSize;
        text.text = entry.text;
        text.color = InkColor(entry.ink);
        text.alignment = TextAnchor.UpperLeft;
        text.lineSpacing = .93f;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false;
        text.raycastTarget = false;

        if (entry.crossedOut)
        {
            float width = Mathf.Min(text.preferredWidth + 8, letters.rect.width);
            var strike = Rectangle("Crossed-out marker stroke", letters, new Rect(-3, entry.letteringSize * .61f, width, 4));
            strike.localRotation = Quaternion.Euler(0, 0, 2);
            Graphic(strike, new Color(.45f, .10f, .085f, .80f));
        }
    }

    static Color InkColor(ShiftBoardContent.Ink ink) => ink switch
    {
        ShiftBoardContent.Ink.Blue => new Color(.095f, .19f, .29f),
        ShiftBoardContent.Ink.Red => new Color(.44f, .14f, .11f),
        ShiftBoardContent.Ink.Erased => new Color(.18f, .24f, .23f, .11f),
        _ => new Color(.105f, .11f, .10f)
    };

    static RectTransform Rectangle(string name, RectTransform parent, Rect area)
    {
        var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        node.SetParent(parent, false);
        node.anchorMin = node.anchorMax = node.pivot = Vector2.up;
        node.anchoredPosition = new Vector2(area.x, -area.y);
        node.sizeDelta = area.size;
        return node;
    }

    static void Graphic(RectTransform node, Color color)
    {
        var image = node.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
