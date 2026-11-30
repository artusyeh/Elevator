using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Scope only interface canvases. Physical signs and other scene lettering stay in their authored fonts.
[DisallowMultipleComponent]
public sealed class GameTypographyScope : MonoBehaviour
{
    readonly List<Text> legacy = new List<Text>();
    readonly List<TextMeshProUGUI> sdf = new List<TextMeshProUGUI>();
    float nextRefresh;

    void OnEnable() => Refresh();
    void OnTransformChildrenChanged() => Refresh();
    void LateUpdate()
    {
        if(Time.unscaledTime >= nextRefresh)Refresh();
    }

    void Refresh()
    {
        var style=GameTypography.Current;
        if(style==null)return;
        nextRefresh=Time.unscaledTime+1;
        GetComponentsInChildren(true,legacy);
        foreach(var text in legacy)style.ApplyLegacy(text);
        GetComponentsInChildren(true,sdf);
        foreach(var text in sdf)style.ApplyNew(text);
    }
}
