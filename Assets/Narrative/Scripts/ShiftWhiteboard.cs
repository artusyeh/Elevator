using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class ShiftWhiteboard : MonoBehaviour, IInteractionTarget
{
    public const string ReadSignal = "handover.board.read";
    static readonly Vector2 BoardSize = new Vector2(1200, 780);
    const float BoardInset = 28;
    const float LineSpacing = .93f;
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
    int displayedNight;
    bool displayedAlteration;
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

    public void Display(ShiftBoardContent content,int night=0,bool altered=false)
    {
        if (content == Content && night == displayedNight && altered == displayedAlteration) return;
        displayedNight=night;
        displayedAlteration=altered;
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
        var entries = content.entries.Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.text))
            .OrderBy(entry => entry.area.y).ToArray();
        var rules=NightRegulations.For(night);
        if(rules.Length>0)
        {
            var header=entries.TakeWhile(entry=>!IsNumberedRule(entry.text)).Take(night==2?2:1);
            entries=header.Concat(rules.SelectMany((rule,index)=>
            {
                string replacement=NightRegulations.BoardOverride(night,index,altered);
                var line=new ShiftBoardContent.Entry {text=$"{index+1}. {rule.text}",
                    area=new Rect(45,170+index*43,1100,60),letteringSize=34,
                    crossedOut=replacement!=null};
                if(NightRegulations.DifferentHand(night,index))DifferentHand(line);
                if(replacement==null)return new[]{line};
                var addition=new ShiftBoardContent.Entry {text=$"{index+1}. {replacement}",
                    area=line.area,letteringSize=33};
                DifferentHand(addition);
                return new[]{line,addition};
            })).ToArray();
            string note=night switch{
                6=>"It has learned to knock three times.",
                7=>"There is only one security guard employed at this building.\nThere has only ever been one.",
                _=>null};
            if(note!=null)entries=entries.Append(new ShiftBoardContent.Entry{
                text=note,area=new Rect(53,778,1090,45),letteringSize=30,ink=ShiftBoardContent.Ink.Red
            }).ToArray();
        }
        var areas = new Rect[entries.Length];
        var sizes = new int[entries.Length];
        var generator = new TextGenerator();
        for (float scale = 1; ; scale = Mathf.Max(0, scale - .04f))
        {
            float y = BoardInset;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                float x = Mathf.Clamp(entry.area.x, BoardInset + 12, BoardSize.x - BoardInset - 100);
                float width = Mathf.Clamp(entry.area.width, 90, BoardSize.x - x - BoardInset - 12);
                int size = Mathf.Max(1, Mathf.RoundToInt(entry.letteringSize * scale));
                var settings = new TextGenerationSettings
                {
                    font = handwriting, fontSize = size, fontStyle=entry.letteringStyle, scaleFactor = 1, lineSpacing = LineSpacing,
                    color = Color.white, textAnchor = TextAnchor.UpperLeft,
                    horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow,
                    generationExtents = new Vector2(width - (entry.paper ? 40 : 0), 0)
                };
                float tiltRoom = Mathf.Abs(Mathf.Sin(entry.tilt * Mathf.Deg2Rad)) * width;
                float height = Mathf.Ceil(generator.GetPreferredHeight(entry.text, settings)) + 8;
                if (entry.paper) height += 46;
                float gap = entry.paper ? 22 : 9;
                areas[i] = new Rect(x, y + tiltRoom + (entry.paper ? 16 : 0), width, height);
                sizes[i] = size;
                y = areas[i].yMax + tiltRoom + gap;
            }
            if (y <= BoardSize.y - BoardInset || scale == 0) break;
        }
        for (int i = 0; i < entries.Length; i++) Draw(entries[i], areas[i], sizes[i]);
    }

    static bool IsNumberedRule(string text)=>text.Length>1&&char.IsDigit(text[0])&&(text[1]=='.'||char.IsDigit(text[1]));

    static void DifferentHand(ShiftBoardContent.Entry entry)
    {
        entry.ink=ShiftBoardContent.Ink.Red;
        entry.letteringStyle=FontStyle.BoldAndItalic;
        entry.tilt=-.8f;
        entry.area.x+=9;
        entry.area.width-=9;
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

    void Draw(ShiftBoardContent.Entry entry, Rect area, int letteringSize)
    {
        var panel = Rectangle(entry.paper ? "Attached paper note" : "Marker writing", writing, area);
        panel.localRotation = Quaternion.Euler(0, 0, entry.tilt);

        var margin = entry.paper ? new Vector2(20, 23) : Vector2.zero;
        if (entry.paper)
        {
            var shadow = Rectangle("Paper edge shadow", panel, new Rect(4, 6, area.width, area.height));
            Graphic(shadow, new Color(.15f, .14f, .11f, .30f));
            var sheet = Rectangle("Paper", panel, new Rect(Vector2.zero, area.size)).gameObject.AddComponent<RawImage>();
            sheet.texture = paperTexture;
            sheet.color = new Color(.96f, .89f, .72f);
            sheet.raycastTarget = false;
            var tape = Rectangle("Masking tape", panel, new Rect(area.width * .35f, -12, 85, 25));
            tape.localRotation = Quaternion.Euler(0, 0, 5);
            Graphic(tape, new Color(.74f, .65f, .46f, .78f));
        }

        var letters = Rectangle("Handwriting", panel, new Rect(margin, area.size - margin * 2));
        var text = letters.gameObject.AddComponent<Text>();
        text.font = handwriting;
        text.fontSize = letteringSize;
        text.fontStyle=entry.letteringStyle;
        text.text = entry.text;
        text.color = InkColor(entry.ink);
        text.alignment = TextAnchor.UpperLeft;
        text.lineSpacing = LineSpacing;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.supportRichText = false;
        text.raycastTarget = false;

        if (entry.crossedOut)
        {
            float width = Mathf.Min(text.preferredWidth + 8, letters.rect.width);
            var strike = Rectangle("Crossed-out marker stroke", letters, new Rect(0, letteringSize * .61f, width, 4));
            strike.localRotation = Quaternion.Euler(0, 0, .5f);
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
