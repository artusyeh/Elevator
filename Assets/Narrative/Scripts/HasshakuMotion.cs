using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal enum HasshakuMove
{
    Automatic, Upright, Hunched, FrenziedSprint, HunchedSprint, SpiderCrawl, FastSpiderCrawl,
    WallStraddle, CeilingCrawl, StaircaseTraversal, StaircaseEnter, StaircaseChase, ElevatorEntry, ConfinedElevator
}

internal sealed class HasshakuMotion
{
    static readonly Dictionary<string,AnimationClip> authored=new(StringComparer.Ordinal);
    readonly Animator actor;
    readonly AnimationClip[] originalClips;
    readonly Transform[] joints;
    readonly Quaternion[] previousRotations;
    readonly Vector3[] previousPositions;
    readonly Limb[] limbs;
    readonly Vector3[] windowFootStarts=new Vector3[2],windowFootEnds=new Vector3[2];
    readonly Quaternion[] windowFootRotations=new Quaternion[2];
    readonly RaycastHit[] overheadHits=new RaycastHit[16];
    readonly Action<Vector3,bool> contactSound;
    readonly bool poseWalkingPanels;
    readonly Transform[,] drape=new Transform[6,4];
    readonly Bounds?[,] fabricEnvelope=new Bounds?[6,4];
    readonly Transform pelvis,skull;
    AnimationClip current;
    float phase,fade;
    bool fabricEnvelopeBound;

    internal float Phase=>phase;
    internal string ClipName=>current!=null?current.name:"";

    internal static float Stride(HasshakuMove move)=>move switch
    {
        HasshakuMove.Upright=>1.80f, HasshakuMove.FrenziedSprint=>1.88f,
        HasshakuMove.HunchedSprint=>1.56f, HasshakuMove.Hunched=>1.14f,
        HasshakuMove.FastSpiderCrawl=>1.37f, HasshakuMove.SpiderCrawl=>1.09f,
        HasshakuMove.WallStraddle=>.86f, HasshakuMove.CeilingCrawl=>.96f,
        HasshakuMove.StaircaseTraversal=>.76f, HasshakuMove.StaircaseChase=>.98f,
        HasshakuMove.ElevatorEntry=>.73f, HasshakuMove.ConfinedElevator=>.55f,
        _=>1.14f
    };

    static float SupportDuration(HasshakuMove move)=>move switch
    {
        HasshakuMove.Upright=>.50f, HasshakuMove.FrenziedSprint=>.42f,
        HasshakuMove.HunchedSprint=>.45f, HasshakuMove.FastSpiderCrawl=>.61f,
        HasshakuMove.SpiderCrawl=>.65f, HasshakuMove.WallStraddle=>.72f,
        HasshakuMove.CeilingCrawl=>.67f, HasshakuMove.StaircaseTraversal=>.66f, HasshakuMove.StaircaseChase=>.65f,
        HasshakuMove.ElevatorEntry=>.68f, _=>.64f
    };
#if UNITY_EDITOR
    internal static string[] AuthoredNames=>Resources.LoadAll<AnimationClip>("Hasshaku/Locomotion")
        .Select(clip=>clip.name).OrderBy(name=>name,StringComparer.Ordinal).ToArray();
#endif

    internal HasshakuMotion(Animator animator,Action<Vector3,bool> contactSound,bool manualSampling=true,bool poseWalkingPanels=true)
    {
        actor=animator;
        originalClips=actor.runtimeAnimatorController?.animationClips??Array.Empty<AnimationClip>();
        this.contactSound=contactSound;
        this.poseWalkingPanels=poseWalkingPanels;
        var bones=actor.GetComponentsInChildren<Transform>(true);
        joints=bones.Where(bone=>bone.name.StartsWith("DEF_",StringComparison.Ordinal)).ToArray();
        previousRotations=new Quaternion[joints.Length];
        previousPositions=new Vector3[joints.Length];
        limbs=new[]{Bind("L",false),Bind("R",false),Bind("L",true),Bind("R",true)};
        pelvis=Array.Find(joints,b=>b.name=="DEF_Pelvis");
        skull=Array.Find(joints,b=>b.name=="DEF_Head");
        int panel=0;
        foreach(int chain in new[]{1,2,8,5,4,6})
        {
            for(int segment=0;segment<4;segment++)
            {
                string id=$"DEF_Skirt{chain:00}_{segment+1:00}";
                drape[panel,segment]=Array.Find(joints,b=>b.name==id);
            }
            panel++;
        }
        if(manualSampling)actor.enabled=false;

        Limb Bind(string side,bool hand)
        {
            Transform Bone(string part)=>bones.FirstOrDefault(bone=>bone.name=="DEF_"+part+"."+side);
            var upper=Bone(hand?"UpperArm":"Thigh");
            var lower=Bone(hand?"Forearm":"Shin");
            var tip=Bone(hand?"Hand":"Foot");
            return upper!=null&&lower!=null&&tip!=null?new Limb(upper,lower,tip,hand,
                hand?Bone("Middle01"):Bone("Toes"),hand?Bone("Index01"):null,hand?Bone("Pinky01"):null,side=="R"):null;
        }
    }

