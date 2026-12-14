using UnityEngine;
using UnityEngine.Rendering;

internal sealed class NakamuraFeedingEffects : MonoBehaviour
{
    ParticleSystem droplets;
    Material particleMaterial,stainMaterial;
    Texture2D dropletTexture;
    Mesh stainMesh;
    Transform pool,woundMark;
    AudioSource wetSound,tearSound;
    AudioClip[] wetClips;
    AudioClip tear;

    internal static NakamuraFeedingEffects Attach(Transform corpse,Vector3 wound)
    {
        var root=new GameObject("Nakamura · feeding effects");
        root.transform.SetParent(corpse,false);
        root.transform.position=wound;
        var effects=root.AddComponent<NakamuraFeedingEffects>();
        effects.Build(corpse,wound);
        return effects;
    }

    void Build(Transform corpse,Vector3 wound)
    {
        var sprayShader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default");
        if(sprayShader!=null)
        {
            droplets=gameObject.AddComponent<ParticleSystem>();
            droplets.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=droplets.main;
            main.playOnAwake=false;
            main.loop=false;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.19f,.52f);
            main.startSize=new ParticleSystem.MinMaxCurve(.012f,.038f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.21f,.012f,.009f),new Color(.48f,.032f,.022f));
            main.gravityModifier=1.5f;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=96;
            var emission=droplets.emission;
            emission.enabled=false;
            var renderer=GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Stretch;
            renderer.lengthScale=1.3f;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            dropletTexture=MakeDropletTexture();
            particleMaterial=new Material(sprayShader){name="Nakamura · blood droplets"};
            if(particleMaterial.HasProperty("_BaseMap"))
            {
                particleMaterial.SetTexture("_BaseMap",dropletTexture);
                particleMaterial.SetFloat("_AlphaClip",1);
                particleMaterial.SetFloat("_Cutoff",.45f);
                particleMaterial.EnableKeyword("_ALPHATEST_ON");
            }
            else particleMaterial.mainTexture=dropletTexture;
            renderer.sharedMaterial=particleMaterial;
            droplets.Play();
        }

        var stainShader=Resources.Load<Shader>("Narrative/Detached Shadow");
        if(stainShader!=null)
        {
            stainMaterial=new Material(stainShader){name="Nakamura · blood stain"};
            stainMaterial.SetColor("_Tint",new Color(.26f,.013f,.008f,.94f));
            stainMaterial.SetFloat("_Still",1);
            stainMesh=new Mesh{name="Nakamura · blood stain quad"};
            stainMesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(.5f,0,-.5f),
                new Vector3(.5f,0,.5f),new Vector3(-.5f,0,.5f)};
            stainMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            stainMesh.triangles=new[]{0,2,1,0,3,2};
            stainMesh.RecalculateBounds();
            woundMark=Stain("Blood on Nakamura's collar",wound+corpse.forward*.008f,corpse.forward,corpse.up);
            if(Physics.Raycast(wound+Vector3.up*.12f,Vector3.down,out var floor,1.25f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)&&floor.normal.y>.68f)
                pool=Stain("Blood spreading below Nakamura",floor.point+floor.normal*.007f,floor.normal,corpse.up);
        }

        wetClips=new[]{Resources.Load<AudioClip>("Audio/Footsteps/Wet/Wet 02"),
            Resources.Load<AudioClip>("Audio/Footsteps/Wet/Wet 05"),Resources.Load<AudioClip>("Audio/Footsteps/Wet/Wet 03")};
        tear=Resources.Load<AudioClip>("Audio/Jacket Foley");
        wetSound=SoundSource();
        tearSound=SoundSource();
    }

    static Texture2D MakeDropletTexture()
    {
        const int size=24;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false,true)
        {
            name="Nakamura · rounded droplet",
            wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Bilinear
        };
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            var uv=new Vector2((x+.5f)/size*2-1,(y+.5f)/size*2-1);
            float width=Mathf.Lerp(.46f,.83f,Mathf.InverseLerp(-.85f,.38f,uv.y));
            float radius=new Vector2(uv.x/width,uv.y/.94f).magnitude;
            pixels[y*size+x]=new Color32(255,255,255,(byte)((1-Mathf.SmoothStep(.79f,1,radius))*255));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        return texture;
    }

    Transform Stain(string label,Vector3 point,Vector3 normal,Vector3 along)
    {
        var patch=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
        patch.transform.SetParent(transform,false);
        patch.transform.SetPositionAndRotation(point,Quaternion.LookRotation(Vector3.ProjectOnPlane(along,normal),normal));
        patch.transform.localScale=new Vector3(.012f,1,.012f);
        patch.GetComponent<MeshFilter>().sharedMesh=stainMesh;
        var renderer=patch.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=stainMaterial;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        return patch.transform;
    }

    AudioSource SoundSource()
    {
        var source=gameObject.AddComponent<AudioSource>();
        source.spatialBlend=1;
        source.minDistance=1.1f;
        source.maxDistance=9;
        source.playOnAwake=false;
        GameOptions.Route(source,"Effects");
        return source;
    }

    internal void Bite(Vector3 wound,Vector3 across,int index)
    {
        Spray(wound,across,20,1.6f);
        var wet=wetClips[index%wetClips.Length];
        wetSound.pitch=.82f-.07f*(index%3);
        tearSound.pitch=.83f+.11f*(index%3);
        if(wet!=null)wetSound.PlayOneShot(wet,.94f);
        if(tear!=null)tearSound.PlayOneShot(tear,.60f);
    }

    internal void Spray(Vector3 origin,Vector3 across,int count,float force)
    {
        if(droplets==null)return;
        for(int i=0;i<count;i++)
        {
            float angle=i*2.39996f;
            var velocity=across*(.52f+Mathf.Cos(angle))+
                Vector3.Cross(Vector3.up,across)*Mathf.Sin(angle)*.62f+Vector3.up*(.76f+(i%5)*.15f);
            droplets.Emit(new ParticleSystem.EmitParams{position=origin,velocity=velocity*force},1);
        }
    }

    internal void Spread(float amount)
    {
        if(pool!=null)pool.localScale=new Vector3(Mathf.Lerp(.23f,.96f,amount),1,Mathf.Lerp(.28f,1.24f,amount));
        if(woundMark!=null)woundMark.localScale=new Vector3(Mathf.Lerp(.10f,.34f,amount),1,Mathf.Lerp(.11f,.39f,amount));
    }

    void OnDestroy()
    {
        if(particleMaterial!=null)Destroy(particleMaterial);
        if(dropletTexture!=null)Destroy(dropletTexture);
        if(stainMaterial!=null)Destroy(stainMaterial);
        if(stainMesh!=null)Destroy(stainMesh);
    }
}
