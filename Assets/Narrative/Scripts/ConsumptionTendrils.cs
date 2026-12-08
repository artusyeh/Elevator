using System.Collections.Generic;
using UnityEngine;

internal sealed class ConsumptionTendrils
{
    sealed class Strand
    {
        const int Rings = 28, Sides = 10, RingSize = Sides+1;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Vector3[] vertices = new Vector3[(Rings+1)*RingSize];
        readonly Vector3 root, shoulder, turn, tip;
        readonly Vector3 surfaceNormal, crawl;
        readonly Strand parent;
        readonly float attach;
        readonly float width, phase;
        readonly Vector3? nearViewTarget;
        float grown, sway;
        Vector3 reachOffset;

        public Strand(Transform parent, Material material, Vector3 root, Vector3 shoulder,
            Vector3 turn, Vector3 tip, float width, float phase,Vector3 surfaceNormal,Vector3 crawl,
            Strand branchOf=null,float attach=0,Vector3? nearViewTarget=null)
        {
            this.root=root; this.shoulder=shoulder; this.turn=turn; this.tip=tip;
            this.width=width; this.phase=phase;
            this.surfaceNormal=surfaceNormal;this.crawl=crawl;
            this.parent=branchOf;this.attach=attach;
            this.nearViewTarget=nearViewTarget;
            var objectRoot=new GameObject("Reaching strand",typeof(MeshFilter),typeof(MeshRenderer));
            objectRoot.transform.SetParent(parent,false);
            mesh=new Mesh { name="Tapered organic strand" };
            mesh.MarkDynamic();
            var uv=new Vector2[vertices.Length];
            for(int ring=0;ring<=Rings;ring++)
                for(int side=0;side<RingSize;side++)
                    uv[ring*RingSize+side]=new Vector2(side/(float)Sides,(float)ring/Rings);
            var indices=new int[Rings*Sides*6];
            for (int ring=0, k=0;ring<Rings;ring++)
                for (int side=0;side<Sides;side++)
                {
                    int a=ring*RingSize+side, b=a+1;
                    indices[k++]=a; indices[k++]=a+RingSize; indices[k++]=b;
                    indices[k++]=b; indices[k++]=a+RingSize; indices[k++]=b+RingSize;
                }
            mesh.vertices=vertices;
            mesh.triangles=indices;
            mesh.uv=uv;
            objectRoot.GetComponent<MeshFilter>().sharedMesh=mesh;
            renderer=objectRoot.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.enabled=false;
        }

        Vector3 Path(float u)
        {
            const float crawlFraction=.27f;
            if(parent==null&&u<crawlFraction)
            {
                float contact=u/crawlFraction;
                var ripple=Vector3.Cross(crawl-root,surfaceNormal).normalized;
                return Vector3.LerpUnclamped(root,crawl,contact)+
                    ripple*(Mathf.Sin(contact*7+phase)*Mathf.Sin(contact*Mathf.PI)*width*.36f);
            }
            Vector3 start=parent==null ? crawl : parent.Path(attach);
            Vector3 control=parent==null ? shoulder : shoulder+(start-root);
            if(parent==null)u=(u-crawlFraction)/(1-crawlFraction);
            float v=1-u;
            return v*v*v*start+3*v*v*u*control+3*v*u*u*(turn+reachOffset*.65f)+u*u*u*(tip+reachOffset)+
                Vector3.up*(sway*Mathf.Sin(u*Mathf.PI)*(.4f+u)+.033f*Mathf.Sin(u*11+phase*6)*Mathf.Sin(u*Mathf.PI));
        }