    void BindFabricEnvelope()
    {
        fabricEnvelopeBound=true;
        var indices=new Dictionary<Transform,(int panel,int segment)>();
        for(int panel=0;panel<6;panel++)
        for(int segment=0;segment<4;segment++)
        {
            var bone=drape[panel,segment];
            if(bone!=null)indices[bone]=(panel,segment);
        }
        if(indices.Count==0)return;
        foreach(var garment in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(!garment.name.StartsWith("Dress",StringComparison.Ordinal)||garment.sharedMesh==null||
               !garment.sharedMesh.isReadable)continue;
            var mesh=garment.sharedMesh;
            var bones=garment.bones;
            var bindings=mesh.bindposes;
            var vertices=mesh.vertices;
            var weights=mesh.boneWeights;
            for(int i=0;i<weights.Length;i++)
            {
                var w=weights[i];
                Extend(w.boneIndex0,w.weight0,vertices[i]);
                Extend(w.boneIndex1,w.weight1,vertices[i]);
                Extend(w.boneIndex2,w.weight2,vertices[i]);
                Extend(w.boneIndex3,w.weight3,vertices[i]);
            }

            void Extend(int index,float weight,Vector3 vertex)
            {
                if(weight<.04f||bones[index]==null||!indices.TryGetValue(bones[index],out var joint))return;
                var point=bindings[index].MultiplyPoint3x4(vertex);
                var bounds=fabricEnvelope[joint.panel,joint.segment]??new Bounds(point,Vector3.zero);
                bounds.Encapsulate(point);
                fabricEnvelope[joint.panel,joint.segment]=bounds;
            }
        }
    }

    internal void ResetContacts()
    {
        foreach(var limb in limbs)if(limb!=null)limb.Planted=false;
    }

    internal void FitGroundHeadroom(Renderer hat,float floorHeight,Vector3 facing)
    {
        if(hat==null)return;
        const float gap=.07f;
        float ceiling=OverheadHeight()-gap;
        float overlap=hat.bounds.max.y-ceiling;
        if(overlap<=0)return;

        FitStandingBend(hat,ceiling,facing,Mathf.Clamp(overlap*65f,0,26));
        // Bending can shift the brim under an adjacent ceiling beam.
        LowerWithPlantedFeet(hat.bounds.max.y-(OverheadHeight()-gap));

        float OverheadHeight()
        {
            var bounds=hat.bounds;
            var origin=new Vector3(bounds.center.x,floorHeight+1.15f,bounds.center.z);
            var half=new Vector3(bounds.extents.x,.015f,bounds.extents.z);
            int count=Physics.BoxCastNonAlloc(origin,half,Vector3.up,overheadHits,Quaternion.identity,3.4f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            var hits=overheadHits;
            if(count==hits.Length)
            {
                hits=Physics.BoxCastAll(origin,half,Vector3.up,Quaternion.identity,3.4f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                count=hits.Length;
            }
            float height=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];
                if(hit.distance>0&&hit.normal.y<-.5f)
                    height=Mathf.Min(height,origin.y+half.y+hit.distance);
            }
            return height;
        }
    }

    internal void FitStandingBend(Renderer hat,float ceiling,Vector3 facing,float leanDegrees=26)
    {
        if(hat.bounds.max.y<=ceiling)return;
        var spine=joints.FirstOrDefault(bone=>bone.name=="DEF_Spine01");
        if(pelvis==null||spine==null)return;

        spine.rotation=Quaternion.AngleAxis(leanDegrees,Vector3.Cross(Vector3.up,facing))*spine.rotation;
        LowerWithPlantedFeet(Mathf.Max(0,hat.bounds.max.y-ceiling));
    }

