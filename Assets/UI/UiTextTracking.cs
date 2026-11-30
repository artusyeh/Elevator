using UnityEngine;
using UnityEngine.UI;

// Legacy UGUI headings only. Skip wrapping so text measurement, caret positions and body copy stay intact.
[RequireComponent(typeof(Text))]
public sealed class UiTextTracking : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if(!IsActive()||mesh.currentVertCount<8)return;
        var text=(Text)graphic;
        if(text.cachedTextGenerator.lineCount!=1)return;
        int glyphs=mesh.currentVertCount/4;
        if(mesh.currentVertCount%4!=0||mesh.currentIndexCount!=glyphs*6)return;
        float spacing=text.fontSize*.016f;
        float extra=(glyphs-1)*spacing;
        if(text.preferredWidth+extra>text.rectTransform.rect.width)return;
        float anchor=text.alignment switch
        {
            TextAnchor.UpperCenter or TextAnchor.MiddleCenter or TextAnchor.LowerCenter => .5f,
            TextAnchor.UpperRight or TextAnchor.MiddleRight or TextAnchor.LowerRight => 1,
            _ => 0
        };
        var vert=new UIVertex();
        for(int i=0;i<mesh.currentVertCount;i++)
        {
            mesh.PopulateUIVertex(ref vert,i);
            vert.position.x += (i/4)*spacing-extra*anchor;
            mesh.SetUIVertex(vert,i);
        }
    }
}
