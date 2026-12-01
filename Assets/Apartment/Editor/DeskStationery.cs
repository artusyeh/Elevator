using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    const string StationeryFolder="Assets/Apartment/Models/";

    static void RefineDutyNotebook(Transform notebook)
    {
        var cover=notebook.Find("Logbook Cover");
        cover.localPosition=new Vector3(0,.0045f,0);
        cover.GetComponent<MeshFilter>().sharedMesh=Rounded(new Vector3(.268f,.009f,.199f),.003f);
        cover.GetComponent<Renderer>().sharedMaterial=Plain("Black Linen Notebook Cover",new Color(.082f,.073f,.064f),.19f);
        var leaves=notebook.Cast<Transform>().Where(t=>t.name=="Page Block").OrderBy(t=>t.localPosition.x).ToArray();
        for(int i=0;i<leaves.Length;i++)
        {
            leaves[i].localPosition=new Vector3((i==0?-1:1)*.064f,.014f,0);
            leaves[i].GetComponent<MeshFilter>().sharedMesh=Rounded(new Vector3(.121f,.014f,.187f),.002f);
            leaves[i].GetComponent<Renderer>().sharedMaterial=M("Ledger Aged Leaf");
        }
        var print=notebook.Find("Maintenance Log");
        print.localPosition=new Vector3(0,.0218f,0);
        print.localScale=new Vector3(.246f,.182f,1);
        var fold=notebook.Find("Page Fold");
        fold.localPosition=new Vector3(0,.0214f,0);
        fold.GetComponent<MeshFilter>().sharedMesh=Rounded(new Vector3(.003f,.001f,.186f),.0002f);
        if(notebook.TryGetComponent<BoxCollider>(out var hit))
        {
            hit.center=new Vector3(0,.014f,0);
            hit.size=new Vector3(.270f,.034f,.201f);
        }
        if(notebook.Find("Wire binding")!=null)return;
        const string path=StationeryFolder+"Notebook Wire Ring.asset";
        var ring=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(ring==null)
        {
            var verts=new List<Vector3>();
            var tris=new List<int>();
            const int sections=22, tube=8;
            for(int i=0;i<sections;i++)
            for(int j=0;j<tube;j++)
            {
                float a=i*Mathf.PI*2/sections,b=j*Mathf.PI*2/tube;
                float radius=.0062f+.00068f*Mathf.Cos(b);
                verts.Add(new Vector3(radius*Mathf.Cos(a),radius*Mathf.Sin(a),.00068f*Mathf.Sin(b)));
                int next=(i+1)%sections*tube+j,corner=i*tube+j,edge=i*tube+(j+1)%tube,opposite=(i+1)%sections*tube+(j+1)%tube;
                tris.AddRange(new[]{corner,next,edge,edge,next,opposite});
            }
            ring=new Mesh{name="Notebook Wire Ring"};
            ring.SetVertices(verts);ring.SetTriangles(tris,0);ring.RecalculateNormals();ring.RecalculateBounds();
            AssetDatabase.CreateAsset(ring,path);
        }
        var wires=G("Wire binding",notebook);
        var nickel=Plain("Oxidized Notebook Wire",new Color(.23f,.25f,.24f),.42f,.7f);
        for(int i=0;i<10;i++)
        {
            var band=G("Wire loop",wires);
            band.localPosition=new Vector3(0,.023f,(i-4.5f)*.0178f);
            band.gameObject.AddComponent<MeshFilter>().sharedMesh=ring;
            band.gameObject.AddComponent<MeshRenderer>().sharedMaterial=nickel;
        }
    }

    static void PlaceClickPen(Transform pen,Vector3 position)
    {
        pen.SetPositionAndRotation(position,Quaternion.Euler(0,84,0));
        pen.localScale=Vector3.one;
        if(pen.TryGetComponent<MeshRenderer>(out var placeholder))
        {
            UnityEngine.Object.DestroyImmediate(placeholder);
            UnityEngine.Object.DestroyImmediate(pen.GetComponent<MeshFilter>());
        }
        if(pen.Find("Retractable ballpoint")!=null)return;
        Plain("Ballpoint Indigo Enamel",new Color(.051f,.103f,.186f),.38f,.07f);
        Plain("Ballpoint Polished Nickel",new Color(.49f,.50f,.48f),.57f,.83f);
        Plain("Ballpoint Rubber Grip",new Color(.045f,.061f,.081f),.27f);
        var parts=G("Retractable ballpoint",pen);
        PenPart(parts,"Enamel barrel","Ballpoint Indigo Enamel",new[]{(-.060f,.0042f),(-.056f,.0048f),(.027f,.0047f),(.035f,.0044f)});
        PenPart(parts,"Black grip","Ballpoint Rubber Grip",new[]{(.020f,.00445f),(.023f,.0049f),(.049f,.0048f),(.054f,.0043f)});
        PenPart(parts,"Nickel cone","Ballpoint Polished Nickel",new[]{(.052f,.00428f),(.055f,.00395f),(.067f,.0017f),(.071f,.00125f)});
        PenPart(parts,"Writing tip","Black Rubber",new[]{(.070f,.0011f),(.075f,.00065f),(.076f,.00042f)});
        PenPart(parts,"Click button","Ballpoint Polished Nickel",new[]{(-.071f,.0024f),(-.070f,.00315f),(-.060f,.0032f),(-.056f,.00342f)});
        var clip=G("Pocket clip",parts);
        Rod("Bent shoulder",clip,new Vector3(0,.0042f,-.057f),new Vector3(0,.0061f,-.052f),.001f,"Ballpoint Polished Nickel");
        Rod("Spring steel clip",clip,new Vector3(0,.0061f,-.052f),new Vector3(0,.0060f,-.024f),.00089f,"Ballpoint Polished Nickel");
        Rod("Tapered clip end",clip,new Vector3(0,.0060f,-.024f),new Vector3(0,.0048f,-.018f),.00068f,"Ballpoint Polished Nickel");
        foreach(float z in new[]{.027f,.030f,.033f,.036f,.039f,.042f,.045f})
            Rod("Grip collar",parts,new Vector3(0,0,z),new Vector3(0,0,z+.00052f),.00492f,"Ballpoint Rubber Grip");
    }

    static void PenPart(Transform parent,string name,string finish,(float z,float radius)[] outline)
    {
        string path=StationeryFolder+"Desk Pen "+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh==null)
        {
            const int edges=22;
            var points=new List<Vector3>();
            var triangles=new List<int>();
            for(int stage=0;stage<outline.Length;stage++)
            for(int i=0;i<edges;i++)
            {
                var section=outline[stage];
                float angle=Mathf.PI*2*i/edges;
                points.Add(new Vector3(Mathf.Cos(angle)*section.radius,Mathf.Sin(angle)*section.radius,section.z));
                if(stage==outline.Length-1)continue;
                int current=stage*edges+i,next=stage*edges+(i+1)%edges;
                triangles.AddRange(new[]{current,next,current+edges,next,next+edges,current+edges});
            }
            for(int i=1;i<edges-1;i++)
            {
                int last=points.Count-edges;
                triangles.AddRange(new[]{0,i+1,i,last,last+i,last+i+1});
            }
            mesh=new Mesh{name=name};
            mesh.SetVertices(points);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
        }
        var part=G(name,parent);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=M(finish);
    }
}