    internal void LowerWithPlantedFeet(float amount)
    {
        if(amount<=0)return;
        if(pelvis==null)return;
        var left=limbs[0];
        var right=limbs[1];
        var leftFoot=left?.Tip.position??Vector3.zero;
        var rightFoot=right?.Tip.position??Vector3.zero;
        pelvis.position-=Vector3.up*amount;
        left?.Solve(leftFoot);
        right?.Solve(rightFoot);
    }

    internal void LeanWindowTorso(Vector3 facing,float degrees)
    {
        var spine=joints.FirstOrDefault(bone=>bone.name=="DEF_Spine01");
        if(spine!=null)spine.rotation=Quaternion.AngleAxis(degrees,Vector3.Cross(Vector3.up,facing))*spine.rotation;
    }

    internal void BeginWindowTurn(Vector3 floor,Quaternion from,Quaternion toward)
    {
        float plantedHeight=Mathf.Min(limbs[0]?.Tip.position.y??floor.y,limbs[1]?.Tip.position.y??floor.y);
        for(int i=0;i<2;i++)
        {
            var foot=limbs[i]?.Tip;
            if(foot==null)continue;
            windowFootStarts[i]=foot.position;
            windowFootRotations[i]=foot.rotation;
            var offset=new Vector3(i==0?-.22f:.23f,plantedHeight-floor.y,i==0?.10f:-.08f);
            windowFootEnds[i]=floor+toward*offset;
            limbs[i].WindowTurnRotation=toward*Quaternion.Inverse(from)*foot.rotation;
        }
    }

    internal void PlaceWindowFeet(float leftStep,float rightStep,Vector3 facing)
    {
        for(int i=0;i<2;i++)
        {
            var limb=limbs[i];
            if(limb==null)continue;
            float step=i==0?leftStep:rightStep;
            float progress=Mathf.SmoothStep(0,1,step);
            var point=Vector3.Lerp(windowFootStarts[i],windowFootEnds[i],progress)+Vector3.up*(.115f*Mathf.Sin(Mathf.PI*step));
            limb.Solve(point,facing);
            limb.Tip.rotation=Quaternion.Slerp(windowFootRotations[i],limb.WindowTurnRotation,progress);
        }
    }

    internal void BraceAtWindow(Vector3? ceiling,Vector3 sill,float highWeight,float lowWeight)
    {
        if(ceiling.HasValue)limbs[3]?.BracePalm(ceiling.Value,Vector3.up,Vector3.left,
            new Vector3(.42f,-.35f,.85f),highWeight);
        limbs[2]?.BracePalm(sill,Vector3.down,Vector3.back,new Vector3(.60f,.10f,-.85f),lowWeight);
    }

