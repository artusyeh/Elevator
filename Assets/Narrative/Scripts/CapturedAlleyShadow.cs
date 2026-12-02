using UnityEngine;

internal sealed class CapturedAlleyShadow : MonoBehaviour
{
    Mesh mesh;
    Material material;

    internal static CapturedAlleyShadow Place(Transform scene,Vector3 at,Vector3 direction)
    {
        var shader=Resources.Load<Shader>("Phone/Effects/Photo Shadow");
        if(shader==null)return null;
        var root=new GameObject("Elongated photographic shadow");
        root.SetActive(false);
        root.transform.SetParent(scene,false);
        root.transform.SetPositionAndRotation(at,Quaternion.LookRotation(direction));
        var shadow=root.AddComponent<CapturedAlleyShadow>();
        var subject=root.AddComponent<PhoneCameraSubject>();
        subject.appearance=PhoneCameraSubject.Appearance.PhotographOnly;
        shadow.mesh=new Mesh{name="Irregular shadow on pavement"};
        shadow.mesh.vertices=new[]{new Vector3(-.75f,0,-1.55f),new Vector3(-.75f,0,1.55f),new Vector3(.75f,0,1.55f),new Vector3(.75f,0,-1.55f)};
        shadow.mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
        shadow.mesh.triangles=new[]{0,1,2,0,2,3};
        shadow.mesh.RecalculateBounds();
        root.AddComponent<MeshFilter>().sharedMesh=shadow.mesh;
        shadow.material=new Material(shader);
        root.AddComponent<MeshRenderer>().sharedMaterial=shadow.material;
        root.SetActive(true);
        return shadow;
    }

    void OnDestroy()
    {
        if(mesh!=null)Destroy(mesh);
        if(material!=null)Destroy(material);
    }
}
