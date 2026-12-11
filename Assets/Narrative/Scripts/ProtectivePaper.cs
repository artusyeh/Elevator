using UnityEngine;

internal sealed class ProtectivePaper : MonoBehaviour
{
    Mesh surface;
    Material ink;

    internal static Transform OfficeEntrance(Transform parent,Transform door)
        =>Mount(parent,door.position+door.right*.52f+Vector3.up*1.36f,true);

    internal static Transform BesideRoom201Note(Transform parent)
        =>Mount(parent,new Vector3(-1.94f,4.36f,3.04f),true);

    internal static Transform BesideRoom503Door(Transform parent,Vector3 sill)
        =>Mount(parent,sill+new Vector3(.14f,1.28f,.84f),true);

    internal static Transform Mount(Transform parent,Vector3 point,bool findWall=false)
    {
        var root=new GameObject("Paper ofuda");
        root.transform.SetParent(parent,false);
        if(findWall&&Physics.Raycast(point+Vector3.right*.55f,Vector3.left,out var hit,.90f,~0,QueryTriggerInteraction.Ignore)&&
            hit.normal.x>.85f)
            point=hit.point+Vector3.right*.002f;
        root.transform.position=point;
        var paper=root.AddComponent<ProtectivePaper>();
        paper.surface=new Mesh{name="Folded paper"};
        paper.surface.vertices=new[]{
            new Vector3(.001f,-.087f,-.054f),new Vector3(.006f,-.085f,.055f),
            new Vector3(.001f,.030f,-.056f),new Vector3(.001f,.031f,.056f),
            new Vector3(.001f,.085f,-.055f),new Vector3(.004f,.086f,.054f)
        };
        paper.surface.uv=new[]{new Vector2(.015f,0),new Vector2(.986f,0),new Vector2(.015f,.68f),
            new Vector2(.986f,.68f),new Vector2(.015f,.949f),new Vector2(.986f,.949f)};
        paper.surface.triangles=new[]{0,2,1,1,2,3,2,4,3,3,4,5};
        paper.surface.RecalculateNormals();
        paper.surface.RecalculateBounds();
        root.AddComponent<MeshFilter>().sharedMesh=paper.surface;
        var renderer=root.AddComponent<MeshRenderer>();
        paper.ink=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        paper.ink.SetTexture("_BaseMap",Resources.Load<Texture2D>("Narrative/Protective Ofuda"));
        paper.ink.SetColor("_BaseColor",new Color(.83f,.77f,.65f));
        paper.ink.SetFloat("_Smoothness",.15f);
        renderer.sharedMaterial=paper.ink;
        return root.transform;
    }

    void OnDestroy()
    {
        if(surface!=null)Destroy(surface);
        if(ink!=null)Destroy(ink);
    }
}
