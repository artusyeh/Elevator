using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Shot=CloseRangeScares.Shot;

// Only the compositor sees this rig. It never enters the player camera, navigation or scene lighting.
internal sealed class CloseScareView : MonoBehaviour
{
    GameObject stage,subject;
    Camera studio,viewer;
    RenderTexture frame;
    RawImage overlay,phoneOverlay,phoneSurface,worldOverlay;
    AudioSource impact;
    Light key,edge;
    Material silhouette,hair,composite,fullComposite;
    Transform head,hand,forearm,upperArm;
    Animator animator;
    AnimationClip animationClip;
    AudioClip sound;
    CloseRangeScares.Entry entry;
    Quaternion headRest,armRest,forearmRest;
    Vector3 headForward;
    Vector3? point;
    float began,duration,strength,nextFrame;
    int mode;
    bool full,anonymous,expand,drew;
    int layer;

    internal bool Visible=>entry!=null;

    internal bool Play(CloseRangeScares.Entry definition,Camera source,int night,bool revealed,bool fullscreen,
        Vector3? at,RawImage phone,bool expandFromPhone,float seconds,float intensity,int soundMode,GameObject overrideModel)
    {
        if(Visible||source==null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return false;
        if(!SetUp())return false;
        (entry,viewer,point,phoneSurface,expand,full,mode)=(definition,source,at,phone,expandFromPhone,fullscreen,soundMode);
        duration=Mathf.Clamp(seconds,.10f,.8f);
        strength=Mathf.Clamp(intensity,.35f,1.4f);
        anonymous=night<3||(night==3&&entry.shot==Shot.Glass);
        GameObject aki=Resources.Load<GameObject>("Aki/Aki Player Body");
        var media=Resources.Load<NightThreeAssets>("Night 3/Media");
        bool human=entry.shot is Shot.Double or Shot.Reflection or Shot.Ito||anonymous;
        var model=overrideModel!=null?overrideModel:human?aki:media?.figure;
        if(model==null){Clear();return false;}
        stage.SetActive(false);
        subject=Instantiate(model,stage.transform,false);
        if(model==aki)AlleyStudy.AkiPlayerVisual.MatchPlayerScale(subject.transform);
        subject.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        subject.name="Isolated scare character";
        foreach(var behaviour in subject.GetComponentsInChildren<MonoBehaviour>(true))behaviour.enabled=false;
        foreach(var collider in subject.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        foreach(var audio in subject.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
        foreach(var particle in subject.GetComponentsInChildren<ParticleSystemRenderer>(true))particle.enabled=false;
        foreach(var node in subject.GetComponentsInChildren<Transform>(true))node.gameObject.layer=layer;
        if(subject.TryGetComponent<NarrativeActor>(out var npc)&&npc.model!=null)npc.model.SetActive(true);
        if(!human)media.FitCloseHair(subject,revealed);
        var shading=new MaterialPropertyBlock();
        foreach(var mesh in subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(mesh.name.StartsWith("Aki_FirstPerson",StringComparison.Ordinal)){mesh.enabled=false;continue;}
            if(!human)
            {
                if(mesh.name=="Teeth"||!revealed&&mesh.name is ("Eyes" or "Eyebrows" or "Eyelashes"))
                {mesh.enabled=false;continue;}
                if(mesh.name.StartsWith("Hair - ",StringComparison.Ordinal))
                {
                    // The billboard-quality cutouts have holes at this distance. Keep their
                    // authored, weighted geometry and use an opaque silhouette for the close pass.
                    mesh.sharedMaterials=Enumerable.Repeat(hair,mesh.sharedMaterials.Length).ToArray();
                }
            }
            mesh.updateWhenOffscreen=true;
            mesh.forceRenderingOff=false;
            if(anonymous)mesh.sharedMaterials=Enumerable.Repeat(silhouette,mesh.sharedMaterials.Length).ToArray();
            else if(mesh.sharedMaterial!=null&&mesh.sharedMaterial.HasProperty("_BaseColor"))
            {
                if(human)
                {
                    var materials=mesh.sharedMaterials;
                    bool changed=false;
                    for(int i=0;i<materials.Length;i++)
                    {
                        var sourceMaterial=materials[i];
                        if(sourceMaterial==null||sourceMaterial.name is not ("Aki_HairStrands" or "Aki_HairLining"))continue;
                        materials[i]=hair;
                        changed=true;
                    }
                    if(changed)mesh.sharedMaterials=materials;
                }
                shading.Clear();
                var tone=mesh.sharedMaterial.GetColor("_BaseColor");
                shading.SetColor("_BaseColor",new Color(tone.r*.59f,tone.g*.59f,tone.b*.61f,tone.a));
                shading.SetColor("_EmissionColor",Color.black);
                shading.SetFloat("_Smoothness",.24f);
                mesh.SetPropertyBlock(shading);
            }
        }
        subject.SetActive(true);
        stage.SetActive(true);
        animator=subject.GetComponentInChildren<Animator>(true);
        if(animator!=null)animator.enabled=false;
        var bones=subject.GetComponentsInChildren<Transform>(true);
        head=Bone(HumanBodyBones.Head,"DEF_Head","Head");
        hand=Bone(HumanBodyBones.RightHand,"DEF_Hand.R","RightHand");
        forearm=Bone(HumanBodyBones.RightLowerArm,"DEF_Forearm.R","RightForeArm");
        upperArm=Bone(HumanBodyBones.RightUpperArm,"DEF_UpperArm.R","RightArm");
        Transform Bone(HumanBodyBones id,params string[] names)=>
            animator!=null&&animator.isHuman?animator.GetBoneTransform(id)??Named(names):Named(names);
        Transform NamedBone(string name)=>Array.Find(bones,bone=>bone.name==name||bone.name.EndsWith(":"+name,StringComparison.Ordinal));
        // The authored creature and the visitor use different bone names.
        Transform Named(params string[] names)=>names.Select(NamedBone).FirstOrDefault(bone=>bone!=null);
        if(head==null){Clear();return false;}
        if(human&&entry.shot is Shot.Double or Shot.Reflection or Shot.Corner or Shot.Behind)
        {
            SetRestArm(Bone(HumanBodyBones.LeftUpperArm,"LeftArm"),-1);
            if(entry.shot is not Shot.Hand)SetRestArm(upperArm,1);
        }
        headRest=head.localRotation;
        headForward=head.InverseTransformDirection(subject.transform.forward);
        if(upperArm!=null)armRest=upperArm.localRotation;
        if(forearm!=null)forearmRest=forearm.localRotation;
        animationClip=!human&&entry.motion!=null?Resources.Load<AnimationClip>("Hasshaku/Locomotion/"+entry.motion):null;
        sound=mode==0?null:Resources.Load<AudioClip>("Audio/"+(mode==2?"Metal Stinger":entry.clip));
        began=Time.unscaledTime;
        nextFrame=0;
        if(phoneSurface!=null)
        {
            phoneOverlay=Image("Scare over live phone image",phoneSurface.transform);
            phoneOverlay.rectTransform.anchorMin=Vector2.zero;
            phoneOverlay.rectTransform.anchorMax=Vector2.one;
            phoneOverlay.rectTransform.offsetMin=phoneOverlay.rectTransform.offsetMax=Vector2.zero;
        }
        Render(0);
        Present(0);
        if(sound!=null)impact.PlayOneShot(sound,Mathf.Min(.78f,(mode==2?.75f:.64f)*strength));
        PlayerFearAudio.CloseScare(entry.shot,full||expand,phoneSurface!=null,mode!=0);
        return true;

        void SetRestArm(Transform bone,int side)
        {
            if(bone!=null)bone.rotation=Quaternion.AngleAxis(-side*24,subject.transform.forward)*bone.rotation;
        }
    }

    bool SetUp()
    {
        if(stage!=null)return true;
        layer=LayerMask.NameToLayer(ObjectInspection.PreviewLayer);
        var shader=Shader.Find("Universal Render Pipeline/Unlit");
        if(layer<0||shader==null)return false;
        silhouette=new Material(shader){color=new Color(.16f,.17f,.19f,1),name="Anonymous scare silhouette"};
        hair=new Material(shader){color=new Color(.065f,.056f,.058f,1),name="Close-range hair silhouette"};
        stage=new GameObject("Close scare render stage");
        stage.transform.SetParent(transform,false);
        stage.transform.position=new Vector3(0,-5400,5400);
        var cameraObject=new GameObject("Close scare camera");
        cameraObject.transform.SetParent(stage.transform,false);
        studio=cameraObject.AddComponent<Camera>();
        studio.enabled=false;
        studio.cullingMask=1<<layer;
        studio.clearFlags=CameraClearFlags.SolidColor;
        studio.backgroundColor=Color.clear;
        studio.nearClipPlane=.035f;
        studio.farClipPlane=9;
        studio.allowHDR=false;
        studio.allowMSAA=false;
        studio.useOcclusionCulling=false;
        var settings=studio.GetUniversalAdditionalCameraData();
        settings.renderPostProcessing=false;
        settings.renderShadows=false;
        settings.volumeLayerMask=0;
        frame=new RenderTexture(640,400,24,RenderTextureFormat.ARGB32){name="Close scare frames"};
        frame.Create();
        studio.targetTexture=frame;
        studio.aspect=1.6f;
        key=Lamp("Close scare key",new Color(.75f,.82f,.79f));
        edge=Lamp("Close scare edge",new Color(.38f,.48f,.54f));
        impact=gameObject.AddComponent<AudioSource>();
        impact.playOnAwake=false;
        GameOptions.Route(impact,"Effects");
        var hud=new GameObject("Close scare compositor",typeof(RectTransform),typeof(Canvas));
        hud.transform.SetParent(transform,false);
        var canvas=hud.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=415;
        var compositeShader=Resources.Load<Shader>("Narrative/Close Scare Composite");
        if(compositeShader!=null)
        {
            composite=new Material(compositeShader){name="Close scare feathered edges"};
            fullComposite=new Material(composite){name="Close scare full screen"};
            fullComposite.SetFloat("_Feather",0);
        }
        overlay=Image("Close scare view",hud.transform);
        var world=new GameObject("Scare at scene surface",typeof(RectTransform),typeof(Canvas));
        world.transform.SetParent(transform,false);
        var worldCanvas=world.GetComponent<Canvas>();
        worldCanvas.renderMode=RenderMode.WorldSpace;
        var panel=(RectTransform)world.transform;
        panel.sizeDelta=new Vector2(640,400);
        worldOverlay=Image("World scare image",panel);
        worldOverlay.rectTransform.anchorMin=Vector2.zero;
        worldOverlay.rectTransform.anchorMax=Vector2.one;
        worldOverlay.rectTransform.offsetMin=worldOverlay.rectTransform.offsetMax=Vector2.zero;
        return true;
    }

    Light Lamp(string name,Color color)
    {
        var node=new GameObject(name);
        node.transform.SetParent(stage.transform,false);
        var light=node.AddComponent<Light>();
        light.type=LightType.Point;
        light.color=color;
        light.range=4.8f;
        light.cullingMask=1<<layer;
        light.shadows=LightShadows.None;
        return light;
    }

    RawImage Image(string name,Transform parent)
    {
        var node=new GameObject(name,typeof(RectTransform),typeof(RawImage));
        node.transform.SetParent(parent,false);
        var image=node.GetComponent<RawImage>();
        image.raycastTarget=false;
        image.texture=frame;
        if(composite!=null)image.material=composite;
        image.enabled=false;
        return image;
    }

    void LateUpdate()
    {
        if(!Visible)return;
        if(viewer==null||GameShell.Paused||GameTransitions.Busy||Time.timeScale<=0||
           phoneOverlay!=null&&(phoneSurface==null||!phoneSurface.isActiveAndEnabled))
        {Clear(stopSound:true);return;}
        float elapsed=Time.unscaledTime-began;
        if(drew&&elapsed>=duration){Clear();return;}
        float progress=Mathf.Clamp01(elapsed/duration);
        if(Time.unscaledTime>=nextFrame)Render(progress);
        Present(progress);
        drew=true;
    }

    void Render(float progress)
    {
        nextFrame=Time.unscaledTime+.033f;
        var shot=entry.shot;
        float push=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress*2.2f));
        if(animationClip!=null&&animator!=null)
            animationClip.SampleAnimation(animator.gameObject,animationClip.length*Mathf.Lerp(.23f,.83f,push));
        if(shot==Shot.Ito)
        {
            head.localRotation=headRest;
            Vector3 facing=head.TransformDirection(headForward);
            head.rotation=Quaternion.AngleAxis(Mathf.Lerp(0,-37,push),Vector3.up)*
                Quaternion.AngleAxis(62,facing)*head.rotation;
        }
        else if(shot is Shot.Double or Shot.Reflection||anonymous)
        {
            var roll=shot==Shot.Reflection?31:shot==Shot.Dark?41:-25;
            head.localRotation=headRest;
            head.rotation=Quaternion.AngleAxis(Mathf.Lerp(-8,roll,push),subject.transform.forward)*head.rotation;
        }
        if((shot==Shot.Hand||shot==Shot.Glass&&anonymous)&&upperArm!=null&&forearm!=null)
        {
            upperArm.localRotation=armRest;
            forearm.localRotation=forearmRest;
            var arm=forearm.position-upperArm.position;
            if(arm.sqrMagnitude>.0001f)
            {
                float height=shot==Shot.Glass?Mathf.Lerp(.35f,1.35f,push):.14f;
                upperArm.rotation=Quaternion.FromToRotation(arm,Vector3.forward+Vector3.up*height)*upperArm.rotation;
            }
        }
        bool isHand=shot==Shot.Hand&&hand!=null;
        Vector3 front=subject.transform.forward;
        if(!humanSize())
        {
            var look=head.TransformDirection(headForward);
            front=Vector3.RotateTowards(front,look,(shot==Shot.Overhead?52:34)*Mathf.Deg2Rad,0);
        }
        Vector3 face=head.position+front*.075f-Vector3.up*.045f;
        Vector3 focus=isHand?hand.position+front*.055f:face;
        bool inverted=shot==Shot.Overhead;
        bool broad=shot is Shot.Corner or Shot.Crawl or Shot.Behind;
        float distance=isHand?Mathf.Lerp(.44f,.28f,push):broad?Mathf.Lerp(1.30f,.72f,push):
            Mathf.Lerp(shot==Shot.Face?.55f:.83f,shot==Shot.Face?.36f:.49f,push);
        if(shot==Shot.Dark&&anonymous)distance*=.72f;
        if(shot==Shot.Washer)distance*=.68f;
        if(shot==Shot.Camera)distance*=.80f;
        if(shot==Shot.Face&&!GameOptions.Current.reducedFlashing)
            distance+=Mathf.Sin(progress*25)*.023f*(1-progress);
        if(!humanSize())distance*=1.15f;
        float side=shot switch
        {
            Shot.Corner=>Mathf.Lerp(.56f,.08f,push),
            Shot.Elevator=>Mathf.Lerp(-.36f,-.03f,push),
            Shot.Washer=>.10f,
            Shot.Behind=>-.25f,
            Shot.Door=>Mathf.Lerp(-.30f,-.06f,push),
            Shot.Gallery=>Mathf.Lerp(.18f,.06f,push),
            Shot.Hand=>.04f,
            _=>.03f
        };
        float low=shot switch {Shot.Crawl=>.17f,Shot.Washer=>.19f,Shot.Overhead=>-.14f,Shot.Camera=>-.13f,_=>0};
        if(broad)focus-=Vector3.up*.19f;
        var from=focus+front*distance+Vector3.right*side-Vector3.up*low;
        studio.transform.SetPositionAndRotation(from,Quaternion.LookRotation(focus-from)*
            Quaternion.Euler(0,0,inverted?Mathf.Lerp(198,176,push):0));
        studio.fieldOfView=shot is Shot.Face or Shot.Dark?35:44;
        key.transform.position=face+front*.88f-Vector3.right*.40f+Vector3.up*.25f;
        edge.transform.position=face-front*.30f+Vector3.right*.60f+Vector3.up*.24f;
        float accessibility=GameOptions.Current.reducedFlashing?.70f:1;
        key.intensity=(anonymous?.62f:shot==Shot.Dark?.70f:1.21f)*strength*accessibility;
        edge.intensity=(anonymous?.45f:.65f)*strength*accessibility;
        RenderPipeline.SubmitRenderRequest(studio,new UniversalRenderPipeline.SingleCameraRequest{destination=frame});
        bool humanSize()=>anonymous||shot is Shot.Ito or Shot.Double or Shot.Reflection;
    }

    void Present(float progress)
    {
        bool onPhone=phoneOverlay!=null&&(!expand||progress<.38f);
        if(phoneOverlay!=null)phoneOverlay.enabled=onPhone;
        bool fill=full||expand;
        bool inScene=point.HasValue&&!fill&&!onPhone;
        overlay.enabled=!onPhone&&!inScene;
        worldOverlay.enabled=inScene;
        var surface=onPhone?phoneOverlay:inScene?worldOverlay:overlay;
        float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.74f,1,progress));
        var tint=new Color(1,1,1,Mathf.Min(1,fade*strength));
        if(entry.shot==Shot.Gallery)tint=new Color(.88f,.93f,1,tint.a);
        if(entry.shot==Shot.Monitor)tint=new Color(.77f,.86f,.79f,tint.a);
        surface.color=tint;
        if(onPhone)return;
        var rect=overlay.rectTransform;
        Vector2 screenPoint=point.HasValue?(Vector2)viewer.WorldToViewportPoint(point.Value):new Vector2(.50f,.50f);
        overlay.material=fill?fullComposite:composite;
        if(fill)
        {
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            overlay.uvRect=ToAspect();
            return;
        }
        float advance=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress*2.2f));
        if(entry.shot is Shot.Corner or Shot.Behind)screenPoint.x+=.32f*(1-advance);
        if(entry.shot==Shot.Overhead)screenPoint.y+=.44f*(1-advance);
        if(entry.shot==Shot.Washer)screenPoint.y-=.16f*(1-advance);
        float size=entry.shot switch {Shot.Monitor=>.27f,Shot.Mirror or Shot.Reflection=>.53f,Shot.Glass=>.52f,Shot.Hand=>.48f,_=>.82f};
        size*=Mathf.Lerp(.6f,1,advance);
        if(inScene)
        {
            var sight=point.Value-viewer.transform.position;
            if(Vector3.Dot(sight,viewer.transform.forward)<.18f){worldOverlay.enabled=false;return;}
            var world=worldOverlay.transform.parent;
            var shift=entry.shot switch
            {
                Shot.Elevator=>viewer.transform.right*Mathf.Lerp(-.19f,0,advance),
                Shot.Hand=>viewer.transform.right*Mathf.Lerp(-.11f,0,advance),
                Shot.Washer=>viewer.transform.up*Mathf.Lerp(-.21f,0,advance),
                _=>Vector3.zero
            };
            world.SetPositionAndRotation(point.Value+shift-sight.normalized*.035f,Quaternion.LookRotation(sight));
            float width=entry.shot switch
            {
                Shot.Monitor=>.31f,Shot.Mirror or Shot.Reflection=>.62f,Shot.Hand=>.64f,
                Shot.Washer=>.53f,Shot.Glass=>1.06f,_=>1.35f
            };
            world.localScale=Vector3.one*(width*Mathf.Lerp(.65f,1,advance)/640);
            return;
        }
        Vector2 half=new(size*.5f,size*.5f*Mathf.Max(1,viewer.aspect)/1.6f);
        rect.anchorMin=screenPoint-half;rect.anchorMax=screenPoint+half;
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        overlay.uvRect=new Rect(0,0,1,1);
    }

    Rect ToAspect()
    {
        float aspect=Screen.width/(float)Mathf.Max(1,Screen.height);
        float width=Mathf.Min(1,aspect/1.6f),height=Mathf.Min(1,1.6f/aspect);
        return new Rect((1-width)*.5f,(1-height)*.5f,width,height);
    }

    internal void Clear(bool stopSound=false)
    {
        if(stopSound&&impact!=null)impact.Stop();
        if(overlay!=null)overlay.enabled=false;
        if(worldOverlay!=null)worldOverlay.enabled=false;
        if(phoneOverlay!=null){phoneOverlay.enabled=false;Destroy(phoneOverlay.gameObject);}
        if(subject!=null){subject.SetActive(false);Destroy(subject);}
        if(stage!=null)stage.SetActive(false);
        phoneOverlay=null;phoneSurface=null;subject=null;entry=null;viewer=null;drew=false;
    }

    void OnDisable()=>Clear(stopSound:true);
    void OnDestroy()
    {
        if(studio!=null)studio.targetTexture=null;
        if(frame!=null){frame.Release();Destroy(frame);}
        if(silhouette!=null)Destroy(silhouette);
        if(hair!=null)Destroy(hair);
        if(composite!=null)Destroy(composite);
        if(fullComposite!=null)Destroy(fullComposite);
    }
}