    internal Vector3 BraceFeeding(Vector3 mouthTarget,Vector3 grip,Vector3 floor,Vector3 faceInHead,float settle)
    {
        if(pelvis==null||skull==null)return mouthTarget;
        var root=actor.transform;
        var leftFoot=limbs[0]?.Tip.position??floor;
        var rightFoot=limbs[1]?.Tip.position??floor;
        var face=skull.TransformDirection(faceInHead);
        var intoBite=(root.forward*.36f+Vector3.down).normalized;
        skull.rotation=Quaternion.Slerp(skull.rotation,Quaternion.FromToRotation(face,intoBite)*skull.rotation,settle);
        var mouthOffset=skull.TransformDirection(faceInHead)*.105f;
        var shift=mouthTarget-(skull.position+mouthOffset);
        pelvis.position+=Vector3.ClampMagnitude(shift,1.10f)*settle;
        limbs[0]?.Solve(leftFoot);
        limbs[1]?.Solve(rightFoot);

        var support=grip-root.right*.45f-root.forward*.27f;
        support.y=floor.y;
        if(Physics.Raycast(support+Vector3.up*.45f,Vector3.down,out var hit,.72f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y>.68f)
            support=hit.point;
        limbs[2]?.BracePalm(support,Vector3.down,root.forward,-root.right*.65f+Vector3.up,settle);
        limbs[3]?.BracePalm(grip,Vector3.down,root.forward,root.right*.65f+Vector3.up,settle);
        return skull.position+mouthOffset;
    }

    internal void Sample(string name,float dt,float travel=0,float stride=0,bool loop=false,float? position=null)
    {
        if(current==null||current.name!=name)
        {
            if(!authored.TryGetValue(name,out var imported))
            {
                imported=Resources.Load<AnimationClip>("Hasshaku/Locomotion/"+name);
                authored.Add(name,imported);
            }
            var next=imported!=null?imported:originalClips.FirstOrDefault(clip=>clip.name==name);
            if(next==null)return;
            for(int i=0;i<joints.Length;i++)
            {
                previousRotations[i]=joints[i].localRotation;
                previousPositions[i]=joints[i].localPosition;
            }
            bool preservesPhase=loop&&stride>0&&current!=null&&(current.name.Contains("Walk")||current.name.Contains("Sprint")||
                current.name.Contains("Crawl")||current.name=="StaircaseChase");
            if(!preservesPhase)phase=0;
            current=next;
            fade=0;
            ResetContacts();
        }
        if(position.HasValue)phase=Mathf.Clamp01(position.Value);
        else if(stride>0)phase+=travel/stride;
        else phase+=Mathf.Max(0,dt)/Mathf.Max(.01f,current.length);
        phase=loop?Mathf.Repeat(phase,1):Mathf.Clamp01(phase);
        fade=Mathf.MoveTowards(fade,1,dt*7);
        current.SampleAnimation(actor.gameObject,current.length*phase);
        PoseFabric(name);
        if(fade>=1)return;
        float blend=Mathf.SmoothStep(0,1,fade);
        for(int i=0;i<joints.Length;i++)
        {
            joints[i].localRotation=Quaternion.Slerp(previousRotations[i],joints[i].localRotation,blend);
            joints[i].localPosition=Vector3.Lerp(previousPositions[i],joints[i].localPosition,blend);
        }
    }

    // Each slit edge follows its own chain. Work in rig metres so the alley and
    // indoor instances share the same clearance, even on an inverted support.
    void PoseFabric(string clip)
    {
        if(pelvis==null||drape[0,0]==null)return;
        var root=actor.transform;
        float cycle=phase*Mathf.PI*2;
        bool walk=poseWalkingPanels&&clip=="SlowWalk";
        bool floor=clip is "SpiderCrawl" or "FastSpiderCrawl" or "WallStraddle" or "CeilingCrawl";
        if(!walk&&!floor)return;
        if(floor)
        {
            var sway=Mathf.Sin(cycle);
            pelvis.position+=root.TransformVector(new Vector3(.018f*sway,-.022f*Mathf.Cos(cycle*2),0));
            if(skull!=null)skull.rotation=Quaternion.AngleAxis(-4*sway,root.forward)*skull.rotation;
        }
        for(int panel=0;panel<6;panel++)
        {
            int sign=panel<3?1:-1;
            float edge=panel%3==0?0:panel%3==1?-1:1;
            if(walk)
            {
                float extent=0;
                for(int leg=0;leg<2;leg++)
                {
                    var limb=limbs[leg];
                    if(limb==null)continue;
                    float lead=Vector3.Dot(limb.Knee.position-pelvis.position,root.forward)*sign/root.lossyScale.z;
                    float heel=Vector3.Dot(limb.Tip.position-pelvis.position,root.forward)*sign/root.lossyScale.z;
                    extent=Mathf.Max(extent,Mathf.Max(lead,heel*.74f));
                }
                float flare=Mathf.Clamp((extent-.065f)*67,3,29);
                for(int s=0;s<4;s++)
                {
                    var link=drape[panel,s];
                    if(link==null)continue;
                    float ripple=Mathf.Sin(cycle*2-s*.66f+sign*.5f+edge*.24f);
                    float sweep=s==0?flare:s==1?flare*.75f:s==2?flare*.32f:4;
                    link.rotation=root.rotation*Quaternion.Euler(-sign*(sweep+ripple*(1+s)),0,180+edge*2);
                }
            }
            else
            {
                // Open the folds away from the supporting knees. Leave the
                // authored hem and inverted gravity curves in control.
                var top=drape[panel,0];
                if(top==null)continue;
                top.rotation=Quaternion.AngleAxis(5*edge,root.up)*top.rotation;
                var next=drape[panel,1];
                if(next!=null)
                    next.rotation=Quaternion.AngleAxis(sign*(4+2*Mathf.Sin(cycle+sign)),root.right)*next.rotation;
            }
        }
    }

    internal void BraceEntrance(Transform cabin,float weight)
    {
        limbs[3]?.BracePalm(cabin.TransformPoint(new Vector3(.46f,1.97f,-.18f)),cabin.forward,
            Vector3.up,cabin.right-Vector3.up*.4f,weight);
    }

    internal void DoorContact(Transform cabin,Vector3 target,float jamb,float reach)
    {
        if(pelvis==null)return;
        // Keep elbows and knees folded along the cabin instead of through the jambs.
        for(int i=0;i<limbs.Length;i++)
        {
            var limb=limbs[i];
            if(limb==null)continue;
            int side=i%2==0?-1:1;
            var local=cabin.InverseTransformPoint(limb.Tip.position);
            if(!limb.Hand)
            {
                // Stagger the feet under the hips. A wide crawling stance pushes the
                // knees through the jamb when the torso ducks below the lintel.
                var hip=cabin.InverseTransformPoint(limb.Shoulder);
                var step=new Vector3(Mathf.Clamp(hip.x+.08f*side,-.32f,.32f),0,hip.z+(i==0?-.02f:.09f));
                limb.BraceFoot(cabin.TransformPoint(step),Vector3.down,cabin.forward,1,
                    cabin.forward+Vector3.up*.22f+cabin.right*(side*.11f));
                continue;
            }
            local.x=Mathf.Clamp(local.x,-.285f,.285f);
            var chest=cabin.InverseTransformPoint(target);
            float front=Mathf.Clamp(chest.z-.19f,.08f,1.16f);
            local.z=Mathf.Min(local.z,Mathf.Min(.80f,front));
            local.y=Mathf.Clamp(local.y,.31f,1.79f);
            if(i==3&&reach>0)
            {
                var sternum=new Vector3(Mathf.Clamp(chest.x+.07f,-.40f,.40f),Mathf.Clamp(chest.y,.25f,1.59f),front);
                local=Vector3.Lerp(local,sternum,reach);
            }
            var bend=Vector3.down-cabin.forward*.64f;
            var wrist=limb.Tip.rotation;
            limb.Solve(cabin.TransformPoint(local),bend-cabin.right*(.085f*side));
            limb.Tip.rotation=wrist;
            if(i==3&&reach>0)
                limb.BracePalm(cabin.TransformPoint(local)+cabin.forward*.065f,cabin.forward,Vector3.up,bend,reach);
        }
        if(jamb>0)limbs[2]?.BracePalm(cabin.TransformPoint(new Vector3(-.485f,1.65f,-.155f)),
            cabin.forward,Vector3.up,Vector3.down-cabin.forward*.62f,jamb);
        FoldCabinHem(cabin);
    }

    void FoldCabinHem(Transform cabin)
    {
        // Pool the train on the floor behind her. The front panel doubles back
        // between the legs so the hem cannot sweep through the passenger.
        for(int panel=0;panel<6;panel++)
        {
            if(drape[panel,0]==null)continue;
            bool train=panel>=3;
            var edge=panel%3==0?0:panel%3==1?-1:1;
            float floor=cabin.position.y+.135f;
            for(int segment=0;segment<4;segment++)
            {
                var link=drape[panel,segment];
                if(link==null)break;
                var next=segment<3?drape[panel,segment+1]:null;
                float length=next!=null?Vector3.Distance(link.position,next.position):.56f;
                float remaining=Mathf.Max(0,link.position.y-floor);
                float drop=remaining*(train ? segment switch{0=>.55f,1=>.79f,2=>.86f,_=>1f} :
                    segment switch{0=>.365f,1=>.61f,2=>.71f,_=>1f});
                float angle=Mathf.Acos(Mathf.Clamp(drop/Mathf.Max(.01f,length),0,.985f))*Mathf.Rad2Deg;
                link.rotation=cabin.rotation*Quaternion.Euler(train||segment>=2?angle:-angle,0,180+edge*2);
            }
        }
    }

    internal void KeepFabricAboveFloor(float floorHeight)
    {
        if(!fabricEnvelopeBound)BindFabricEnvelope();
        // Let the fabric pool along the floor instead of dragging through the slab.
        float hemHeight=floorHeight+.08f;
        for(int panel=0;panel<6;panel++)
        for(int segment=0;segment<4;segment++)
        {
            var link=drape[panel,segment];
            if(link==null)break;
            if(link.position.y<hemHeight)
                link.position+=Vector3.up*(hemHeight-link.position.y);
            var next=segment<3?drape[panel,segment+1]:null;
            var previous=segment>0?drape[panel,segment-1]:null;
            float tipLength=previous!=null?Vector3.Distance(previous.position,link.position)*.85f:.24f;
            var span=next!=null?next.position-link.position:link.up*tipLength;
            float rise=hemHeight-link.position.y;
            if(span.y<rise&&span.sqrMagnitude>=.0001f)
            {
                var horizontal=Vector3.ProjectOnPlane(span,Vector3.up);
                if(horizontal.sqrMagnitude<.0001f)
                    horizontal=Vector3.ProjectOnPlane(actor.transform.forward*(panel<3?1:-1),Vector3.up);
                if(horizontal.sqrMagnitude<.0001f)horizontal=actor.transform.right;
                var alongFloor=horizontal.normalized*Mathf.Sqrt(Mathf.Max(0,span.sqrMagnitude-rise*rise));
                var folded=alongFloor+Vector3.up*rise;
                link.rotation=Quaternion.FromToRotation(span,folded)*link.rotation;
            }
            if(!fabricEnvelope[panel,segment].HasValue)continue;
            var envelope=fabricEnvelope[panel,segment].Value;
            var matrix=link.localToWorldMatrix;
            float edge=matrix.MultiplyPoint3x4(envelope.center).y-Mathf.Abs(matrix.m10)*envelope.extents.x-
                Mathf.Abs(matrix.m11)*envelope.extents.y-Mathf.Abs(matrix.m12)*envelope.extents.z;
            if(edge<hemHeight)link.position+=Vector3.up*(hemHeight-edge);
        }
    }

    internal void GroundContacts(HasshakuMove move,float travel)
    {
        bool stairs=move is HasshakuMove.StaircaseEnter or HasshakuMove.StaircaseChase;
        bool crawl=stairs||move is HasshakuMove.SpiderCrawl or HasshakuMove.FastSpiderCrawl;
        if(travel<.00001f)return;
        float stance=SupportDuration(move);
        for(int i=0;i<(crawl?limbs.Length:2);i++)
        {
            var limb=limbs[i];
            if(limb==null)continue;
            float offset=i switch{0=>0,1=>.5f,2=>.55f,_=>.05f};
            float cycle=Mathf.Repeat(phase+offset,1);
            bool planting=move==HasshakuMove.StaircaseEnter?
                (limb.Hand?phase>(i==3?.40f:.69f):phase<(i==0?.62f:.36f)):
                cycle<(limb.Hand?stance-.025f:stance);
            UpdatePlant(limb,planting,Vector3.down,stairs);
        }
    }

    // Constrain an authored roll to the real cross-section. The same transfer
    // is used at the narrow B1 partitions and out in the much wider landings.
    internal void FitTransfer(Vector3 floor,Vector3 heading,Renderer hat)
    {
        if(pelvis==null||skull==null)return;
        var across=Vector3.Cross(Vector3.up,heading).normalized;
        if(across.sqrMagnitude<.5f)return;
        var center=floor+Vector3.up*1.42f;
        FitPlane(across,2.1f);
        FitPlane(-across,2.1f);
        FitPlane(Vector3.up,1.72f);
        FitPlane(Vector3.down,1.55f);

        void FitPlane(Vector3 axis,float span)
        {
            if(!Physics.Raycast(center,axis,out var hit,span,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
               Vector3.Dot(hit.normal,-axis)<.91f||hit.collider.GetComponentInParent<InteractionScanner>()!=null)return;
            float edge=Vector3.Dot(hit.point,axis);
            float over=Vector3.Dot(skull.position,axis)+.155f-edge;
            if(hat!=null)
            {
                var bounds=hat.bounds;
                over=Mathf.Max(over,Vector3.Dot(bounds.center,axis)+
                    Vector3.Dot(bounds.extents,new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)))-edge+.018f);
            }
            if(over>0)pelvis.position-=axis*Mathf.Min(over,.68f);
            foreach(var limb in limbs)
            {
                if(limb==null)continue;
                var end=limb.Tip.position;
                float gap=edge-Vector3.Dot(end,axis);
                float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.26f,gap));
                if(weight<=0)continue;
                var point=end+axis*gap;
                if(limb.Hand)limb.BracePalm(point,axis,heading,-axis-heading,weight);
                else limb.BraceFoot(point,axis,heading,weight);
            }
        }
    }

    internal void KeepFeetBelowCeiling(Vector3 floor)
    {
        // The ankle target alone does not constrain the toes during a swing or
        // a roll. Probe at each foot so the lower side of a lintel also wins.
        float cap=Height(floor);
        for(int i=0;i<2;i++)
        {
            var leg=limbs[i];
            if(leg==null)continue;
            leg.FitUnder(Mathf.Min(cap,Height(leg.Tip.position)));
        }

        float Height(Vector3 from)
        {
            from.y=floor.y+1.16f;
            return Physics.Raycast(from,Vector3.up,out var hit,2.17f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)&&hit.normal.y<-.76f?hit.point.y:float.PositiveInfinity;
        }
    }

    internal void SurfaceContacts(bool ceiling,Transform root)
    {
        float stance=SupportDuration(ceiling?HasshakuMove.CeilingCrawl:HasshakuMove.WallStraddle);
        float handPhase=ceiling?.55f:.67f;
        if(!ceiling&&pelvis!=null&&limbs[2]!=null&&limbs[3]!=null)
        {
            // Preserve enough arm span to support both sides of the 404 passage.
            var shoulders=(limbs[2].Shoulder+limbs[3].Shoulder)*.5f;
            float sway=Vector3.Dot(shoulders-root.position,root.right);
            pelvis.position-=root.right*(sway-Mathf.Clamp(sway,-.065f,.065f));
        }
        for(int i=0;i<limbs.Length;i++)
        {
            var limb=limbs[i];
            if(limb==null)continue;
            float offset=(i%2==0?0:.5f)+(limb.Hand?handPhase:0);
            var outward=ceiling?Vector3.up:root.right*(i%2==0?-1:1);
            float cycle=Mathf.Repeat(phase+offset,1);
            if(ceiling)UpdatePlant(limb,cycle<(limb.Hand?stance-.025f:stance),outward);
            else WallPlant(limb,root,outward,cycle,stance);
        }
    }

    void WallPlant(Limb limb,Transform root,Vector3 side,float cycle,float stance)
    {
        // Stance is locked in world space. The returning limb travels along the
        // partition with a little clearance for the fingers or toes.
        float swing=Mathf.InverseLerp(stance,1,cycle);
        float lift=Mathf.Sin(swing*Mathf.PI);
        float stride=Stride(HasshakuMove.WallStraddle)*root.lossyScale.x;
        float z=(limb.Hand?.46f:-.42f)+stride*(.5f*stance-cycle+Mathf.SmoothStep(0,1,swing));
        var center=root.position+Vector3.up*(limb.Hand?1.38f:1.02f);
        var origin=center+root.forward*z;
        if(!Physics.Raycast(origin,side,out var wall,1.68f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
            Vector3.Dot(wall.normal,-side)<.94f)
        {
            if(!Physics.Raycast(center,side,out wall,1.68f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
               Vector3.Dot(wall.normal,-side)<.94f){limb.Planted=false;return;}
        }
        if(swing>0||Mathf.Abs(Vector3.Dot(limb.Point-wall.point,side))>.06f)limb.Planted=false;
        if(!limb.Planted)
        {
            limb.Point=wall.point;
            if(swing==0)
            {
                limb.Planted=true;
                contactSound?.Invoke(limb.Point,limb.Hand);
            }
        }
        var point=limb.Point+(.065f*Vector3.up-.17f*side)*lift;
        if(limb.Hand)
        {
            float wide=Mathf.InverseLerp(1.16f,1.48f,wall.distance);
            point.y=Mathf.Lerp(point.y,limb.Shoulder.y,wide);
            var along=(root.forward+side*(wide*2.2f)).normalized;
            limb.BracePalm(point,side,along,Vector3.down*.67f-root.forward,fade);
        }
        else limb.BraceFoot(point,side,root.forward,fade);
    }

    void UpdatePlant(Limb limb,bool stance,Vector3 outward,bool stairs=false)
    {
        if(!stance){limb.Planted=false;return;}
        if(stairs&&limb.Planted&&(limb.Tip.position-limb.Point).sqrMagnitude>.34f*.34f)limb.Planted=false;
        if(!limb.Planted)
        {
            float inset=stairs?.43f:outward==Vector3.down?.24f:.55f;
            Vector3 from=limb.Tip.position-outward*inset;
            if(!Physics.Raycast(from,outward,out var surface,inset+.51f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
               Vector3.Dot(surface.normal,-outward)<.66f)return;
            float jointClearance=(limb.Hand?.052f:outward==Vector3.down?.082f:.079f)*actor.transform.lossyScale.x;
            limb.Point=surface.point+surface.normal*jointClearance;
            if(!limb.CanReach(limb.Point))return;
            limb.Planted=true;
            contactSound?.Invoke(surface.point,limb.Hand);
        }
        if(!limb.CanReach(limb.Point)){limb.Planted=false;return;}
        if(limb.Hand&&!stairs)
        {
            Vector3 along=Vector3.ProjectOnPlane(actor.transform.forward,outward).normalized;
            limb.BracePalm(limb.Point+outward*.052f*actor.transform.lossyScale.x,outward,along,
                actor.transform.right*(limb==limbs[2]?-.65f:.65f)-actor.transform.forward*.6f-outward*.45f,1);
        }
        else limb.Solve(limb.Point);
    }

    sealed class Limb
    {
        readonly Transform upper,lower;
        readonly Transform middle,index,pinky;
        readonly bool right;
        internal Transform Knee=>lower;
        internal Vector3 Shoulder=>upper.position;
        internal readonly Transform Tip;
        internal readonly bool Hand;
        internal Vector3 Point;
        internal bool Planted;
        internal Quaternion WindowTurnRotation;
        internal Limb(Transform upper,Transform lower,Transform tip,bool hand,Transform middle,Transform index,Transform pinky,bool right)
        {
            this.upper=upper;this.lower=lower;Tip=tip;Hand=hand;
            this.middle=middle;this.index=index;this.pinky=pinky;this.right=right;
        }

        internal bool CanReach(Vector3 point)=>Vector3.Distance(upper.position,point)<=
            Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,Tip.position)-.005f;

        internal void BracePalm(Vector3 surface,Vector3 towardSurface,Vector3 alongSurface,Vector3 elbowBend,float weight)
        {
            if(weight<=0||middle==null||index==null||pinky==null)return;
            var fingers=middle.position-Tip.position;
            var normal=Vector3.Cross(fingers,index.position-pinky.position)*(right?1:-1);
            if(normal.sqrMagnitude<.0000001f)return;
            var align=Quaternion.LookRotation(alongSurface,towardSurface)*Quaternion.Inverse(Quaternion.LookRotation(fingers,normal));
            var rotation=align*Tip.rotation;
            var wrist=surface-align*(fingers*.58f)-towardSurface*.023f;
            Solve(Vector3.Lerp(Tip.position,wrist,weight),elbowBend);
            Tip.rotation=Quaternion.Slerp(Tip.rotation,rotation,weight);
        }

        internal void FitUnder(float ceiling)
        {
            var ankle=Tip.position;
            var toes=middle!=null?middle.position-ankle:Vector3.zero;
            float highest=Mathf.Max(ankle.y+.103f,ankle.y+toes.y*1.42f+.065f,ankle.y-toes.y*.50f+.078f);
            if(highest<=ceiling&&lower.position.y+.102f<=ceiling)return;
            var facing=Tip.rotation;
            ankle.y-=Mathf.Max(0,highest-ceiling);
            var pole=lower.position-upper.position;
            if(lower.position.y>ceiling-.102f)pole.y-=Mathf.Max(.12f,lower.position.y+.102f-ceiling);
            Solve(ankle,pole);
            Tip.rotation=facing;
        }

        internal void BraceFoot(Vector3 point,Vector3 side,Vector3 forward,float weight,Vector3? bendHint=null)
        {
            var rotation=Tip.rotation;
            if(middle!=null)
            {
                var toes=middle.position-Tip.position;
                var sole=Vector3.ProjectOnPlane(Tip.position-lower.position,toes);
                if(sole.sqrMagnitude>.0001f)
                    rotation=Quaternion.LookRotation(forward,side)*Quaternion.Inverse(Quaternion.LookRotation(toes,sole))*rotation;
            }
            Solve(Vector3.Lerp(Tip.position,point-side*.085f,weight),bendHint??(Vector3.down-forward*.45f));
            Tip.rotation=Quaternion.Slerp(Tip.rotation,rotation,weight);
        }

        internal void Solve(Vector3 point,Vector3? bendHint=null)
        {
            Vector3 hip=upper.position;
            Vector3 knee=lower.position;
            Vector3 foot=Tip.position;
            Vector3 ray=point-hip;
            float upperLength=Vector3.Distance(hip,knee);
            float lowerLength=Vector3.Distance(knee,foot);
            if(ray.sqrMagnitude<.0001f||upperLength<.01f||lowerLength<.01f)return;
            Vector3 direction=ray.normalized;
            float distance=Mathf.Clamp(ray.magnitude,Mathf.Abs(upperLength-lowerLength)+.006f,upperLength+lowerLength-.006f);
            Vector3 bend=Vector3.ProjectOnPlane(bendHint??(knee-hip),direction);
            if(bend.sqrMagnitude<.0001f)return;
            float along=(upperLength*upperLength+distance*distance-lowerLength*lowerLength)/(2*distance);
            Vector3 hinge=hip+direction*along+bend.normalized*Mathf.Sqrt(Mathf.Max(0,upperLength*upperLength-along*along));
            var original=Tip.rotation;
            upper.rotation=Quaternion.FromToRotation(knee-hip,hinge-hip)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(Tip.position-lower.position,hip+direction*distance-lower.position)*lower.rotation;
            Tip.rotation=original;
        }
    }
}
