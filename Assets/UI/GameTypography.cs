using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum UiTextRole { Body, Secondary, Label, Heading }

public sealed class GameTypography : ScriptableObject
{
    public const string ResourcePath = "Typography/Game Typography";
    public Font regular, light, medium, semiBold;
    public TMP_FontAsset regularSdf, lightSdf, mediumSdf, semiBoldSdf;
    public TMP_FontAsset inspectionSdf;
    public Color primary = new Color(.87f, .86f, .82f);
    public Color muted = new Color(.67f, .67f, .63f);

    static GameTypography cached;
    public static GameTypography Current => cached != null
        ? cached : cached = Resources.Load<GameTypography>(ResourcePath);

    public Font Legacy(UiTextRole role) => role switch {
        UiTextRole.Heading => medium, UiTextRole.Label => regular, UiTextRole.Secondary => light, _ => regular
    };
    public TMP_FontAsset Sdf(UiTextRole role) => role switch {
        UiTextRole.Heading => mediumSdf, UiTextRole.Label => regularSdf, UiTextRole.Secondary => lightSdf, _ => regularSdf
    };

    public void Style(TMP_Text text, UiTextRole role)
    {
        text.font = Sdf(role);
        text.fontStyle = FontStyles.Normal;
        text.color = role == UiTextRole.Secondary ? muted : primary;
        text.characterSpacing = role == UiTextRole.Heading ? 4 : 3;
    }

    public bool Contains(Font font) => font != null && (font == regular || font == light || font == medium || font == semiBold);
    public bool Contains(TMP_FontAsset font) => font != null && (font == regularSdf || font == lightSdf ||
        font == mediumSdf || font == semiBoldSdf || font == inspectionSdf);

    public void ApplyLegacy(Text text)
    {
        if(Contains(text.font))return;
        var role = Role(text.name, text.fontStyle is FontStyle.Bold or FontStyle.BoldAndItalic, text.fontSize);
        text.font = Legacy(role);
        text.fontStyle = text.fontStyle is FontStyle.Italic or FontStyle.BoldAndItalic ? FontStyle.Italic : FontStyle.Normal;
        text.color = Palette(text.color, role);
        if(role==UiTextRole.Heading)
        {
            bool phoneHomeClock=text.name=="Clock"&&text.transform.parent!=null&&text.transform.parent.name=="Home Screen";
            if(!phoneHomeClock)text.fontSize=Mathf.Min(text.fontSize,text.name=="App Title"?34:44);
            if(text.GetComponent<UiTextTracking>()==null)text.gameObject.AddComponent<UiTextTracking>();
        }
    }

    public void ApplyNew(TMP_Text text)
    {
        if(Contains(text.font))return;
        var role = Role(text.name, (text.fontStyle & FontStyles.Bold) != 0, text.fontSize);
        var color = Palette(text.color, role);
        text.font = Sdf(role);
        text.fontStyle &= ~FontStyles.Bold;
        text.color = color;
        text.characterSpacing=role==UiTextRole.Heading?4:3;
    }

    Color Palette(Color color, UiTextRole role)
    {
        float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        float min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        if(max-min>.16f || max<.3f)return color; // Reserve semantic color and dark text on light controls.
        Color target = role == UiTextRole.Secondary || max < .77f ? muted : primary;
        target.a=color.a;
        return target;
    }

    static UiTextRole Role(string value, bool emphasized, float size)
    {
        string name=value.ToLowerInvariant();
        if(name.Contains("title") || name=="chapter" || name=="night complete" ||
            name=="night" || name=="clock" || name=="objective")return UiTextRole.Heading;
        if(name.Contains("guidance") || name.Contains("placeholder") || name.Contains("preview") ||
            name.Contains("hint") || name=="time" || name.EndsWith(" time",StringComparison.Ordinal))
            return size>=21?UiTextRole.Secondary:UiTextRole.Body;
        if(emphasized || name=="interaction prompt" || name=="contact" || name=="status" ||
            name.Contains("warning") || name=="battery percentage")return UiTextRole.Label;
        return UiTextRole.Body;
    }
}
