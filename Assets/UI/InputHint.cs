using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class InputHint
{
    public static TextMeshProUGUI Add(Transform parent, string label, Sprite glyph, float size = 32)
    {
        var group = new GameObject(label + " Hint",typeof(RectTransform),typeof(HorizontalLayoutGroup));
        group.transform.SetParent(parent,false);
        var layout=group.GetComponent<HorizontalLayoutGroup>();
        layout.childAlignment=TextAnchor.MiddleCenter;
        layout.spacing=9;
        layout.childControlHeight=true;
        layout.childControlWidth=true;
        layout.childForceExpandHeight=false;
        layout.childForceExpandWidth=false;

        var image = new GameObject("Input Glyph",typeof(RectTransform),typeof(LayoutElement),typeof(Image));
        image.transform.SetParent(group.transform,false);
        var layoutSize=image.GetComponent<LayoutElement>();
        layoutSize.preferredWidth=size;
        layoutSize.preferredHeight=size;
        var graphic=image.GetComponent<Image>();
        graphic.sprite=glyph;
        graphic.preserveAspect=true;
        graphic.color=new Color(.92f,.92f,.89f,.94f);
        graphic.raycastTarget=false;
        return Label("Action Label",group.transform,label,20,UiTextRole.Secondary);
    }

    public static Sprite Load(string name) => Resources.Load<Sprite>("Input Hints/"+name);

    static TextMeshProUGUI Label(string name,Transform parent,string value,int size,UiTextRole role)
    {
        var item=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));
        item.transform.SetParent(parent,false);
        var text=item.GetComponent<TextMeshProUGUI>();
        GameTypography.Current.Style(text,role);
        text.text=value;
        text.fontSize=size;
        text.alignment=TextAlignmentOptions.Center;
        text.textWrappingMode=TextWrappingModes.NoWrap;
        text.raycastTarget=false;
        return text;
    }
}