        public void Animate(float t,Transform view,Vector3 viewerOffset)
        {
            float growth=parent!=null ? Mathf.InverseLerp(attach+.05f,1,parent.grown) :
                nearViewTarget.HasValue ? Mathf.InverseLerp(.35f+phase*.17f,.83f+phase*.09f,t) :
                Mathf.InverseLerp(.11f+phase*.19f,.70f+phase*.12f,t);
            renderer.enabled=t>=.16f && growth>0;
            if(!renderer.enabled)return;
            grown=Mathf.SmoothStep(.005f,1,growth);
            sway=Mathf.Sin(t*(8+phase*4)+phase*8)*.046f*grown;
            reachOffset=nearViewTarget.HasValue ? (view.TransformPoint(nearViewTarget.Value)-tip)*Mathf.SmoothStep(0,1,growth) : viewerOffset;
            for (int ring=0;ring<=Rings;ring++)
            {
                float along=ring/(float)Rings;
                float u=along*grown;
                var center=Path(u);
                var tangent=(Path(u+.003f)-center).normalized;
                var side=Vector3.Cross(tangent,Vector3.up).normalized;
                if(side.sqrMagnitude<.01f)side=Vector3.Cross(tangent,Vector3.forward).normalized;
                var radial=Vector3.Cross(tangent,side);
                float radius=width*Mathf.Pow(Mathf.Max(.002f,1-along),.86f)*
                    (1+.26f*Mathf.Sin(u*28+phase)+.13f*Mathf.Sin(u*54+phase*5))*Mathf.Sqrt(grown);
                for(int i=0;i<RingSize;i++)
                {
                    float angle=i*Mathf.PI*2/Sides;
                    float ridges=1+.22f*Mathf.Sin(angle*3+u*19+phase);
                    vertices[ring*RingSize+i]=center+radius*ridges*
                        (side*Mathf.Cos(angle)+radial*(Mathf.Sin(angle)*(.67f+.14f*Mathf.Sin(u*13+phase))));
                }
            }
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        public void Dispose()=>Object.Destroy(mesh);
    }

    readonly GameObject anchor = new GameObject("Environmental consumption");
    readonly Transform view;
    readonly Vector3 startingEye;
    readonly Material material;
    readonly Texture2D surface;
    readonly Light grazingLight;
    readonly List<Strand> strands = new List<Strand>();

