using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class DeskPageInk : MonoBehaviour
{
    public Renderer[] paper;
    public TextMesh[] lettering;
    public Renderer[] printedRules;
    public Texture paperTexture;
    public Vector2 pageArea=new Vector2(.262f,.205f);

    const int CaptureLayer=31;
    static int captures;
    Camera inkCamera;
    GameObject studio;
    Material background;
    RenderTexture ink;
    readonly List<(TextMesh original,TextMesh copy)> rows=new();
    bool dirty=true;

    void Start()
    {
        if(paper==null||paper.Length==0||lettering==null||lettering.Length==0)return;
        var shader=Shader.Find("Universal Render Pipeline/Unlit");
        if(shader==null)return;
        studio=new GameObject("Offscreen desk page");
        studio.transform.position=new Vector3(30f*captures++,-900,0);
        studio.transform.rotation=Quaternion.identity;
        var cameraObject=new GameObject("Paper camera");
        cameraObject.transform.SetParent(studio.transform,false);
        cameraObject.transform.localPosition=Vector3.up*.30f;
        cameraObject.transform.localRotation=Quaternion.Euler(90,0,0);
        inkCamera=cameraObject.AddComponent<Camera>();
        inkCamera.enabled=false;inkCamera.orthographic=true;inkCamera.orthographicSize=pageArea.y*.5f;
        inkCamera.aspect=pageArea.x/pageArea.y;
        inkCamera.nearClipPlane=.015f;inkCamera.farClipPlane=.8f;
        inkCamera.cullingMask=1<<CaptureLayer;inkCamera.clearFlags=CameraClearFlags.SolidColor;
        inkCamera.backgroundColor=Color.white;inkCamera.allowHDR=false;inkCamera.allowMSAA=false;
        ink=new RenderTexture(1024,Mathf.RoundToInt(1024*pageArea.y/pageArea.x),16,RenderTextureFormat.ARGB32)
        {
            name="Visitor register ink", filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
            useMipMap=true,autoGenerateMips=false
        };
        inkCamera.targetTexture=ink;
        background=new Material(shader);
        background.SetTexture("_BaseMap",paperTexture);
        var backing=GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(backing.GetComponent<Collider>());
        backing.name="Paper stock";backing.layer=CaptureLayer;backing.transform.SetParent(studio.transform,false);
        backing.transform.localPosition=Vector3.down*.008f;
        backing.transform.localRotation=Quaternion.Euler(90,0,0);
        backing.transform.localScale=new Vector3(pageArea.x,pageArea.y,1);
        backing.GetComponent<Renderer>().sharedMaterial=background;

        foreach(var source in lettering)
        {
            var copy=Instantiate(source,studio.transform);
            SetCapturePose(copy.transform,source.transform);
            copy.gameObject.layer=CaptureLayer;
            copy.GetComponent<Renderer>().enabled=true;
            source.GetComponent<Renderer>().enabled=false;
            rows.Add((source,copy));
        }
        foreach(var rule in printedRules)
        {
            var copy=new GameObject(rule.name,typeof(MeshRenderer),typeof(MeshFilter));
            copy.layer=CaptureLayer;copy.transform.SetParent(studio.transform,false);
            SetCapturePose(copy.transform,rule.transform);
            copy.GetComponent<MeshFilter>().sharedMesh=rule.GetComponent<MeshFilter>().sharedMesh;
            copy.GetComponent<MeshRenderer>().sharedMaterial=rule.sharedMaterial;
            rule.enabled=false;
        }
        var block=new MaterialPropertyBlock();
        foreach(var leaf in paper)
        {
            var corner=transform.InverseTransformPoint(leaf.transform.TransformPoint(new Vector3(-.5f,-.5f,0)));
            var end=transform.InverseTransformPoint(leaf.transform.TransformPoint(new Vector3(.5f,.5f,0)));
            leaf.GetPropertyBlock(block);
            block.SetTexture("_BaseMap",ink);
            block.SetVector("_BaseMap_ST",new Vector4((end.x-corner.x)/pageArea.x,(end.z-corner.z)/pageArea.y,
                .5f+corner.x/pageArea.x,.5f+corner.z/pageArea.y));
            leaf.SetPropertyBlock(block);
        }
    }

    void SetCapturePose(Transform copy,Transform source)
    {
        copy.localPosition=transform.InverseTransformPoint(source.position);
        copy.localRotation=Quaternion.Inverse(transform.rotation)*source.rotation;
        copy.localScale=source.lossyScale;
    }

    void LateUpdate()
    {
        if(inkCamera==null)return;
        foreach(var row in rows)
        {
            if(row.copy.text==row.original.text)continue;
            row.copy.text=row.original.text;
            dirty=true;
        }
        if(!dirty)return;
        dirty=false;
        RenderPipeline.SubmitRenderRequest(inkCamera,new RenderPipeline.StandardRequest{destination=ink});
        if(ink.IsCreated())ink.GenerateMips();
    }

    void OnDestroy()
    {
        if(studio!=null)Destroy(studio);
        if(ink!=null){ink.Release();Destroy(ink);}
        if(background!=null)Destroy(background);
    }
}
