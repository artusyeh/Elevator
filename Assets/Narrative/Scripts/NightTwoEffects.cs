using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

internal sealed partial class NightTwoScene
{
    enum NightSound { Bell, Vending, Can, Latch, Rustle, Metal, Glass, Window, Step, Washer, Bang, Shutter }
    readonly Dictionary<NightSound,AudioClip> sounds=new();
    readonly List<Material> generatedMaterials=new();
    Coroutine movie;
    static readonly string media="Night 2/";

    Transform vending, bike, sushiShutter;
    Transform[] wheels;
    GameObject cat;
    Vector3 catWatch, catCross;

    NightTwoInteraction Target(Transform parent,string prompt,Vector3 spot,Vector3 size,Func<bool> enabled,Action action,bool local=false)
    {
        var root=new GameObject(prompt);
        root.transform.SetParent(parent,false);
        if(local)root.transform.localPosition=spot;
        else root.transform.position=spot;
        var hit=root.AddComponent<BoxCollider>();
        hit.size=size;
        hit.enabled=false;
        var target=root.AddComponent<NightTwoInteraction>();
        target.Hitbox=hit;
        target.Prompt=prompt;
        target.Available=enabled;
        target.Action=action;
        return target;
    }

    Material NightMaterial(string name,Color color,float roughness,float metal=0)
    {
        var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name, color=color};
        material.SetFloat("_Smoothness",1-roughness);
        material.SetFloat("_Metallic",metal);
        generatedMaterials.Add(material);
        return material;
    }

    Transform Piece(string name,Transform parent,Vector3 position,Vector3 size,Material material,
        PrimitiveType primitive=PrimitiveType.Cube,bool solid=false)
    {
        var piece=GameObject.CreatePrimitive(primitive);
        piece.name=name;
        piece.transform.SetParent(parent,false);
        piece.transform.position=position;
        piece.transform.localScale=size;
        piece.GetComponent<Renderer>().sharedMaterial=material;
        if(!solid)piece.GetComponent<Collider>().enabled=false;
        return piece.transform;
    }

    GameObject Model(string asset,Transform parent,string name)
    {
        var prefab=ResidentAsset(asset);
        if(prefab==null)return null;
        var model=Instantiate(prefab,parent,false);
        model.name=name;
        foreach(var body in model.GetComponentsInChildren<Collider>(true))body.enabled=false;
        var animation=model.GetComponentInChildren<Animation>(true);
        if(animation!=null){animation.playAutomatically=false;animation.cullingType=AnimationCullingType.BasedOnRenderers;}
        return model;
    }

    internal static GameObject ResidentAsset(string asset) =>
        (asset=="Yuri"?Resources.Load<GameObject>(media+"Yuri University"):null)??Resources.Load<GameObject>(media+asset);

    static Bounds RenderBounds(GameObject model)
    {
        var bounds=new Bounds(model.transform.position,Vector3.zero);
        var renderers=model.GetComponentsInChildren<Renderer>();
        if(renderers.Length==0)return bounds;
        bounds=renderers[0].bounds;
        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    NarrativeActor CreateResident(string name,string asset,Vector3 at,float meters)
    {
        var actor=new GameObject(name);
        actor.transform.SetParent(transform,false);
        actor.transform.position=at;
        var model=Model(asset,actor.transform,asset+" model");
        if(model==null){Destroy(actor);return null;}
        bool isSato=asset=="Sato";
        if(isSato){meters=SatoAppearance.Height;SatoAppearance.Fit(model,actor.transform);}
        var bounds=RenderBounds(model);
        if(!isSato)model.transform.localScale*=meters/Mathf.Max(.01f,bounds.size.y);
        bounds=RenderBounds(model);
        model.transform.position+=new Vector3(at.x-bounds.center.x,at.y-bounds.min.y,at.z-bounds.center.z);
        var capsule=actor.AddComponent<CharacterController>();
        capsule.height=meters;capsule.radius=isSato?.205f:.18f;capsule.center=Vector3.up*meters*.5f;
        capsule.stepOffset=.20f;capsule.skinWidth=.025f;
        var resident=actor.AddComponent<NarrativeActor>();
        resident.model=model;
        resident.arrivedSignal="";
        resident.speed=isSato?.84f:1.05f;
        resident.turnSpeed=230;
        return resident;
    }

    void AttachStudentBag(GameObject student)
    {
        var bag=Model("Bag",student.transform,"Yuri's backpack");
        if(bag==null)return;
        var host=RenderBounds(student);
        var bagBounds=RenderBounds(bag);
        bag.transform.localScale*=.33f/Mathf.Max(.01f,bagBounds.size.y);
        bagBounds=RenderBounds(bag);
        Vector3 target=host.center+Vector3.up*.36f-student.transform.forward*.15f;
        bag.transform.position+=target-bagBounds.center;
    }

    internal static bool PlayClip(GameObject model,params string[] desired)
    {
        if(model==null)return false;
        var player=model.GetComponentInChildren<Animation>(true);
        if(player==null)return false;
        foreach(string name in desired)
        foreach(AnimationState state in player)
        {
            if(!state.name.EndsWith(name,StringComparison.OrdinalIgnoreCase))continue;
            if(!player.IsPlaying(state.name))player.CrossFade(state.name,.15f);
            return true;
        }
        return false;
    }

    static void UpdateAnimation(NarrativeActor resident)
    {
        if(resident==null||!resident.gameObject.activeInHierarchy)return;
        if(resident.Walking)PlayClip(resident.model,"Walk");
        else
        {
            var a=resident.model.GetComponentInChildren<Animation>();
            // Allow a non-looping gesture to finish before going back to idle.
            if(a!=null&&a.isPlaying&&!a.Cast<AnimationState>().Any(s=>a.IsPlaying(s.name)&&s.name.EndsWith("Walk",StringComparison.OrdinalIgnoreCase)))return;
            PlayClip(resident.model,"Idle");
        }
    }

    void StartScare(IEnumerator routine)
    {
        if(movie==null)movie=StartCoroutine(PlayScare(routine));
    }

    IEnumerator PlayScare(IEnumerator routine)
    {
        yield return null;
        yield return routine;
        quietUntil=Time.time+4.5f;
        movie=null;
    }

    AudioSource Emitter(string name,Vector3 position,float distance)
    {
        Transform source=new GameObject(name).transform;
        source.SetParent(transform,false);source.position=position;
        var speaker=source.gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake=false;speaker.spatialBlend=1;speaker.dopplerLevel=0;
        speaker.rolloffMode=AudioRolloffMode.Logarithmic;speaker.minDistance=1;speaker.maxDistance=distance;
        NarrativeSfx.Route(speaker);
        return speaker;
    }

    void Cue(NightSound sound,Vector3 position,float gain,float distance=13,float near=2.15f)
    {
        if(sound is NightSound.Bang or NightSound.Glass or NightSound.Metal or NightSound.Vending or NightSound.Bell)PlayerFearAudio.Scare();
        if(!sounds.TryGetValue(sound,out var clip))sounds[sound]=clip=MakeSound(sound);
        Cue(clip,position,gain,distance,near);
    }

    void Cue(AudioClip clip,Vector3 position,float gain,float distance=13,float near=2.15f)
    {
        if(clip==null)return;
        var source=Emitter(clip.name,position,distance);
        source.minDistance=near;
        source.PlayOneShot(clip,NarrativeSfx.Level(gain));
        Destroy(source.gameObject,clip.length+.15f);
    }

    static AudioClip MakeSound(NightSound sound)
    {
        int hz=24000;
        float duration=sound switch
        {
            NightSound.Washer=>2f, NightSound.Window=>.85f, NightSound.Bell=>1.3f,
            NightSound.Vending=>1.25f, NightSound.Metal=>.78f,NightSound.Glass=>.63f,NightSound.Shutter=>.92f,_=>.44f
        };
        int count=Mathf.CeilToInt(hz*duration);
        var samples=new float[count];
        var random=new System.Random(719+(int)sound);
        float smooth=0;
        for(int i=0;i<count;i++)
        {
            float t=(float)i/hz, noise=(float)random.NextDouble()*2-1;
            smooth=Mathf.Lerp(smooth,noise,.12f);
            float Wave(float f)=>Mathf.Sin(t*2*Mathf.PI*f);
            float Tail(float decay)=>Mathf.Exp(-t*decay);
            float pulse=Mathf.Exp(-Mathf.Repeat(t+.003f,.125f)*65);
            float val=sound switch
            {
                NightSound.Bell=>(Wave(1169)*.45f+Wave(1853)*.20f+Wave(3021)*.12f)*Tail(6),
                NightSound.Vending=>(Wave(183)*.27f+smooth*.38f+Wave(416)*.09f)*Mathf.Sin(t/duration*Mathf.PI),
                NightSound.Can=>(Wave(756)*.20f+Wave(1590)*.18f+noise*.25f)*pulse*Tail(10),
                NightSound.Latch=>(smooth*.73f+Wave(2100)*.12f)*pulse*Tail(9),
                NightSound.Rustle=>smooth*.67f*Mathf.Sin(t/duration*Mathf.PI),
                NightSound.Metal=>(Wave(142)*.28f+Wave(508)*.20f+Wave(1327)*.18f+noise*.24f)*pulse*Tail(5),
                NightSound.Glass=>(noise*.52f+Wave(3020)*.3f)*pulse*Tail(7),
                NightSound.Window=>(Wave(69)*.60f+smooth*.62f+Wave(218)*.15f+Wave(650)*.08f)*Tail(11),
                NightSound.Step=>(Wave(95)*.17f+smooth*.52f)*Tail(12),
                NightSound.Washer=>Wave(55)*.19f+Wave(110)*.1f+Wave(221)*.05f+smooth*.20f,
                NightSound.Shutter=>(Wave(372+t*83)*.18f+Wave(664)*.10f+smooth*.51f+noise*.09f)*
                    Mathf.Sin(Mathf.PI*t/duration)*(.48f+.52f*pulse),
                _=>(Wave(82)*.43f+smooth*.63f)*Tail(13)
            };
            float edge=sound==NightSound.Washer?Mathf.Min(1,Mathf.Min(i,count-1-i)/120f):Mathf.Min(1,Mathf.Min(i,count-1-i)/35f);
            samples[i]=Mathf.Clamp(val*edge,-1,1);
        }
        var clip=AudioClip.Create(sound.ToString(),count,1,hz,false);
        clip.SetData(samples,0);
        return clip;
    }

    void BuildAlley()
    {
        var scenery=Objects<Transform>();
        sushiShutter=scenery.FirstOrDefault(t=>t.name.Equals("Closed aluminium shutter",StringComparison.OrdinalIgnoreCase)&&
            t.parent!=null&&t.parent.name=="Minato Sushi");
        catWatch=new Vector3(4.9f,.01f,25.46f);
        catCross=new Vector3(.70f,.015f,25.60f);
        if(story.state.night==1)return;
        vending=scenery.Where(t=>t.name=="Vending Machine")
            .OrderBy(t=>Vector3.Distance(t.position,new Vector3(2.65f,.16f,12.50f))).FirstOrDefault();
        bike=scenery.FirstOrDefault(t=>t.name=="Basket Bicycle"&&Mathf.Abs(t.position.z-20.08f)<.8f);
        if(bike!=null)wheels=bike.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Wheel"&&t.position.z>20.35f).ToArray();
    }

    void UpdateAlley()
    {
        if(!CanScare)return;
        if(story.state.night==1)
        {
            if(sushiShutter!=null&&!Has("n1.shutter.scrape")&&
                Near(new Vector3(-.62f,0,sushiShutter.position.z),2.35f))
            {
                Mark("n1.shutter.scrape");
                quietUntil=Time.time+3;
            }
            else if(!Has("n1.cat.done")&&AtCatApproach())StartScare(CatRush(false));
        }
        else
        {
            if(vending!=null&&!Has("n2.vending.done")&&Near(new Vector3(1.15f,0,12.65f),3.2f))
                StartScare(VendingRun());
            else if(bike!=null&&!Has("n2.bicycle.done")&&Near(new Vector3(1.20f,0,20),2.6f))
                StartScare(BicycleBell());
            else if(!Has("n2.cat.done")&&AtCatApproach())
                StartScare(CatRush(true));
        }
    }

    bool AtCatApproach()
    {
        var feet=WorkPosition;
        return feet.z>=catCross.z-6.9f&&feet.z<=catCross.z+.8f&&Mathf.Abs(feet.x)<2.25f;
    }

    IEnumerator VendingRun()
    {
        Mark("n2.vending.done");
        var parts=vending.GetComponentsInChildren<MeshRenderer>();
        var flap=parts.FirstOrDefault(part=>part.name=="Tray Flap");
        var display=parts.FirstOrDefault(part=>part.name=="Drink Display");
        var drinkMesh=Resources.Load<Mesh>(media+"Dispensed Drink");
        if(flap==null||display==null||drinkMesh==null)yield break;

        Vector3 drop=flap.bounds.center;
        var bulb=Emitter("Vending gears",drop,8);
        Cue(NightSound.Vending,drop,.94f);
        var light=bulb.gameObject.AddComponent<Light>();
        light.type=LightType.Point;light.range=1.4f;light.color=new Color(.78f,.89f,1);
        for(int i=0;i<5;i++){light.intensity=i%2==0?.85f:0;yield return new WaitForSeconds(.16f);}
        Destroy(bulb.gameObject);

        var panel=flap.transform;
        var panelPosition=panel.position;
        var panelRotation=panel.rotation;
        var hinge=drop+Vector3.up*flap.bounds.extents.y;
        Vector3 outward=-vending.forward;
        Vector3 rollAxis=vending.right;
        void SetFlap(float amount)
        {
            var rotation=Quaternion.AngleAxis(57*amount,rollAxis);
            panel.SetPositionAndRotation(hinge+rotation*(panelPosition-hinge),rotation*panelRotation);
        }

        var bottle=new GameObject("Dispensed drink bottle",typeof(MeshFilter),typeof(MeshRenderer));
        bottle.transform.SetParent(transform,false);
        bottle.GetComponent<MeshFilter>().sharedMesh=drinkMesh;
        var bottleRenderer=bottle.GetComponent<MeshRenderer>();
        bottleRenderer.sharedMaterial=display.sharedMaterial;
        var unlitLabel=new MaterialPropertyBlock();
        unlitLabel.SetColor("_EmissionColor",Color.black);
        bottleRenderer.SetPropertyBlock(unlitLabel);

        var lying=Quaternion.AngleAxis(-90,vending.forward)*vending.rotation;
        Vector3 trayStart=drop-outward*.049f;
        Vector3 rim=drop+outward*.125f-Vector3.up*.023f;
        const float traySeconds=.29f;
        for(float t=0;t<traySeconds;t+=Time.deltaTime)
        {
            float p=t/traySeconds;
            SetFlap(Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.63f,p)));
            bottle.transform.SetPositionAndRotation(Vector3.Lerp(trayStart,rim,p),Quaternion.AngleAxis(-85*p,rollAxis)*lying);
            yield return null;
        }

        Vector3 landing=rim+outward*.25f;
        float radius=drinkMesh.bounds.extents.x;
        if(Physics.Raycast(landing+Vector3.up*.12f,Vector3.down,out RaycastHit floor,2f,~0,QueryTriggerInteraction.Ignore))
            landing.y=floor.point.y+radius;
        else landing.y=vending.position.y+radius;
        float fallSeconds=Mathf.Sqrt(2*Mathf.Max(.01f,rim.y-landing.y)/9.81f);
        for(float t=0;t<fallSeconds;t+=Time.deltaTime)
        {
            float p=t/fallSeconds;
            SetFlap(1-Mathf.SmoothStep(0,1,p));
            Vector3 at=Vector3.Lerp(rim,landing,p);
            at.y=Mathf.Lerp(rim.y,landing.y,p*p);
            bottle.transform.SetPositionAndRotation(at,Quaternion.AngleAxis(-85-210*p,rollAxis)*lying);
            yield return null;
        }
        SetFlap(0);
        bottle.transform.position=landing;
        OfficeInteractionAudio.Play(bottle.transform,"Soda Can Impact",.6f,landing,maxDistance:10);
        if(Seen(landing,4.5f))story.PlayDialogue("n2.vending");
        float rollDistance=.16f;
        for(float t=0;t<.62f;t+=Time.deltaTime)
        {
            float p=t/.62f;
            float roll=rollDistance*(1-(1-p)*(1-p));
            float bounce=p<.32f?Mathf.Sin(Mathf.PI*p/.32f)*.028f:0;
            bottle.transform.SetPositionAndRotation(landing+outward*roll+Vector3.up*bounce,
                Quaternion.AngleAxis(-295-roll*Mathf.Rad2Deg/radius,rollAxis)*lying);
            yield return null;
        }
        bottle.transform.SetPositionAndRotation(landing+outward*rollDistance,
            Quaternion.AngleAxis(-295-rollDistance*Mathf.Rad2Deg/radius,rollAxis)*lying);
    }

    IEnumerator BicycleBell()
    {
        Mark("n2.bicycle.done");
        Cue(NightSound.Bell,bike.position+Vector3.up*.88f,.82f,16,2.55f);
        yield return new WaitForSeconds(.14f);
        if(wheels.Length==0)yield break;
        Vector3 axle=wheels[0].position;
        for(float t=0;t<1.45f;t+=Time.deltaTime)
        {
            foreach(var wheel in wheels)
                wheel.RotateAround(axle,bike.right,Time.deltaTime*490*Mathf.Pow(1-t/1.45f,1.8f));
            yield return null;
        }
    }

    void CatVoice(string clipName,float gain)
    {
        if(cat==null)return;
        PlayerFearAudio.Scare();
        var clip=Resources.Load<AudioClip>(media+clipName);
        if(clip==null)return;
        var source=Emitter(clip.name,RenderBounds(cat).center,15);
        // Keep the voice on the animal throughout its run, rather than at the cue position.
        source.transform.SetParent(cat.transform,true);
        source.minDistance=1;
        source.spread=0;
        source.PlayOneShot(clip,NarrativeSfx.Level(gain));
        Destroy(source.gameObject,clip.length+.15f);
    }

    IEnumerator CatRush(bool wary)
    {
        Mark(wary?"n2.cat.done":"n1.cat.done");
        cat=Model("Cat",transform,"Tuxedo cat");
        if(cat==null)yield break;
        cat.transform.localScale*=.71f/Mathf.Max(.01f,RenderBounds(cat).size.y);
        float groundOffset=cat.transform.position.y-RenderBounds(cat).min.y;
        cat.transform.position=catWatch+Vector3.up*groundOffset;
        var bounce=new GameObject("Light spilling onto the crossing").AddComponent<Light>();
        bounce.transform.SetParent(transform,false);
        bounce.transform.position=catCross+new Vector3(.3f,1.4f,-.65f);
        bounce.color=new Color(.94f,.88f,.74f);
        bounce.intensity=.58f;
        bounce.range=3.2f;
        Destroy(bounce.gameObject,5f);
        yield return new WaitForSeconds(.22f);
        PlayClip(cat,"Run","Trot","Walk");
        Vector3 start=cat.transform.position, end=new Vector3(-1.73f,.012f+groundOffset,25.75f);
        cat.transform.rotation=Quaternion.LookRotation(end-start);
        const float crossingSeconds=1.77f;
        for(float t=0;t<crossingSeconds;t+=Time.deltaTime)
        {
            cat.transform.position=Vector3.Lerp(start,end,t/crossingSeconds);
            if(t>.92f&&t-Time.deltaTime<=.92f)
            {
                CatVoice("Cat Meow Replacement",.70f);
            }
            yield return null;
        }
        if(Seen(end+Vector3.up*.28f,9.5f)||Seen(catCross+Vector3.up*.34f,9.5f))
            story.PlayDialogue(wary?"n2.cat":"n1.alley.cat");
        cat.transform.position=end;
        if(wary)
        {
            var behind=WorkPosition-Vector3.ProjectOnPlane(Eyes.forward,Vector3.up).normalized*2.8f;
            behind.y=end.y;
            cat.transform.rotation=Quaternion.LookRotation(behind-end);
            PlayClip(cat,"Idle","Sit");
            yield return new WaitForSeconds(.85f);
            CatVoice("Cat Hiss",.74f);
            BeginCatPhotograph(behind);
            yield return new WaitForSeconds(1.65f);
            if(Seen(end+Vector3.up*.16f,6.5f))story.PlayDialogue("n2.cat.watch");
            yield return new WaitForSeconds(2.45f);
        }
        PlayClip(cat,"Trot","Run","Walk");
        var exit=new Vector3(-2.85f,.01f+groundOffset,29.4f);
        cat.transform.rotation=Quaternion.LookRotation(exit-end);
        for(float t=0;t<1.2f;t+=Time.deltaTime){cat.transform.position=Vector3.Lerp(end,exit,t/1.2f);yield return null;}
        Destroy(cat);
    }
}