    public ConsumptionTendrils(Camera camera,Transform player)
    {
        view=camera.transform;
        startingEye=view.position;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        material=new Material(shader) { name="Wet charcoal", color=Color.white };
        surface=new Texture2D(64,128,TextureFormat.RGBA32,true);
        var pixels=new Color[64*128];
        for(int y=0;y<128;y++)
            for(int x=0;x<64;x++)
            {
                float ribs=Mathf.PerlinNoise(x*.28f+Mathf.Sin(y*.094f)*.45f,y*.064f);
                float grain=Mathf.PerlinNoise(x*.51f+17,y*.43f);
                pixels[y*64+x]=Color.Lerp(new Color(.040f,.032f,.034f,.52f),
                    new Color(.18f,.125f,.102f,.89f),Mathf.Clamp01(ribs*.77f+grain*.23f));
            }
        surface.wrapMode=TextureWrapMode.Repeat;
        surface.SetPixels(pixels);
        surface.Apply(updateMipmaps:true,makeNoLongerReadable:true);
        material.SetTexture("_BaseMap",surface);
        material.SetFloat("_Smoothness",.58f);
        material.SetFloat("_SmoothnessTextureChannel",1);
        material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        material.SetInt("_Cull",0);
        var eye=camera.transform.position;
        var forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
        if(forward==Vector3.zero)forward=player.forward;
        var right=Vector3.Cross(Vector3.up,forward);
        var bounce=new GameObject("Consumption grazing light");
        bounce.transform.SetParent(anchor.transform);
        bounce.transform.position=eye+right*.56f+forward*.81f-Vector3.up*.72f;
        grazingLight=bounce.AddComponent<Light>();
        grazingLight.type=LightType.Point;
        grazingLight.color=new Color(.72f,.62f,.52f);
        grazingLight.range=1.35f;
        grazingLight.intensity=0;
        var focus=eye+forward*1.20f-Vector3.up*.76f;
        float[] heights={.36f,-.27f,-.35f,.14f,-.06f,.25f,-.43f,-.12f,.02f};
        float[] lateral={.31f,.22f,.56f,.47f,.14f,.64f,.36f,.08f,.48f};
        // Near strands climb out of the periphery and weave across one another
        // while their roots remain pinned to the actual scene surfaces.
        var closingTips=new[]{
            new Vector3(.22f,.15f,.54f),new Vector3(-.20f,.18f,.48f),
            new Vector3(.08f,-.16f,.37f),new Vector3(-.07f,-.11f,.44f),
            new Vector3(.11f,.21f,.47f),new Vector3(-.19f,.07f,.40f),
            new Vector3(-.06f,.14f,.61f),new Vector3(.17f,-.08f,.41f),
            new Vector3(.13f,.07f,.35f)
        };
        for(int i=0;i<heights.Length+closingTips.Length;i++)
        {
            bool close=i>=heights.Length;
            float side=i%2==0?-1:1;
            int lane=(i/2)%5;
            var from=eye+forward*(close?.35f+lane*.15f:.78f+lane*.22f)-Vector3.up*(.43f+.11f*(i%3));
            var cast=i%3==1||lane>=3?Vector3.down:
                (right*side+Vector3.down*(.13f+(i%3)*.23f)).normalized;
            var hit=FindSurface(from,cast,player)??FindSurface(from,Vector3.down,player)??
                FindSurface(eye+right*side*(.25f+lane*.09f)+forward*.26f,Vector3.down,player);
            if(!hit.HasValue)continue;
            var normal=hit.Value.normal;
            var root=hit.Value.point-normal*.034f;
            int detail=i%heights.Length;
            var reach=focus+right*side*lateral[detail]+Vector3.up*heights[detail]-forward*(i%3)*.17f;
            var surfaceRun=Vector3.ProjectOnPlane(reach-root,normal).normalized;
            var crawlPoint=hit.Value.point+surfaceRun*(.17f+lane*.06f);
            var crawlSurface=FindSurface(crawlPoint+normal*.14f,-normal,player,.24f);
            var crawl=crawlSurface.HasValue && Vector3.Dot(crawlSurface.Value.normal,normal)>.74f ?
                crawlSurface.Value.point+normal*.021f : hit.Value.point+normal*.021f;
            var shoulder=crawl+surfaceRun*.15f+normal*(.15f+(i%4)*.028f);
            var bend=reach+right*side*(.28f+lane*.07f)+forward*(.14f+(i%3)*.08f)+
                Vector3.up*(.26f+(i%4)*.13f);
            var main=new Strand(anchor.transform,material,root,shoulder,bend,reach,
                (close?.048f:.027f)+(i%4)*.014f,detail/9f,normal,crawl,
                nearViewTarget:close?closingTips[detail]:(Vector3?)null);
            strands.Add(main);
            if(detail<5)
            {
                var fork=(root+3*shoulder+3*bend+reach)/8;
                strands.Add(new Strand(anchor.transform,material,fork,fork+Vector3.up*.18f,
                    bend+right*side*.13f,reach+right*side*.23f+Vector3.up*.19f,.012f+(i%3)*.006f,.45f+detail*.1f,
                    Vector3.zero,Vector3.zero,main,.45f+detail*.044f,
                    nearViewTarget:close?closingTips[detail]+new Vector3(side*.11f,.07f,.07f):(Vector3?)null));
            }
        }
    }

    static RaycastHit? FindSurface(Vector3 start,Vector3 direction,Transform player,float range=2.4f)
    {
        float nearest=range;
        RaycastHit? result=null;
        foreach(var hit in Physics.RaycastAll(start,direction,nearest,~0,QueryTriggerInteraction.Ignore))
            if(hit.distance<nearest&&!hit.transform.IsChildOf(player))
            {
                nearest=hit.distance;
                result=hit;
            }
        return result;
    }

    public void Animate(float time)
    {
        // Follow the forward travel of the falling viewpoint while the roots stay
        // seated in the surfaces sampled at the start of the cinematic.
        var slide=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(view.position-startingEye,Vector3.up),.75f);
        foreach(var strand in strands)strand.Animate(time,view,slide);
        grazingLight.intensity=.81f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.58f,time))*(1-Mathf.InverseLerp(.82f,.96f,time));
    }

    public void Dispose()
    {
        foreach(var strand in strands)strand.Dispose();
        Object.Destroy(anchor);
        Object.Destroy(material);
        Object.Destroy(surface);
    }
}
