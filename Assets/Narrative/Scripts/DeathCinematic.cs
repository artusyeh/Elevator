using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DeathCinematic : IDisposable
{
    readonly DeathVariant variant;
    readonly bool finalCapture;
    readonly string attackMotion;
    readonly Vector3? attacker;
    readonly DeathCamera perspective;
    readonly InteractionScanner player;
    readonly AlleyStudy.AkiPlayerVisual actor;
    readonly Transform eye, root;
    readonly Vector3 origin, initialEye, forward, right;
    readonly Quaternion initialLook;
    readonly float initialFov;
    readonly RaycastHit[] hits=new RaycastHit[24];
    readonly Collider[] nearCamera=new Collider[12];
    readonly ElevatorController elevator;
    readonly ElevatorFloorDisplay[] cabinDisplays;
    readonly ApartmentMirror mirror;
    readonly (Light light,float intensity)[] lights;
    readonly (CctvChannel channel,bool failed)[] channels;
    readonly AudioSource effects, texture;
    readonly HorrorScore score;
    readonly Text timestamp;
    readonly RawImage staticLayer;
    readonly Texture2D interference;
    readonly float startingGap;
    readonly MaterialPropertyBlock mirrorOriginal,mirrorEffect;
    readonly GameObject replacement;
    readonly Animator replacementRig;
    readonly SkinnedMeshRenderer[] originalBody;
    readonly bool[] originalVisibility;
    readonly Transform mirrorHead,mirrorChest,mirrorArm,mirrorElbow;
    readonly Quaternion stillHead,stillChest,stillArm,stillElbow;
    readonly Transform shadow;
    readonly Material shadowMaterial;
    readonly AnimationClip skeletalClip,releaseClip;
    readonly Vector3 contactHeading;
    readonly Transform rail;
    readonly AudioSource breath;
    bool gasped,exhaled,landed;
    readonly Vector3 stairDirection,officeImpact;
    readonly Light silhouetteLight;
    Transform rushShadow,upperPresence;
    Material rushMaterial;
    Vector3 rushStart,upperStart;
    Vector3 rushNormal;
    HasshakuPlacement entityPlacement;
    Animator entityAnimator;
    HasshakuMotion entityMotion;
    HallwayEntity cabinAttacker;
    AnimationClip entityBend,entityStep;
    Vector3 entityArrival;
    (Renderer renderer,bool hidden)[] replacedEntity;
    Transform entityHead,entityChest;
    Renderer entityHat;
    Transform[] entityJoints;
    Quaternion[] entityApproachPose;
    float groundHeight;
    Transform impactStain;
    Material stainMaterial;
    ParticleSystem blood;
    Material bloodMaterial;
    float progress;
    bool impacted, disposed, hidingOriginal, cameraSet, firstContact, secondContact;
    Vector3 bodyPosition, cameraPosition, fixedPosition, fixedFocus;

    internal DeathCinematic(StoryDirector story,InteractionScanner player,AlleyStudy.AkiPlayerVisual actor,
        DeathVariant variant,DeathCamera perspective,Transform overlay,string attackMotion=null,Vector3? attacker=null)
    {
        this.variant=variant;
        finalCapture=variant.id=="H01"&&story.state?.night==7;
        this.attackMotion=attackMotion??(variant.id=="H01"?"CaptureAttack":null);
        this.attacker=attacker;
        this.perspective=perspective;
        this.player=player;
        this.actor=actor;
        eye=player.eyes.transform;
        initialEye=eye.position;
        initialLook=eye.rotation;
        initialFov=player.eyes.fieldOfView;
        origin=actor?.CinematicRig!=null?actor.CinematicRig.position:player.transform.position;

        elevator=story.Binding("lift")?.elevator;
        bool inLift=elevator!=null&&elevator.IsInside(player.transform);
        if(!inLift)elevator=null;
        if(inLift&&variant.id=="E04")cabinDisplays=elevator.cabin.GetComponentsInChildren<ElevatorFloorDisplay>(true);
        if(variant.mirror&&inLift)mirror=elevator.cabin.GetComponentInChildren<ApartmentMirror>(true);
        var direction=mirror!=null?mirror.transform.position-origin:variant.id=="A02"?Vector3.forward:eye.forward;
        if(variant.locations==DeathLocation.Stairs)
        {
            var stairPoint=new Vector3(-3.05f,-2.78f,12.42f);
            if(Vector3.Distance(stairPoint,origin)>.5f)direction=stairPoint-origin;
        }
        forward=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
        if(forward.sqrMagnitude<.01f)forward=player.transform.forward;
        right=Vector3.Cross(Vector3.up,forward);
        stairDirection=variant.id=="S01"?FindStairDirection():forward;
        officeImpact=variant.id=="O02"?FindOfficeImpact():Vector3.zero;
        var landing=DeathVariants.FallClip(variant.id,this.attackMotion);
        contactHeading=player.transform.forward;
        if(inLift&&variant.id is "E01" or "E03" or "E04")
        {
            contactHeading=-elevator.cabin.forward;
            rail=Array.Find(elevator.cabin.GetComponentsInChildren<Transform>(),t=>t.name=="Rear Handrail");
        }
        else
        {
            // A tucked fall travels to the actor's right, a full fall along the spine.
            bool longFall=landing is "Hit Back" or "Low Lunge" or "Dragged" or "From Behind" or "Overhead";
            var check=origin+Vector3.up*.35f;
            if(longFall&&(Space(forward)<.84f||Space(-forward)<.78f))
            {
                landing="Fold";
                longFall=false;
            }
            if(!longFall)
            {
                float best=-1;
                foreach(var aim in new[]{forward,right,-right,-forward})
                {
                    var side=Vector3.Cross(Vector3.up,aim);
                    var room=Mathf.Min(.89f,Space(side))+Mathf.Min(.61f,Space(aim));
                    if(room>best+.04f){contactHeading=aim;best=room;}
                }
            }
            float Space(Vector3 d)=>Vector3.Distance(check,Clear(check,check+d,.18f));
        }
        var fall=Resources.Load<AnimationClip>("Narrative/Deaths/Aki "+landing);
        if(!string.IsNullOrEmpty(variant.skeletalClip))skeletalClip=Resources.Load<AnimationClip>(variant.skeletalClip);
        if(skeletalClip!=null)releaseClip=fall;
        else if(!variant.reserved&&!variant.needsReview)skeletalClip=fall;
        root=new GameObject("Death sequence · "+variant.id).transform;
        root.position=origin;
        bodyPosition=origin;
        groundHeight=origin.y;
        cameraPosition=initialEye;
        startingGap=elevator!=null?elevator.DoorAmount:0;
        lights=variant.cutLights?UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
            .Where(light=>light.enabled&&light.type!=LightType.Directional&&
                (inLift?light.transform.IsChildOf(elevator.cabin):(light.transform.position-origin).sqrMagnitude<16))
            .Select(light=>(light,light.intensity)).ToArray():Array.Empty<(Light,float)>();

        effects=NewSound("Impact",true,"Effects");
        texture=NewSound("Pressure",false,"Effects");
        breath=NewSound("Interrupted breath",false,"Dialogue");
        texture.clip=variant.texture!=null?variant.texture:Load(variant.textureResource);
        if(texture.clip!=null){texture.loop=true;texture.volume=.21f;texture.Play();}
        if(variant.entityScore)
        {
            score=root.gameObject.AddComponent<HorrorScore>();
            score.BindAlley(UnityEngine.Object.FindFirstObjectByType<AlleySoundscape>());
            score.Begin(new HorrorScore.Cue {
                drone=Load(variant.id=="A01"?"Audio/Entity/Weight":"Audio/Entity/Weight Close"),
                texture=Load("Audio/Entity/Texture"),pulses=Load("Audio/Entity/Pulses"),
                volume=finalCapture?.45f:variant.id=="A01"?.48f:variant.id=="C02"?.43f:.54f,fadeIn=.46f,ambientGain=.07f,intensity=.98f
            });
            score.SetProximity(1);
        }
        if(inLift&&variant.id=="E01"&&attackMotion=="ElevatorIntrusion")
        {
            cabinAttacker=UnityEngine.Object.FindObjectsByType<HallwayEntity>(FindObjectsSortMode.None)
                .FirstOrDefault(e=>e.CabinCapture);
            if(cabinAttacker==null)
                cabinAttacker=HallwayEntity.Spawn(root,elevator.cabin.TransformPoint(new Vector3(0,.04f,.22f)),elevator.cabin.forward);
            else cabinAttacker.transform.SetParent(root,true);
        }
        else if(variant.id is "A01" or "C02" or "H01"||attackMotion!=null)StageEntity();
        if(variant.id is "C01" or "C03" or "C04" or "C05" or "E02" or "G05" or "O03")StageShadowShape();
        if(variant.id is "A01" or "A02" or "E01" or "E02" or "E03" or "E04" or "S01" or "S02" or "S03" or "C01" or "C02" or "C03" or "C05" or "G04" or "G05" or "O01" or "O02" or "O03" or "O04")
        {
            var rim=new GameObject("Cinematic bounce");
            rim.transform.SetParent(root,false);
            silhouetteLight=rim.AddComponent<Light>();
            silhouetteLight.type=LightType.Point;
            silhouetteLight.color=variant.id is "E01" or "A01"?new Color(1,.72f,.54f):new Color(.61f,.73f,.64f);
            silhouetteLight.range=variant.locations==DeathLocation.Stairs||variant.id is "A01" or "A02"?2.1f:1.5f;
            silhouetteLight.intensity=0;
        }

        if(perspective==DeathCamera.Surveillance)
        {
            var cctv=UnityEngine.Object.FindFirstObjectByType<CctvSystem>();
            channels=cctv!=null?cctv.channels.Where(channel=>channel!=null)
                .Select(channel=>(channel,channel.scriptedSignalLoss)).ToArray():null;
            var label=PresentationUI.Rect("Surveillance timestamp",overlay,Vector2.up,Vector2.up,
                new Vector2(192,-75),new Vector2(288,66));
            timestamp=PresentationUI.Text(label,GameTypography.Current?.medium,"CAM 04   REC",27,
                new Color(.76f,.79f,.75f));
            staticLayer=PresentationUI.Ink(PresentationUI.Fill("Surveillance interruption",overlay),null,Color.clear);
            interference=MakeStatic();
            staticLayer.texture=interference;
        }
        if(mirror!=null&&actor?.CinematicRig!=null)
        {
            mirrorOriginal=new MaterialPropertyBlock();
            mirrorEffect=new MaterialPropertyBlock();
            mirror.mirrorSurface.GetPropertyBlock(mirrorOriginal);
            mirror.mirrorSurface.GetPropertyBlock(mirrorEffect);
            replacement=UnityEngine.Object.Instantiate(actor.CinematicRig.gameObject,root);
            replacement.name="Independent mirror reflection";
            replacementRig=replacement.GetComponentInChildren<Animator>();
            if(replacementRig!=null)
            {
                mirrorHead=replacementRig.GetBoneTransform(HumanBodyBones.Head);
                mirrorChest=replacementRig.GetBoneTransform(HumanBodyBones.Chest);
                mirrorArm=replacementRig.GetBoneTransform(HumanBodyBones.RightUpperArm);
                mirrorElbow=replacementRig.GetBoneTransform(HumanBodyBones.RightLowerArm);
                if(mirrorHead!=null)stillHead=mirrorHead.localRotation;
                if(mirrorChest!=null)stillChest=mirrorChest.localRotation;
                if(mirrorArm!=null)stillArm=mirrorArm.localRotation;
                if(mirrorElbow!=null)stillElbow=mirrorElbow.localRotation;
                replacementRig.enabled=false;
            }
            foreach(var part in replacement.GetComponentsInChildren<SkinnedMeshRenderer>())
                part.forceRenderingOff=part.name.StartsWith("Aki_FirstPerson",StringComparison.Ordinal);
            originalBody=actor.CinematicRig.GetComponentsInChildren<SkinnedMeshRenderer>();
            originalVisibility=originalBody.Select(part=>part.forceRenderingOff).ToArray();
            replacement.SetActive(false);
        }
        if(variant.shadow)
        {
            var mesh=SurfacePatch("Detached shadow");
            shadow=mesh.transform;
            shadowMaterial=mesh.GetComponent<MeshRenderer>().sharedMaterial;
        }
    }

    void StageShadowShape()
    {
        var patch=SurfacePatch("Cinematic shadow surge");
        rushShadow=patch.transform;
        rushMaterial=patch.GetComponent<MeshRenderer>().sharedMaterial;
        if(rushMaterial!=null)rushMaterial.SetColor("_Tint",new Color(.003f,.006f,.006f,.98f));
        if(variant.id is "C01" or "C03" or "G05" or "O03")
        {
            var approach=variant.id=="O03"?-forward:forward;
            rushNormal=approach;
            rushStart=Clear(initialEye,initialEye+(approach-right*.21f)*1.48f,.15f)-Vector3.up*.34f;
        }
        else
        {
            var direction=variant.id=="C04"?right:variant.id=="E02"?Vector3.up:forward;
            var start=origin+Vector3.up*(variant.id=="E02"?1.46f:1.05f);
            if(Physics.Raycast(start,direction,out var hit,2.6f,~0,QueryTriggerInteraction.Ignore)&&!hit.transform.IsChildOf(player.transform))
            {
                rushStart=hit.point+hit.normal*.035f;
                rushNormal=hit.normal;
            }
            else {rushStart=start+direction*1.15f;rushNormal=-direction;}
        }
        rushShadow.gameObject.SetActive(false);
    }

    void StageEntity()
    {
        var media=Resources.Load<NightThreeAssets>("Night 3/Media");
        var model=media?.figure;
        if(model==null)return;
        bool outdoors=variant.id=="A01"||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley";
        var previous=GameObject.Find(variant.id=="A01"?"Hasshaku-sama · Night III":"Hasshaku-sama · obscured appearance");
        if(previous!=null&&(previous.transform.position-origin).sqrMagnitude<36)
        {
            replacedEntity=previous.GetComponentsInChildren<Renderer>(true).Select(mesh=>(mesh,mesh.forceRenderingOff)).ToArray();
            foreach(var mesh in replacedEntity)mesh.renderer.forceRenderingOff=true;
        }
        var entity=UnityEngine.Object.Instantiate(model,root);
        media.FitCloseHair(entity);
        entity.name="Death apparition · "+variant.id;
        upperPresence=entity.transform;
        var direction=outdoors&&variant.id=="A01"?Vector3.right:variant.id=="H01"?-forward:forward;
        if(attackMotion=="WallInterception")direction=right;
        if(attacker is { } threat)
        {
            var bearing=Vector3.ProjectOnPlane(threat-origin,Vector3.up);
            if(bearing.sqrMagnitude>.035f)direction=bearing.normalized;
        }
        var side=Vector3.Cross(Vector3.up,direction);
        var clearance=origin+Vector3.up*(outdoors?1.05f:.75f);
        float reach=variant.id=="A01"?5.30f:outdoors?2.42f:variant.id=="H01"?1.92f:1.08f;
        var offset=direction*reach+side*(outdoors?.18f:.29f);
        var approach=Clear(clearance,clearance+offset,outdoors?.43f:.32f)-clearance;
        if(variant.id=="A01"&&approach.sqrMagnitude<3.8f*3.8f)
        {
            var otherEnd=Clear(clearance,clearance-direction*reach,outdoors?.43f:.32f)-clearance;
            if(otherEnd.sqrMagnitude>approach.sqrMagnitude)approach=otherEnd;
        }
        upperStart=origin+approach;
        entityArrival=variant.id=="A01"?origin+approach.normalized*Mathf.Min(1.12f,approach.magnitude):
            Vector3.Lerp(upperStart,origin,outdoors?.34f:.22f);
        if(variant.id=="H01"&&approach.sqrMagnitude>.31f*.31f)
            entityArrival=origin+approach.normalized*Mathf.Min(1.53f,approach.magnitude);
        direction=approach.sqrMagnitude>.05f?approach.normalized:direction;
        upperPresence.SetPositionAndRotation(upperStart,Quaternion.LookRotation(-direction));
        foreach(var collider in entity.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        entityPlacement=HasshakuPlacement.Fit(entity,outdoors?HasshakuPlacement.OutdoorHeight:HasshakuPlacement.IndoorHeight);
        var colorBlock=new MaterialPropertyBlock();
        foreach(var renderer in entity.GetComponentsInChildren<Renderer>(true))
        {
            var material=renderer.sharedMaterial;
            if(!renderer.enabled||material==null||!material.HasProperty("_BaseColor"))continue;
            colorBlock.Clear();
            renderer.GetPropertyBlock(colorBlock);
            var shade=material.GetColor("_BaseColor");
            bool hair=renderer.name.StartsWith("Hair",StringComparison.Ordinal);
            float attenuation=hair?.16f:.52f;
            colorBlock.SetColor("_BaseColor",new Color(shade.r*attenuation,shade.g*attenuation,shade.b*attenuation,shade.a));
            if(attackMotion!=null)
            {
                colorBlock.SetColor("_EmissionColor",Color.black);
                if(hair||renderer.name=="Body")
                {
                    colorBlock.SetColor("_SpecColor",new Color(.03f,.03f,.03f,1));
                    colorBlock.SetFloat("_Smoothness",.15f);
                }
            }
            renderer.SetPropertyBlock(colorBlock);
        }
        entityAnimator=entity.GetComponentInChildren<Animator>();
        if(entityAnimator!=null)
        {
            entityAnimator.enabled=false;
            if(attackMotion!=null)entityMotion=new HasshakuMotion(entityAnimator,null);
            var clips=entityAnimator.runtimeAnimatorController?.animationClips;
            entityBend=clips?.FirstOrDefault(item=>item.name=="BendDown");
            if(outdoors)entityStep=clips?.FirstOrDefault(item=>item.name=="SlowWalk");
            if(entityBend!=null)entityBend.SampleAnimation(entityAnimator.gameObject,entityBend.length*(outdoors?.27f:.91f));
            var joints=entityAnimator.GetComponentsInChildren<Transform>(true);
            entityHead=Array.Find(joints,joint=>joint.name=="DEF_Head");
            entityHat=Array.Find(entity.GetComponentsInChildren<Renderer>(true),item=>item.name=="Hat");
            entityChest=Array.Find(joints,joint=>joint.name=="DEF_Chest");
            entityJoints=Array.FindAll(joints,joint=>joint.name.StartsWith("DEF_",StringComparison.Ordinal));
        }
        entityPlacement.Place(upperStart,outdoors);
        entity.SetActive(false);
    }

    Vector3 FindStairDirection()
    {
        var direction=forward;
        float best=-.04f;
        foreach(var candidate in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right})
        {
            var from=origin+Vector3.up*.65f;
            var probe=Clear(from,from+candidate*.89f,.20f);
            if((probe-from).sqrMagnitude<.27f)continue;
            float drop=origin.y-ReadFloor(probe,origin.y);
            if(drop>best&&drop<.90f){direction=candidate;best=drop;}
        }
        return direction;
    }

    Vector3 FindOfficeImpact()
    {
        var from=origin+Vector3.up*.94f;
        var best=Vector3.zero;
        float closest=1.65f;
        foreach(var direction in new[]{right,forward,-right,-forward})
        {
            float reach=Vector3.Distance(from,Clear(from,from+direction*1.65f,.26f));
            if(reach<.19f||reach>=closest)continue;
            closest=reach;
            best=direction*Mathf.Min(.66f,reach);
        }
        return best;
    }

    float ReadFloor(Vector3 from,float fallback)
    {
        float nearest=2.45f;
        float height=fallback;
        int count=Physics.RaycastNonAlloc(from,Vector3.down,hits,nearest,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];
            if(hit.collider==null||hit.collider.transform.IsChildOf(player.transform)||hit.normal.y<.62f||hit.distance>=nearest)continue;
            height=hit.point.y;
            nearest=hit.distance;
        }
        return height;
    }

    internal void Animate(float time,bool animateActor=true)
    {
        progress=time;
        var frame=variant.Sample(time);
        var displacement=right*frame.offset.x+forward*frame.offset.z;
        if(variant.id=="S01")
        {
            float travel=Mathf.Max(0,frame.offset.z)*.72f;
            var probe=origin+Vector3.up*.55f;
            var space=Clear(probe,probe+stairDirection*(travel+.84f),.19f);
            displacement=stairDirection*Mathf.Min(travel,Mathf.Max(0,Vector3.Distance(space,probe)-.84f));
        }
        if(variant.id=="E03")displacement=Vector3.ClampMagnitude(displacement,.13f);
        bool cabinFall=elevator!=null&&skeletalClip!=null;
        if(cabinFall)
        {
            var cabin=elevator.cabin;
            var start=cabin.InverseTransformPoint(origin);
            float railDepth=rail!=null?cabin.InverseTransformPoint(rail.position).z:1.48f;
            float back=Mathf.SmoothStep(0,1,Mathf.InverseLerp(variant.mirror?.44f:.025f,variant.mirror?.66f:.29f,time));
            var mark=new Vector3(Mathf.Lerp(start.x,.28f,back),start.y,
                Mathf.Lerp(start.z,railDepth-.202f,back)-.125f*Mathf.InverseLerp(.52f,.78f,time));
            displacement=Vector3.ProjectOnPlane(cabin.TransformPoint(mark)-origin,Vector3.up);
        }
        if(variant.id is "C01" or "C02" or "H01")displacement=Vector3.ClampMagnitude(displacement,.19f);
        if(variant.id=="O02")
            displacement=officeImpact*(Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.54f,time))-.38f*Mathf.InverseLerp(.57f,.86f,time));
        var horizontal=Clear(origin+Vector3.up*.52f,origin+Vector3.up*.52f+displacement,.28f)-origin-Vector3.up*.52f;
        if(variant.id=="O02")
        {
            var shoulderHeight=origin+Vector3.up*(.91f+Mathf.Max(0,frame.offset.y));
            var deskClearance=Clear(shoulderHeight,shoulderHeight+horizontal,.37f)-shoulderHeight;
            if(deskClearance.sqrMagnitude<horizontal.sqrMagnitude)horizontal=deskClearance;
        }
        float floor=origin.y;
        if(variant.locations==DeathLocation.Stairs)
        {
            var test=origin+horizontal+Vector3.up*(variant.id=="S02"?.78f:.40f);
            float height=ReadFloor(test,origin.y);
            if(variant.id=="S01")height=Mathf.MoveTowards(groundHeight,height,Time.unscaledDeltaTime*1.7f);
            floor=variant.id=="S02"?Mathf.Clamp(height,origin.y-.42f,origin.y+.62f):Mathf.Min(origin.y,height);
        }
        groundHeight=floor;
        float release=releaseClip!=null?Mathf.InverseLerp(.70f,.90f,time):0;
        float rise=skeletalClip==null?frame.offset.y:Mathf.Max(0,frame.offset.y)*(1-release);
        if(variant.id=="A01")rise*=1-Mathf.InverseLerp(.64f,.865f,time);
        if(cabinFall)rise=0;
        if(variant.id=="E02"&&perspective==DeathCamera.FirstPerson)rise=Mathf.Min(rise,.09f);
        if(variant.id is "C02" or "H01")rise=Mathf.Min(rise,.08f);
        if(rise>0)
        {
            var headAt=origin+horizontal+Vector3.up*1.52f;
            rise=Mathf.Max(0,Clear(headAt,headAt+Vector3.up*rise,.17f).y-headAt.y);
        }
        var offset=horizontal+Vector3.up*(floor-origin.y+rise);
        bodyPosition=origin+offset;
        bool external=perspective!=DeathCamera.FirstPerson;
        bool floorContact=variant.id is not ("S03" or "C04" or "C05")&&rise<=.04f;
        Vector3? braceAt=frame.brace>.001f?new Vector3(bodyPosition.x,floor+.065f,bodyPosition.z)+forward*.31f+right*.23f:null;
        if(skeletalClip!=null)
        {
            frame.rotation=new Vector3(0,Vector3.SignedAngle(player.transform.forward,contactHeading,Vector3.up)*
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.36f,time)),0);
            braceAt=null;
            if(cabinFall&&variant.id=="E01"&&rail!=null)
            {
                var p=elevator.cabin.InverseTransformPoint(rail.position);
                p.x=-.09f;p.y+=.034f;p.z-=.079f;
                braceAt=elevator.cabin.TransformPoint(p);
                frame.brace=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,.32f,time))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.445f,.535f,time)));
            }
            if(variant.id=="O02"&&officeImpact.sqrMagnitude>.01f)
            {
                var reach=origin+Vector3.up*.93f;
                var touch=Clear(reach,reach+officeImpact.normalized*.84f,.048f);
                if(Vector3.Distance(reach,touch)<.81f)
                {
                    braceAt=touch;
                    frame.brace=Mathf.InverseLerp(.26f,.43f,time)*(1-Mathf.InverseLerp(.51f,.62f,time));
                }
            }
        }
        float clipTime=variant.id=="A01"&&time>.46f?Mathf.Lerp(.36f,1,Mathf.InverseLerp(.67f,.91f,time)):
            variant.id=="A01"?time*.78f:time;
        if(animateActor)actor?.SetKeyedDeath(frame,offset,external,floor,floorContact,braceAt,skeletalClip,clipTime,releaseClip,release);

        if(cabinAttacker!=null&&elevator!=null)
        {
            float lunge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.24f,time))*(1-Mathf.InverseLerp(.32f,.65f,time));
            if(cabinAttacker.CabinCapture)lunge=1-Mathf.InverseLerp(.28f,.62f,time);
            cabinAttacker.CabinPose(elevator.cabin,cabinAttacker.Floor,actor!=null?actor.CinematicChest:eye.position,
                Time.unscaledDeltaTime,1,lunge,0);
        }
        if(variant.elevatorDoors&&elevator!=null)
        {
            float doors=variant.id=="E01"?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.64f,time)):
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.63f,time));
            elevator.SetCinematicDoors(cabinAttacker!=null?startingGap:Mathf.Lerp(startingGap,0,doors));
        }
        if(cabinDisplays!=null)
        {
            int displayedFloor=Mathf.Max(0,elevator.DisplayedFloor-Mathf.FloorToInt(Mathf.InverseLerp(.26f,.79f,time)*8));
            foreach(var display in cabinDisplays)if(display!=null)display.Show(displayedFloor,-1);
        }
        if(lights.Length>0)
        {
            float cue=Mathf.InverseLerp(variant.id is "E01" or "O01"?.50f:.32f,.88f,time);
            float flicker=GameOptions.Current.reducedFlashing?1:1-.29f*Mathf.Pow(Mathf.Sin(time*63),6)*cue;
            foreach(var state in lights)
                if(state.light!=null)state.light.intensity=state.intensity*Mathf.Lerp(1,variant.id=="O01"?.20f:.06f,cue)*flicker;
        }
        AnimatePresence(time);
        if(shadow!=null)
        {
            float sweep=variant.id=="G04"?Mathf.Sin(time*7.5f)*.65f:Mathf.Lerp(-.7f,.18f,time);
            var center=origin+horizontal*.24f+right*sweep;
            if(Physics.Raycast(center+Vector3.up*.70f,Vector3.down,out var surface,1.55f,~0,QueryTriggerInteraction.Ignore)&&
                surface.normal.y>.53f)
            {
                shadow.gameObject.SetActive(true);
                shadow.position=surface.point+surface.normal*.009f;
                shadow.rotation=Quaternion.FromToRotation(Vector3.up,surface.normal)*Quaternion.LookRotation(forward);
                float scale=Mathf.Lerp(.38f,1.9f,Mathf.SmoothStep(0,1,time));
                shadow.localScale=new Vector3(scale,.6f,scale*(variant.id=="G04"?2.45f:1.7f));
                shadow.GetComponent<MeshRenderer>().enabled=time>.07f;
            }
            else shadow.gameObject.SetActive(false);
        }
        if(replacement!=null)AnimateMirror(time);
        if(timestamp!=null)
        {
            timestamp.text=time>.67f?"CAM 04   02:13":"CAM 04   REC";
            staticLayer.uvRect=new Rect(0,Mathf.Repeat(time*5.2f,1),1,1);
            float cut=Mathf.InverseLerp(.80f,.96f,time);
            staticLayer.color=new Color(.48f,.55f,.54f,Mathf.Lerp(.03f,.65f,cut*cut));
            if(channels!=null&&time>.57f)foreach(var item in channels)
                if(item.channel!=null)item.channel.scriptedSignalLoss=true;
        }
        if(!impacted&&time>=variant.impactAt)
        {
            impacted=true;
            effects.transform.position=bodyPosition+Vector3.up*.82f;
            var clip=variant.impact!=null?variant.impact:Load(variant.impactResource);
            if(clip!=null)effects.PlayOneShot(clip,finalCapture?.49f:variant.id is "A01" or "C02" or "H01"?.64f:.72f);
            if(variant.blood)
            {
                EmitBlood();
                PlaceImpactStain(effects.transform.position);
            }
        }
        PlayContactBeats(time);
    }

    void AnimatePresence(float time)
    {
        if(rushShadow!=null&&(variant.id is "C01" or "C03" or "G05" or "O03"))
        {
            float wake=variant.id=="C01"?.10f:.26f;
            float rush=Mathf.SmoothStep(0,1,Mathf.InverseLerp(wake,.56f,time));
            rushShadow.gameObject.SetActive(time>wake&&time<.81f);
            rushShadow.position=rushStart-rushNormal*(.55f*rush)-right*(.15f*rush);
            rushShadow.rotation=Quaternion.LookRotation(Vector3.up,rushNormal);
            rushShadow.localScale=new Vector3(Mathf.Lerp(.16f,.55f,rush),1,Mathf.Lerp(.70f,1.32f,rush));
        }
        else if(rushShadow!=null)
        {
            float spread=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.69f,time));
            rushShadow.gameObject.SetActive(time>.13f);
            bool overhead=variant.id=="E02";
            rushShadow.position=rushStart+rushNormal*(overhead?.34f*spread:.012f);
            rushShadow.rotation=overhead?Quaternion.FromToRotation(Vector3.up,rushNormal):Quaternion.LookRotation(Vector3.up,rushNormal);
            rushShadow.localScale=new Vector3(Mathf.Lerp(.085f,overhead?.63f:.51f,spread),1,Mathf.Lerp(.17f,overhead?.61f:1.07f,spread));
        }
        if(upperPresence!=null)
        {
            float revealAt=variant.id=="A01"?.04f:.12f;
            upperPresence.gameObject.SetActive(time>revealAt);
            float step=variant.id=="A01"?
                .62f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(revealAt,.59f,time))+
                .38f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f,.79f,time)):
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(revealAt,.58f,time));
            if(variant.id=="H01")
                step=.22f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,variant.impactAt-.09f,time))+
                    .78f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(variant.impactAt-.09f,variant.impactAt,time));
            float lean=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,variant.impactAt,time));
            bool outdoors=variant.id=="A01"||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Alley";
            if(entityMotion!=null)
            {
                float poseTime=Mathf.InverseLerp(revealAt,Mathf.Min(.83f,variant.impactAt+.14f),time);
                if(variant.id=="H01")
                {
                    float strike=variant.impactAt-.09f;
                    poseTime=time<strike?.39f*Mathf.InverseLerp(revealAt,strike,time):
                        time<variant.impactAt?Mathf.Lerp(.39f,.64f,Mathf.InverseLerp(strike,variant.impactAt,time)):
                        Mathf.Lerp(.64f,1,Mathf.InverseLerp(variant.impactAt,.90f,time));
                }
                if(attackMotion=="CeilingDrop"&&time<.20f)
                    entityMotion.Sample("CeilingCrawl",Time.unscaledDeltaTime,loop:true,position:poseTime);
                else entityMotion.Sample(attackMotion,Time.unscaledDeltaTime,position:poseTime);
            }
            else if(entityStep!=null&&time<.37f)
                entityStep.SampleAnimation(entityAnimator.gameObject,entityStep.length*Mathf.Lerp(.08f,.62f,step));
            else if(entityBend!=null)
            {
                if(entityStep!=null&&entityApproachPose==null)
                    entityApproachPose=Array.ConvertAll(entityJoints,joint=>joint.localRotation);
                entityBend.SampleAnimation(entityAnimator.gameObject,entityBend.length*(outdoors?Mathf.Lerp(.18f,.94f,lean):Mathf.Lerp(.87f,.99f,lean)));
                if(entityApproachPose!=null&&time<.55f)
                    for(int i=0;i<entityJoints.Length;i++)entityJoints[i].localRotation=Quaternion.Slerp(entityApproachPose[i],entityJoints[i].localRotation,
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.37f,.55f,time)));
            }
            var mark=Vector3.Lerp(upperStart,entityArrival,step);
            if(attackMotion=="CeilingDrop"&&entityMotion!=null&&
                Physics.Raycast(mark+Vector3.up*.8f,Vector3.up,out var roof,2.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                float inverted=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,variant.impactAt+.045f,time));
                var heading=upperPresence.forward;
                var axis=Quaternion.AngleAxis(180*inverted,heading)*Vector3.up;
                var pivot=Vector3.Lerp(mark,roof.point-Vector3.up*.06f,inverted)-axis*(Mathf.Sin(inverted*Mathf.PI)*.72f);
                upperPresence.rotation=Quaternion.LookRotation(heading,axis);
                entityPlacement.PlaceOnSurface(pivot,axis);
                if(inverted>.98f)entityMotion.SurfaceContacts(true,upperPresence);
                else entityMotion.FitTransfer(mark,heading,entityHat);
                entityMotion.KeepFeetBelowCeiling(mark);
            }
            else
            {
                if(attackMotion=="OverheadGrab"&&Physics.Raycast(mark+Vector3.up*.8f,Vector3.up,out var top,2.4f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    mark.y+=Mathf.Max(0,top.point.y-mark.y-1.43f)*(1-step);
                if(entityMotion==null)entityPlacement.Place(mark,outdoors);
                else entityPlacement.PlaceOnSurface(mark,Vector3.up);
            }
            if(!outdoors&&attackMotion!="CeilingDrop"&&entityHead!=null&&entityChest!=null&&Physics.Raycast(upperPresence.position+Vector3.up*.95f,Vector3.up,
                out var ceiling,1.85f,~0,QueryTriggerInteraction.Ignore)&&ceiling.collider!=null&&!ceiling.transform.IsChildOf(player.transform))
            {
                float intrusion=entityHead.position.y+.17f-ceiling.point.y;
                if(intrusion>0)entityChest.rotation=Quaternion.AngleAxis(Mathf.Clamp(intrusion*120,0,38),upperPresence.right)*entityChest.rotation;
            }
        }
        if(silhouetteLight==null)return;
        if(variant.id=="E03"&&replacement!=null)
        {
            silhouetteLight.enabled=false;
            silhouetteLight.range=.95f;
            silhouetteLight.transform.position=replacement.transform.position+forward*.47f+right*.22f+Vector3.up*1.71f;
            silhouetteLight.intensity=1.8f*Mathf.SmoothStep(.29f,1,Mathf.InverseLerp(.15f,.58f,time));
            return;
        }
        if(variant.id=="C01")
        {
            silhouetteLight.transform.position=Clear(rushStart,rushStart+forward*.53f+Vector3.up*.23f,.09f);
            silhouetteLight.intensity=.55f*Mathf.InverseLerp(.10f,.27f,time)*(1-Mathf.InverseLerp(.40f,.59f,time));
            return;
        }
        if(variant.id=="C03"&&rushShadow!=null)
        {
            var surface=rushStart+rushNormal*.12f;
            silhouetteLight.transform.position=Clear(surface,surface+rushNormal*.50f+right*.36f+Vector3.up*.27f,.08f);
            silhouetteLight.range=1.58f;
            silhouetteLight.intensity=.83f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,.38f,time))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.59f,.79f,time)));
            return;
        }
        var target=upperPresence!=null&&(variant.id is "A01" or "C02")?
            EntityFocus():bodyPosition+Vector3.up*.98f;
        silhouetteLight.transform.position=target-right*.58f+forward*(variant.id=="S02"?.63f:-.35f)+Vector3.up*.30f;
        if(variant.id=="A01")silhouetteLight.range=2.65f;
        float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.32f,time));
        float finish=1-Mathf.InverseLerp(.87f,.96f,time);
        float visibility=variant.id is "A01" or "A02"?1.75f:variant.locations==DeathLocation.Stairs?1.53f:variant.id=="C02"?.60f:.97f;
        silhouetteLight.intensity=reveal*finish*visibility;
    }

    Vector3 EntityFocus()
    {
        var center=upperPresence.position+Vector3.up*(variant.id=="A01"?2.70f:1.74f);
        return entityHead!=null?Vector3.Lerp(center,entityHead.position,.63f):center;
    }

    void PlayContactBeats(float time)
    {
        if(skeletalClip!=null)
        {
            float hit=variant.id switch{"C01"=>.58f,"G02"=>.43f,"A01" or "G04" or "G03"=>.85f,_=>.79f};
            if(!gasped&&time>=(variant.id=="C01"?.065f:variant.mirror?.48f:.14f))
            {
                gasped=true;
                var gasp=Load(variant.id is "E01" or "C01" or "H01"?"Audio/Aki Reactions/Sharp Gasp 2":"Audio/Aki Reactions/Gasp 1");
                if(gasp!=null)breath.PlayOneShot(gasp,.42f);
            }
            if(!exhaled&&time>=(variant.id=="E01"?.53f:hit-.05f))
            {
                exhaled=true;
                var air=Load("Audio/Aki Reactions/Breath 2");
                if(air!=null)breath.PlayOneShot(air,.24f);
            }
            if(!landed&&time>=hit)
            {
                landed=true;
                var fall=Load("Audio/Extinguisher Floor Impact");
                effects.transform.position=bodyPosition+Vector3.up*.15f;
                if(fall!=null)effects.PlayOneShot(fall,.39f);
            }
            float tail=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.83f,.975f,time));
            texture.volume=.21f*tail;effects.volume=tail;breath.volume=tail;
        }
        if(variant.id is not ("E01" or "S01" or "G02" or "G04" or "E04"))return;
        float first=variant.id=="E01"?.31f:.21f;
        float second=variant.id=="E01"?.57f:variant.id=="S01"?.59f:.52f;
        if(!firstContact&&time>=first)
        {
            firstContact=true;
            effects.transform.position=bodyPosition+Vector3.up*.53f;
            var clip=Load(variant.id is "E01" or "E04"?"Audio/Metal Stinger":"Audio/Extinguisher Floor Impact");
            if(clip!=null)effects.PlayOneShot(clip,.32f);
        }
        if(!secondContact&&time>=second)
        {
            secondContact=true;
            effects.transform.position=bodyPosition+Vector3.up*.31f;
            var clip=Load(variant.id is "E01" or "E04"?"Audio/Elevator Banging":"Audio/Extinguisher Floor Impact");
            if(clip!=null)effects.PlayOneShot(clip,.46f);
        }
    }

    void AnimateMirror(float time)
    {
        float advance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.72f,time));
        var position=Clear(origin+Vector3.up*.51f,origin+Vector3.up*.51f+forward*.44f*advance,.22f)-Vector3.up*.51f;
        replacement.transform.SetPositionAndRotation(position,Quaternion.LookRotation(forward));
        float handReach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.63f,time))*(1-Mathf.InverseLerp(.76f,.94f,time));
        if(mirrorChest!=null)
        {
            mirrorChest.localRotation=stillChest;
            mirrorChest.rotation=Quaternion.AngleAxis(12*handReach,replacement.transform.up)*mirrorChest.rotation;
        }
        if(mirrorHead!=null)
        {
            mirrorHead.localRotation=stillHead;
            mirrorHead.rotation=Quaternion.AngleAxis(13*advance,replacement.transform.right)*mirrorHead.rotation;
        }
        if(mirrorArm!=null&&mirrorElbow!=null)
        {
            mirrorArm.localRotation=stillArm;
            mirrorElbow.localRotation=stillElbow;
            var reach=Quaternion.FromToRotation(mirrorElbow.position-mirrorArm.position,forward+Vector3.up*.17f);
            mirrorArm.rotation=Quaternion.Slerp(Quaternion.identity,reach,handReach*.77f)*mirrorArm.rotation;
            mirrorElbow.rotation=Quaternion.AngleAxis(-32*handReach,replacement.transform.right)*mirrorElbow.rotation;
        }
        bool swapped=perspective!=DeathCamera.FirstPerson&&time>.81f;
        replacement.SetActive(swapped);
        mirror.StageReflection=()=> {
            bool active=replacement.activeSelf;
            bool bounce=silhouetteLight!=null&&silhouetteLight.enabled;
            replacement.SetActive(true);
            if(silhouetteLight!=null)silhouetteLight.enabled=true;
            var state=originalBody.Select(part=>part.forceRenderingOff).ToArray();
            foreach(var part in originalBody)part.forceRenderingOff=true;
            return ()=> {
                for(int i=0;i<originalBody.Length;i++)
                    if(originalBody[i]!=null)originalBody[i].forceRenderingOff=state[i];
                if(replacement!=null)replacement.SetActive(active);
                if(silhouetteLight!=null)silhouetteLight.enabled=bounce;
            };
        };
        if(swapped&&!hidingOriginal)
        {
            foreach(var part in originalBody)part.forceRenderingOff=true;
            hidingOriginal=true;
        }
        float distortion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.74f,time));
        mirrorEffect.SetFloat("_DeathDistortion",distortion);
        mirror.mirrorSurface.SetPropertyBlock(mirrorEffect);
    }

    internal void FrameCamera()
    {
        if(disposed||eye==null)return;
        float shake=GameOptions.Current.shake;
        float strike=Mathf.InverseLerp(variant.impactAt-.09f,variant.impactAt,progress)*
            (1-Mathf.InverseLerp(variant.impactAt,variant.impactAt+.17f,progress));
        if(variant.id=="E04")strike=Mathf.Max(strike,.65f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.18f,.84f,progress)));
        if(perspective==DeathCamera.FirstPerson)
        {
            FrameFirstPerson(strike,shake);
            return;
        }
        var focus=actor!=null?Vector3.Lerp(actor.CinematicHips,actor.CinematicChest,.56f):bodyPosition+Vector3.up;
        if(variant.id=="A01")focus+=Vector3.up*.16f;
        if(mirror!=null)
        {
            focus=Vector3.Lerp(focus,mirror.transform.position,.31f);
            if(replacement!=null)
                focus=Vector3.Lerp(focus,replacement.transform.position+Vector3.up*1.38f,
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,.88f,progress)));
        }
        bool fixedShot=perspective is DeathCamera.Fixed or DeathCamera.Surveillance or DeathCamera.Distant;
        var offset=variant.cameraOffset;
        if(perspective==DeathCamera.Distant)offset*=1.5f;
        float dolly=perspective==DeathCamera.ThirdPerson?Mathf.Lerp(1,.78f,progress):1;
        Vector3 desired=focus+(right*offset.x+Vector3.up*offset.y+forward*offset.z)*dolly;
        if(variant.id=="A01"&&perspective==DeathCamera.ThirdPerson)
            desired=focus+(Vector3.left*2.38f+Vector3.back*1.54f+Vector3.up*.56f)*dolly;
        if(variant.id=="G04"&&fixedShot)desired=focus+right*1.05f+Vector3.up*.45f-forward*1.73f;
        if(variant.id=="S01"&&perspective==DeathCamera.ThirdPerson)desired=focus-right*.51f+Vector3.up*.83f-forward*1.53f;
        if(variant.id=="S02"&&fixedShot)desired=focus+right*.18f+Vector3.up*.44f+forward*1.64f;
        if(variant.id=="S03"&&fixedShot)desired=focus+right*.38f+Vector3.up*.76f-forward*1.42f;
        if(variant.id=="O01"&&perspective==DeathCamera.Surveillance)desired=focus+right*.72f+Vector3.up*1.21f-forward*1.84f;
        if(variant.id is "O02" or "O03" or "O04")desired=focus-right*.83f+Vector3.up*.85f-forward*1.45f;
        if(variant.id=="E01"&&elevator!=null&&perspective==DeathCamera.ThirdPerson)
            desired=elevator.cabin.TransformPoint(new Vector3(-.49f,1.66f,1.43f));
        if(variant.id=="E02"&&elevator!=null&&fixedShot)
            desired=elevator.cabin.TransformPoint(new Vector3(.52f,1.07f,.28f));
        Vector3 shot=Clear(focus,desired,.13f);
        if((shot-focus).sqrMagnitude<.64f)
        {
            var side=Clear(focus,focus+(-right*offset.x+Vector3.up*Mathf.Min(.85f,offset.y)-forward*offset.z)*dolly,.13f);
            var low=Clear(focus,focus+right*.45f+Vector3.up*.46f-forward*1.76f,.13f);
            if((side-focus).sqrMagnitude>(shot-focus).sqrMagnitude)shot=side;
            if((low-focus).sqrMagnitude>(shot-focus).sqrMagnitude)shot=low;
        }
        if((shot-focus).sqrMagnitude<.12f)shot=Clear(focus,initialEye,.13f);
        if(!cameraSet)
        {
            fixedPosition=cameraPosition=CameraClear(shot)?shot:initialEye;
            fixedFocus=focus;
            cameraSet=true;
        }
        if(fixedShot)
        {
            cameraPosition=fixedPosition;
            focus=Vector3.Lerp(fixedFocus,focus,perspective==DeathCamera.Surveillance?0:.25f);
        }
        else
        {
            float damp=1-Mathf.Exp(-12*Mathf.Min(Time.unscaledDeltaTime,.13f));
            cameraPosition=SafeEye(Vector3.Lerp(cameraPosition,shot,damp));
        }
        eye.position=cameraPosition;
        float distance=Vector3.Distance(cameraPosition,fixedShot?fixedFocus:focus);
        player.eyes.fieldOfView=Mathf.Lerp(initialFov,Mathf.Max(initialFov,74),1-Mathf.InverseLerp(.48f,1.22f,distance));
        var aim=focus-cameraPosition;
        if(aim.sqrMagnitude>.002f)
        {
            eye.rotation=Quaternion.LookRotation(aim);
            if(perspective!=DeathCamera.Surveillance)
                eye.rotation*=Quaternion.Euler(Mathf.Sin(progress*101)*strike*2*shake,0,
                    Mathf.Sin(progress*56)*strike*2.7f*shake);
        }
    }

    void FrameFirstPerson(float strike,float shake)
    {
        var frame=variant.Sample(progress);
        float collapse=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.41f,.90f,progress));
        var horizontal=Vector3.ProjectOnPlane(bodyPosition-origin,Vector3.up);
        float stand=initialEye.y-origin.y;
        var target=origin+horizontal+Vector3.up*(stand+Mathf.Clamp(frame.offset.y,-.58f,.12f)-.56f*collapse);
        target.y=Mathf.Max(groundHeight+.23f,target.y+groundHeight-origin.y);
        var look=initialLook;
        float roll=Mathf.Clamp(frame.rotation.z*.31f,-22,22);
        float pitch=Mathf.Clamp(frame.rotation.x*.24f,-23,23);
        float yaw=0;
        switch(variant.id)
        {
            case "S01":
            {
                float fall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.88f,progress));
                target.y=groundHeight+Mathf.Lerp(stand,.29f,fall);
                Aim(stairDirection+Vector3.down*(.59f+.34f*fall),Mathf.Lerp(.42f,1,Mathf.InverseLerp(0,.17f,progress)));
                roll=Mathf.Sin(progress*17)*8*fall;
                pitch=3*fall;
                break;
            }
            case "E01" when elevator!=null:
            {
                var cabin=elevator.cabin;
                var mark=cabin.InverseTransformPoint(target);
                mark.x=Mathf.Clamp(mark.x,-.35f,.35f);
                mark.z=Mathf.Clamp(mark.z,.37f,1.38f);
                target=cabin.TransformPoint(mark);
                Aim(cabin.TransformPoint(new Vector3(0,1.19f,.03f))-target,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.37f,progress)));
                yaw=-9*collapse;
                roll=-7*collapse;
                break;
            }
            case "E03" when mirror!=null:
                target=Vector3.Lerp(initialEye,target,.38f)+right*(.10f*Mathf.InverseLerp(.34f,.69f,progress));
                Aim(mirror.transform.position+Vector3.up*.08f-target,Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.18f,progress)));
                roll=-5*collapse;
                pitch=0;
                break;
            case "A01" or "C02" or "H01" when upperPresence!=null:
            {
                var subject=EntityFocus();
                float lockOn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.26f,progress));
                Aim(subject-target,lockOn*(1-.59f*Mathf.InverseLerp(variant.impactAt,.97f,progress)));
                pitch=0;
                break;
            }
            case "C01" when rushShadow!=null:
                Aim(rushShadow.position+Vector3.up*.30f-target,Mathf.InverseLerp(0,.19f,progress)*(1-Mathf.InverseLerp(.43f,.69f,progress)));
                yaw=-14*collapse;
                roll=-17*collapse;
                break;
            case "C03" when rushShadow!=null:
                Aim(rushShadow.position+Vector3.up*.23f-target,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.46f,progress))*
                    (1-Mathf.InverseLerp(.57f,.86f,progress)));
                break;
            case "O03":
                Aim(-forward+Vector3.down*.11f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.55f,progress)));
                break;
            case "O02" when officeImpact.sqrMagnitude>.012f:
                Aim(officeImpact.normalized+Vector3.down*.14f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.47f,progress)));
                break;
            case "E02":
                pitch=-52*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.56f,progress))+42*collapse;
                break;
            case "E04" when cabinDisplays!=null&&cabinDisplays.Length>0&&cabinDisplays[0]!=null:
                Aim(cabinDisplays[0].transform.position-target,Mathf.InverseLerp(.08f,.32f,progress)*(1-Mathf.InverseLerp(.54f,.80f,progress)));
                break;
        }
        if(skeletalClip!=null&&actor!=null)
        {
            float follow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.14f,progress));
            target=Vector3.Lerp(initialEye,actor.CinematicEyes,follow);
            target.y=Mathf.Max(groundHeight+.155f,target.y);
            if(elevator!=null)
            {
                var p=elevator.cabin.InverseTransformPoint(target);
                p.x=Mathf.Clamp(p.x,-.57f,.57f);p.z=Mathf.Clamp(p.z,.25f,1.38f);
                target=elevator.cabin.TransformPoint(p);
            }
            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(variant.id=="C01"?.33f:.52f,
                variant.id=="C01"?.62f:.84f,progress));
            roll=Mathf.Lerp(roll,variant.id is "E01" or "S01" or "O02"?-43:-18,settle)*shake;
            pitch=Mathf.Lerp(pitch,variant.id=="H01"?-12:5,settle)*shake;
            yaw*=shake;
        }
        cameraPosition=SafeEye(target);
        eye.position=cameraPosition;
        eye.rotation=look*Quaternion.Euler(pitch+Mathf.Sin(progress*83)*2.6f*strike*shake,yaw,roll);

        void Aim(Vector3 direction,float weight)
        {
            if(direction.sqrMagnitude>.005f)
                look=Quaternion.Slerp(look,Quaternion.LookRotation(direction),Mathf.Clamp01(weight));
        }
    }

    Vector3 SafeEye(Vector3 target)
    {
        var swept=Clear(cameraPosition,target,.12f);
        if(CameraClear(swept))return swept;
        if(CameraClear(cameraPosition))return cameraPosition;
        return CameraClear(initialEye)?initialEye:swept;
    }

    bool CameraClear(Vector3 point)
    {
        int count=Physics.OverlapSphereNonAlloc(point,.095f,nearCamera,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
            if(nearCamera[i]!=null&&!nearCamera[i].transform.IsChildOf(player.transform))return false;
        return true;
    }

    Vector3 Clear(Vector3 from,Vector3 to,float radius)
    {
        var delta=to-from;
        float length=delta.magnitude;
        if(length<.002f)return to;
        var direction=delta/length;
        int count=Physics.SphereCastNonAlloc(from,radius,direction,hits,length,~0,QueryTriggerInteraction.Ignore);
        float limit=length;
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];
            if(hit.collider==null||hit.collider.transform.IsChildOf(player.transform))continue;
            if(hit.normal.y>.73f&&Mathf.Abs(direction.y)<.2f)continue;
            limit=Mathf.Min(limit,Mathf.Max(0,hit.distance-.04f));
        }
        return from+direction*limit;
    }

    AudioSource NewSound(string name,bool spatial,string channel)
    {
        var sound=new GameObject(name).AddComponent<AudioSource>();
        sound.transform.SetParent(root,false);
        sound.playOnAwake=false;
        sound.spatialBlend=spatial?.88f:0;
        sound.minDistance=1.4f;
        sound.maxDistance=11;
        GameOptions.Route(sound,channel);
        return sound;
    }

    static AudioClip Load(string path)=>string.IsNullOrEmpty(path)?null:Resources.Load<AudioClip>(path);

    void EmitBlood()
    {
        var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default");
        if(shader==null)return;
        var spray=new GameObject("Impact droplets");
        spray.transform.SetParent(root);
        spray.transform.position=effects.transform.position;
        blood=spray.AddComponent<ParticleSystem>();
        blood.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=blood.main;
        main.playOnAwake=false;main.loop=false;
        main.startLifetime=new ParticleSystem.MinMaxCurve(.18f,.47f);
        main.startSize=new ParticleSystem.MinMaxCurve(.009f,.026f);
        main.startColor=new ParticleSystem.MinMaxGradient(new Color(.15f,.014f,.013f),new Color(.32f,.022f,.022f));
        main.gravityModifier=1.2f;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        var emission=blood.emission;emission.enabled=false;
        var renderer=spray.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode=ParticleSystemRenderMode.Stretch;
        renderer.lengthScale=1.2f;
        bloodMaterial=new Material(shader);
        renderer.sharedMaterial=bloodMaterial;
        blood.Play();
        for(int i=0;i<14;i++)
        {
            float angle=(i*2.39996f);
            var velocity=right*Mathf.Sin(angle)*.87f+Vector3.up*(.48f+Mathf.Cos(angle)*.33f)-forward*.71f;
            blood.Emit(new ParticleSystem.EmitParams { velocity=velocity*(.54f+.11f*(i%7)) },1);
        }
    }

    static Texture2D MakeStatic()
    {
        const int width=96,height=64;
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};
        var colors=new Color32[width*height];
        var random=new System.Random(213);
        for(int i=0;i<colors.Length;i++)
        {
            byte value=(byte)random.Next(25,i/width%11==0?226:135);
            colors[i]=new Color32(value,value,value,value);
        }
        texture.SetPixels32(colors);
        texture.Apply(false,true);
        return texture;
    }

    void PlaceImpactStain(Vector3 impact)
    {
        int count=Physics.RaycastNonAlloc(impact,Vector3.down,hits,2.6f,~0,QueryTriggerInteraction.Ignore);
        RaycastHit nearest=default;
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];
            if(hit.collider==null||hit.collider.transform.IsChildOf(player.transform)||hit.normal.y<.55f)continue;
            if(nearest.collider==null||hit.distance<nearest.distance)nearest=hit;
        }
        if(nearest.collider==null)return;
        var patch=SurfacePatch("Temporary impact stain");
        impactStain=patch.transform;
        impactStain.SetPositionAndRotation(nearest.point+nearest.normal*.007f,
            Quaternion.FromToRotation(Vector3.up,nearest.normal)*Quaternion.LookRotation(forward));
        impactStain.localScale=new Vector3(.18f,1,.27f);
        stainMaterial=patch.GetComponent<MeshRenderer>().sharedMaterial;
        if(stainMaterial!=null)
        {
            stainMaterial.SetColor("_Tint",new Color(.14f,.011f,.008f,.78f));
            stainMaterial.SetFloat("_Still",1);
        }
    }

    GameObject SurfacePatch(string name)
    {
        var surface=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        surface.transform.SetParent(root,false);
        const int count=32;
        var vertices=new Vector3[count+1];
        var uv=new Vector2[count+1];
        var triangles=new int[count*3];
        uv[0]=Vector2.one*.5f;
        for(int i=0;i<count;i++)
        {
            float angle=i*(Mathf.PI*2/count);
            float border=1+.14f*Mathf.Sin(angle*5)+.09f*Mathf.Cos(angle*9);
            var point=new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
            vertices[i+1]=new Vector3(point.x*border,0,point.y*border);
            uv[i+1]=Vector2.one*.5f+point*.5f;
            triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=(i+1)%count+1;
        }
        var mesh=new Mesh{name=name};
        mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateBounds();
        surface.GetComponent<MeshFilter>().sharedMesh=mesh;
        var shader=Resources.Load<Shader>("Narrative/Detached Shadow");
        if(shader!=null)surface.GetComponent<MeshRenderer>().sharedMaterial=new Material(shader);
        return surface;
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        if(elevator!=null&&variant.elevatorDoors)elevator.SetCinematicDoors(null);
        if(elevator!=null&&cabinDisplays!=null)
            foreach(var display in cabinDisplays)if(display!=null)display.Show(elevator.DisplayedFloor,elevator.Direction);
        foreach(var state in lights)if(state.light!=null)state.light.intensity=state.intensity;
        if(channels!=null)foreach(var item in channels)if(item.channel!=null)item.channel.scriptedSignalLoss=item.failed;
        if(mirror!=null&&mirrorOriginal!=null){mirror.StageReflection=null;mirror.mirrorSurface.SetPropertyBlock(mirrorOriginal);}
        if(hidingOriginal)
            for(int i=0;i<originalBody.Length;i++)if(originalBody[i]!=null)originalBody[i].forceRenderingOff=originalVisibility[i];
        if(effects!=null)effects.Stop();
        if(texture!=null)texture.Stop();
        if(score!=null)score.enabled=false;
        if(interference!=null)UnityEngine.Object.Destroy(interference);
        if(bloodMaterial!=null)UnityEngine.Object.Destroy(bloodMaterial);
        if(shadow!=null)UnityEngine.Object.Destroy(shadow.GetComponent<MeshFilter>().sharedMesh);
        if(shadowMaterial!=null)UnityEngine.Object.Destroy(shadowMaterial);
        if(rushShadow!=null)UnityEngine.Object.Destroy(rushShadow.GetComponent<MeshFilter>().sharedMesh);
        if(rushMaterial!=null)UnityEngine.Object.Destroy(rushMaterial);
        if(impactStain!=null)UnityEngine.Object.Destroy(impactStain.GetComponent<MeshFilter>().sharedMesh);
        if(stainMaterial!=null)UnityEngine.Object.Destroy(stainMaterial);
        if(replacedEntity!=null)
            foreach(var mesh in replacedEntity)if(mesh.renderer!=null)mesh.renderer.forceRenderingOff=mesh.hidden;
        if(root!=null)UnityEngine.Object.Destroy(root.gameObject);
    }
}
