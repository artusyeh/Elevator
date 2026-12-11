using UnityEngine;
using UnityEngine.Rendering;

internal sealed class ProtectiveSalt : MonoBehaviour
{
    Mesh mesh;

    internal const string OfficeLineName="Security office protection line";
    // Management Door faces into the office; the opposite side opens onto the lobby.
    internal static Vector3 OutsideOffice(Transform door)
        =>door.position+door.right*.52f-door.forward*.46f;

    internal static GameObject Place(Transform parent,Vector3 centre,float length,Material material,int seed)
    {
        if(Physics.Raycast(centre+Vector3.up*.14f,Vector3.down,out var floor,.28f,~0,QueryTriggerInteraction.Ignore)&&floor.normal.y>.90f)
            centre.y=floor.point.y;
        var line=new GameObject("Scattered protective salt");
        line.transform.SetParent(parent,false);
        line.transform.position=centre;
        var salt=line.AddComponent<ProtectiveSalt>();
        var random=new System.Random(seed);
        float Range(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());
        int count=Mathf.CeilToInt(length*2700);
        var vertices=new Vector3[count*6];
        var faces=new int[count*24];
        for(int grain=0;grain<count;grain++)
        {
            float t=(grain+Range(0,1))/count;
            float drift=Mathf.Sin(t*16.5f)*.0045f+Mathf.Sin(t*4)*.003f;
            float across=Range(-1,1)*Range(.009f,.031f)+drift;
            float width=Range(.00065f,.00275f), height=width*Range(.48f,1.10f);
            float mound=.0024f*Mathf.Exp(-Mathf.Abs(across-drift)*180f)*Range(0,1);
            var point=new Vector3(across,.0004f+mound,(t-.5f)*length);
            float turn=Range(0,2*Mathf.PI);
            int v=grain*6, tri=grain*24;
            vertices[v]=point+new Vector3(width*.22f,height,0);
            vertices[v+5]=point;
            for(int i=0;i<4;i++)
            {
                float a=turn+i*Mathf.PI*.5f, span=width*Range(.70f,1.18f);
                vertices[v+i+1]=point+new Vector3(Mathf.Cos(a)*span,height*Range(.18f,.60f),Mathf.Sin(a)*span);
                int edge=v+i+1, next=v+(i+1)%4+1;
                faces[tri++]=v;faces[tri++]=next;faces[tri++]=edge;
                faces[tri++]=v+5;faces[tri++]=edge;faces[tri++]=next;
            }
        }
        salt.mesh=new Mesh{name="Salt crystals at floor level",vertices=vertices,triangles=faces};
        salt.mesh.RecalculateNormals();
        line.AddComponent<MeshFilter>().sharedMesh=salt.mesh;
        var renderer=line.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor",new Color(.041f,.038f,.033f));
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        return line;
    }

    internal static void Room201(Transform parent,Material material)
        =>Place(parent,new Vector3(-1.697f,2.900f,2.260f),.57f,material,201);

    void OnDestroy(){if(mesh!=null)Destroy(mesh);}
}
