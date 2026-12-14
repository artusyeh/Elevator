using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class ShiftWhiteboard : MonoBehaviour, IInteractionTarget
{
    public const string ReadSignal = "handover.board.read";
    static readonly Vector2 BoardSize = new Vector2(1200, 780);
    const float BoardInset = 36;
    const float ColumnGutter = 46;
    const float HeaderTop = 62;
    const float LineSpacing = .93f;
    static readonly int FaceColor = Shader.PropertyToID("_BaseColor");

    public Font handwriting;
    public Font differentHandwriting;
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
        var rules = NightRegulations.For(night);
        int headerCount = 0;
        int rightColumn = -1;
        int footerIndex = -1;
        if (rules.Length > 0)
        {
            var header = entries.TakeWhile(entry => !IsNumberedRule(entry.text)).Take(night == 2 ? 2 : 1).ToArray();
            headerCount = header.Length;
            entries = header.Concat(rules.SelectMany((rule, index) =>
            {
                string replacement = NightRegulations.BoardOverride(night, index, altered);
                var line = new ShiftBoardContent.Entry
                {
                    text = $"{index + 1}. {rule.text}", area = new Rect(BoardInset, 0, 1128, 0),
                    letteringSize = 36, crossedOut = replacement != null
                };
                if (NightRegulations.DifferentHand(night, index)) DifferentHand(line);
                if (replacement == null) return new[] { line };
                var addition = new ShiftBoardContent.Entry
                {
                    text = $"{index + 1}. {replacement}", area = line.area, letteringSize = 36
                };
                DifferentHand(addition);
                return new[] { line, addition };
            })).ToArray();
            if (night == 6) rightColumn = headerCount + (rules.Length + 1) / 2;
            string note = night switch
            {
                6 => "It has learned to knock three times.",
                7 => "There is only one security guard employed at this building.\nThere has only ever been one.",
                _ => null
            };
            if (note != null)
            {
                footerIndex = entries.Length;
                entries = entries.Append(new ShiftBoardContent.Entry
                {
                    text = note, area = new Rect(BoardInset + 10, 0, 1100, 0), letteringSize = 32,
                    ink = ShiftBoardContent.Ink.Red, tilt = -.4f
                }).ToArray();
            }
        }

        var areas = new Rect[entries.Length];
        var sizes = new int[entries.Length];
        var generator = new TextGenerator();
        bool inlineHeading = headerCount > 0 && !entries[0].text.Contains('\n');
        float lineSpacing = rightColumn >= 0 ? .78f : LineSpacing;
        float ruleTop = HeaderTop;
        float footerTop = BoardSize.y - BoardInset;
        float writingWidth = BoardSize.x - BoardInset * 2;
        float columnWidth = (writingWidth - ColumnGutter) * .5f;
        for (float scale = 1; ; scale = Mathf.Max(0, scale - .04f))
        {
            float y = HeaderTop;
            float leftBottom = y;
            for (int i = 0; i < entries.Length; i++)
            {
                if (i == headerCount && headerCount > 0)
                {
                    y += 12;
                    ruleTop = y;
                }
                if (i == rightColumn)
                {
                    leftBottom = y;
                    y = ruleTop;
                }
                if (i == footerIndex)
                {
                    y = Mathf.Max(leftBottom, y) + 6;
                    footerTop = y;
                }
                var entry = entries[i];
                float x = Mathf.Clamp(entry.area.x, BoardInset, BoardSize.x - BoardInset - 100);
                float width = Mathf.Clamp(entry.area.width, 90, BoardSize.x - x - BoardInset);
                bool inColumns = rightColumn >= 0 && i >= headerCount && i < footerIndex;
                if (inColumns)
                {
                    width = columnWidth - (x - BoardInset);
                    if (i >= rightColumn) x += columnWidth + ColumnGutter;
                }
                bool onNameplateRow = inlineHeading && i == 0;
                if (onNameplateRow)
                {
                    x = 408;
                    width = BoardSize.x - x - BoardInset;
                }
                int maxSize = onNameplateRow ? 32 : entry.letteringSize;
                int size = Mathf.Max(1, Mathf.RoundToInt(maxSize * scale));
                var settings = new TextGenerationSettings
                {
                    font = FontFor(entry), fontSize = size, fontStyle = entry.letteringStyle, scaleFactor = 1, lineSpacing = lineSpacing,
                    color = Color.white, textAnchor = TextAnchor.UpperLeft,
                    horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow,
                    generationExtents = new Vector2(width - (entry.paper ? 40 : 0), 0)
                };
                float tiltRoom = Mathf.Abs(Mathf.Sin(entry.tilt * Mathf.Deg2Rad)) * width;
                float height = Mathf.Ceil(generator.GetPreferredHeight(entry.text, settings)) + (inColumns ? 2 : 4);
                if (entry.paper) height += 46;
                float gap = entry.paper ? 22 : entry.crossedOut ? 3 : inColumns ? 5 : 8;
                float top = onNameplateRow ? 18 : y + tiltRoom + (entry.paper ? 16 : 0);
                areas[i] = new Rect(x, top, width, height);
                sizes[i] = size;
                y = Mathf.Max(y, areas[i].yMax + tiltRoom + gap);
            }
            if (y <= BoardSize.y - BoardInset || scale == 0) break;
        }

        DrawBoardMarkings(headerCount, ruleTop, rightColumn, footerTop);
        for (int i = 0; i < entries.Length; i++) Draw(entries[i], areas[i], sizes[i], lineSpacing);
    }

    void DrawBoardMarkings(int headerCount, float ruleTop, int rightColumn, float footerTop)
    {
        var label = Rectangle("Printed building name", writing, new Rect(BoardInset, 24, 310, 28));
        var printed = label.gameObject.AddComponent<Text>();
        printed.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        printed.fontSize = 23;
        printed.fontStyle = FontStyle.Bold;
        printed.text = "AOBA APARTMENTS";
        printed.color = new Color(.21f, .27f, .25f);
        printed.raycastTarget = false;

        var ink = new Color(.21f, .28f, .25f, .45f);
        float width = BoardSize.x - BoardInset * 2;
        if (headerCount > 0)
            Graphic(Rectangle("Handover divider", writing, new Rect(BoardInset, ruleTop - 10, width, 2)), ink);
        if (rightColumn >= 0)
            Graphic(Rectangle("Column divider", writing, new Rect(BoardSize.x * .5f, ruleTop, 2, footerTop - ruleTop - 9)), ink);
    }

    static bool IsNumberedRule(string text)
    {
        int end = 0;
        while (end < text.Length && char.IsDigit(text[end])) end++;
        return end > 0 && end < text.Length && text[end] == '.';
    }

    bool UsesDifferentFont(ShiftBoardContent.Entry entry) => entry.differentHand && differentHandwriting != null;

    Font FontFor(ShiftBoardContent.Entry entry) => UsesDifferentFont(entry) ? differentHandwriting : handwriting;

    void DifferentHand(ShiftBoardContent.Entry entry)
    {
        entry.differentHand = true;
        entry.ink = ShiftBoardContent.Ink.Red;
        entry.letteringStyle = UsesDifferentFont(entry) ? FontStyle.Normal : FontStyle.BoldAndItalic;
        entry.tilt = -.55f;
        entry.area.x += 9;
        entry.area.width -= 9;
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

    void Draw(ShiftBoardContent.Entry entry, Rect area, int letteringSize, float lineSpacing)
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
        text.font = FontFor(entry);
        text.fontSize = letteringSize;
        text.fontStyle=entry.letteringStyle;
        text.text = entry.text;
        text.color = InkColor(entry.ink);
        text.alignment = TextAnchor.UpperLeft;
        text.lineSpacing = lineSpacing;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.supportRichText = false;
        text.raycastTarget = false;
        if (UsesDifferentFont(entry)) letters.gameObject.AddComponent<UnevenHandwriting>();

        if (entry.crossedOut)
        {
            var layout = text.cachedTextGenerator;
            layout.Populate(text.text, text.GetGenerationSettings(letters.rect.size));
            var lines = layout.lines;
            var characters = layout.characters;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                int end = i + 1 < lines.Count ? lines[i + 1].startCharIdx : characters.Count;
                float width = 0;
                for (int character = line.startCharIdx; character < end && character < characters.Count; character++)
                    width = Mathf.Max(width, characters[character].cursorPos.x + characters[character].charWidth);
                if (width <= 0) continue;
                var strike = Rectangle("Crossed-out marker stroke", letters,
                    new Rect(0, -line.topY + line.height * .43f, Mathf.Min(width + 5, letters.rect.width), 3));
                strike.localRotation = Quaternion.Euler(0, 0, .25f);
                Graphic(strike, new Color(.48f, .12f, .10f, .78f));
            }
        }
    }

    static Color InkColor(ShiftBoardContent.Ink ink) => ink switch
    {
        ShiftBoardContent.Ink.Blue => new Color(.075f, .15f, .19f),
        ShiftBoardContent.Ink.Red => new Color(.40f, .095f, .075f),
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
