using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class EnvironmentalStorytelling : MonoBehaviour
{
    const string TexturePath="Environmental Story/";
    NarrativeDocument document;
    Material paper,overlay,paperBack;
    Mesh wrappedPaper;
    Transform poster,journal;
    StoryDirector story;

    internal static EnvironmentalStorytelling Install(StoryDirector director,Scene scene)
    {
        if(scene.name!="Alley"&&scene.name!="Apartment")return null;
        var root=new GameObject("Alley environmental details");
        SceneManager.MoveGameObjectToScene(root,scene);
        var details=root.AddComponent<EnvironmentalStorytelling>();
        details.story=director;
        if(scene.name=="Alley")details.MountPoster(scene);
        else details.BindJournal();
        return details;
    }

    void BindJournal()
    {
        if(story.state.night<2)return;
        var study=GameObject.Find("Room 503")?.transform.Find("Family Study Corner");
        journal=study?.Find("Child Exercise Notebook")??study?.Find("Worn Schoolbooks/Notebook");
        if(journal==null)return;
        var renderers=journal.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length==0)return;
        var book=renderers[0].bounds;
        foreach(var renderer in renderers)book.Encapsulate(renderer.bounds);
        var target=new GameObject("Read Yuri's notebook",typeof(BoxCollider));
        target.transform.SetParent(transform,false);
        target.transform.position=new Vector3(book.center.x,book.max.y+.025f,book.center.z);
        target.GetComponent<BoxCollider>().size=new Vector3(Mathf.Max(.15f,book.size.x),.08f,Mathf.Max(.12f,book.size.z));
        var interaction=target.AddComponent<NightTwoInteraction>();
        interaction.Prompt="Read Yuri's notebook";
        interaction.Available=()=>story.Working;
        document=ScriptableObject.CreateInstance<NarrativeDocument>();
        document.documentId="yuri.study-notebook";
        document.title="Yuri's study notebook";
        document.body="Monday\nLibrary before class. Return the borrowed reader. Check on Mum after dinner.";
        if(story.state.night>=3)
            document.body+="\n\nMom called again.\nI know it wasn't her.\nBut it sounded exactly like her.";
        interaction.Action=()=>story.Presentation.Inspect(document,journal);
    }

    void MountPoster(Scene scene)
    {
        var pole=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>())
            .Where(part=>part.name=="Concrete Pole"&&part.position.z>6&&part.position.z<25)
            .OrderBy(part=>Mathf.Abs(part.position.z-17)).FirstOrDefault();
        if(pole==null)return;
        int night=story.state.night;
        string version=night switch {1=>"Original",2 or 3=>"Weathered",4=>"Rain",5 or 6=>"Reposted",_=>"Aki"};
        paper=Paper(version);
        if(paper==null)return;
        Vector3 toward=Vector3.ProjectOnPlane(new Vector3(0,pole.position.y,pole.position.z-2.0f)-pole.position,Vector3.up).normalized;
        if(toward.sqrMagnitude<.1f)toward=Vector3.back;
        Vector3 baseOfPole=pole.parent!=null?pole.parent.position:pole.position-Vector3.up*5.96f;
        if(Physics.Raycast(baseOfPole+toward*.22f+Vector3.up*.53f,Vector3.down,out var curb,1.17f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))baseOfPole.y=curb.point.y;
        Vector3 site=new(pole.position.x,baseOfPole.y+1.49f,pole.position.z);
        site+=toward*.115f;
        poster=Panel("Missing person notice",site,toward,paper).transform;
        var collider=poster.gameObject.AddComponent<BoxCollider>();
        collider.size=new Vector3(.96f,.96f,.06f);
        var read=poster.gameObject.AddComponent<NightTwoInteraction>();
        read.Prompt="Read the missing person notice";
        read.Action=()=>story.Presentation.Inspect(document,poster);
        document=ScriptableObject.CreateInstance<NarrativeDocument>();
        document.documentId="alley.missing.017";
        document.title="Missing person notice";
        document.previewSheetBack=true;
        document.previewLightScale=.29f;
        paperBack=new Material(paper);
        paperBack.SetTexture("_BaseMap",null);
        paperBack.SetColor("_BaseColor",new Color(.48f,.42f,.31f,1));
        document.previewBackMaterial=paperBack;
        string person=night==7?"Aki":"Kenji Kuroda";
        string lastContact=night==7?"late on 19 November":"early on 12 November";
        document.body=$"AOBA NEIGHBOURHOOD ASSOCIATION\n\nMissing: {person}\nNight security guard, Aoba Apartments.\n\nLast heard from {lastContact}, 2017. Please contact the management office if you have any information.";
        if(night is 2 or 3)document.body+="\n\nThe corner has started to peel. Someone wrote his employee number underneath. 017.";
        if(night==4)document.body+="\n\nRain has blurred the photograph and washed away part of the contact number.";
        if(night==5)document.body+="\n\nThe paper is dry. The tape looks new.";
        if(night==6)
        {
            overlay=Paper("Photo");
            if(overlay!=null)
                Panel("Aki photograph visible to phone camera",site+toward*.002f,toward,overlay)
                    .AddComponent<PhoneCameraSubject>();
        }
    }

    GameObject Panel(string name,Vector3 site,Vector3 toward,Material material)
    {
        var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name=name;
        panel.transform.SetParent(transform,false);
        panel.transform.SetPositionAndRotation(site,Quaternion.LookRotation(-toward));
        panel.transform.localScale=new Vector3(.25f,.34f,1);
        if(wrappedPaper==null)wrappedPaper=WrapPaper();
        panel.GetComponent<MeshFilter>().sharedMesh=wrappedPaper;
        var collider=panel.GetComponent<Collider>();
        collider.enabled=false;
        panel.GetComponent<Renderer>().sharedMaterial=material;
        return panel;
    }

    static Mesh WrapPaper()
    {
        const int strips=12;
        var points=new Vector3[(strips+1)*2];
        var uv=new Vector2[points.Length];
        var triangles=new int[strips*6];
        for(int i=0;i<=strips;i++)
        {
            float t=i/(float)strips;
            float angle=Mathf.Lerp(-1.04f,1.04f,t);
            float x=.114f*Mathf.Sin(angle)/.25f,z=.114f*(1-Mathf.Cos(angle));
            points[i*2]=new Vector3(x,-.5f,z);
            points[i*2+1]=new Vector3(x,.5f,z);
            uv[i*2]=new Vector2(t,0);
            uv[i*2+1]=new Vector2(t,1);
            if(i==strips)continue;
            int a=i*2,k=i*6;
            triangles[k]=a;triangles[k+1]=a+1;triangles[k+2]=a+2;
            triangles[k+3]=a+2;triangles[k+4]=a+1;triangles[k+5]=a+3;
        }
        var mesh=new Mesh{name="Notice wrapped around the utility pole"};
        mesh.vertices=points;
        mesh.uv=uv;
        mesh.triangles=triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material Paper(string version)
    {
        var image=Resources.Load<Texture2D>(TexturePath+version);
        if(image==null)return null;
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name="Printed notice · "+version;
        material.SetTexture("_BaseMap",image);
        material.SetFloat("_Smoothness",.12f);
        material.SetFloat("_AlphaClip",1);
        material.SetFloat("_Cutoff",.45f);
        material.SetFloat("_Cull",(float)UnityEngine.Rendering.CullMode.Back);
        material.EnableKeyword("_ALPHATEST_ON");
        material.renderQueue=(int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        return material;
    }

#if UNITY_EDITOR
    internal void PreviewPoster()
        =>StartCoroutine(AimAfterOpening());

    internal void PreviewJournal()
    {
        if(journal==null)return;
        var point=journal.position+Vector3.up*.22f;
        var feet=journal.position+Vector3.right*.68f;
        if(Physics.Raycast(feet+Vector3.up*.30f,Vector3.down,out var floor,2.0f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            feet.y=floor.point.y+.045f;
        NightTwoScene.PreviewAim(feet,point);
    }

    internal void PreviewRoom601()
    {
        var home=FindFirstObjectByType<DeskNpcEncounter>()?.HomeOf("nakamura");
        if(home==null)return;
        Vector3 entry=home.transform.position;
        var mark=new Vector3(0,entry.y+.12f,entry.z);
        NightTwoScene.PreviewAim(mark,entry+Vector3.up*1.35f);
    }

    System.Collections.IEnumerator AimAfterOpening()
    {
        while(story.Opening||GameTransitions.Busy||InteractionScanner.Active==null)yield return null;
        if(poster==null)yield break;
        Vector3 near=poster.position-poster.forward*1.28f;
        if(Physics.Raycast(near,Vector3.down,out var ground,3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            near.y=ground.point.y+.045f;
        NightTwoScene.PreviewAim(near,poster.position);
    }
#endif

    void OnDestroy()
    {
        if(document!=null)Destroy(document);
        if(paper!=null)Destroy(paper);
        if(overlay!=null)Destroy(overlay);
        if(paperBack!=null)Destroy(paperBack);
        if(wrappedPaper!=null)Destroy(wrappedPaper);
    }
}
