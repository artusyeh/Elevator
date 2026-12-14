using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Text))]
public sealed class UnevenHandwriting : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;
        float fontSize = ((Text)graphic).fontSize;
        var first = new UIVertex();
        var opposite = new UIVertex();
        var vertex = new UIVertex();

        // Legacy Text emits four vertices per glyph. Keep the irregularities fixed when the board repaints.
        for (int index = 0; index + 3 < mesh.currentVertCount; index += 4)
        {
            mesh.PopulateUIVertex(ref first, index);
            mesh.PopulateUIVertex(ref opposite, index + 2);
            Vector3 center = (first.position + opposite.position) * .5f;
            int letter = index / 4 + 1;
            float slope = Mathf.Sin(letter * 2.39996f) * 8;
            float height = 1 + Mathf.Sin(letter * 4.23f) * .09f;
            float baseline = Mathf.Sin(letter * 3.87f) * fontSize * .085f;
            Quaternion rotation = Quaternion.Euler(0, 0, slope);
            Vector3 offset = Vector3.up * baseline;

            for (int corner = index; corner < index + 4; corner++)
            {
                mesh.PopulateUIVertex(ref vertex, corner);
                Vector3 position = vertex.position - center;
                position.y *= height;
                vertex.position = center + rotation * position + offset;
                mesh.SetUIVertex(vertex, corner);
            }
        }
    }
}
