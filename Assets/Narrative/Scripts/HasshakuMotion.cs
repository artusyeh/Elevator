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
    AnimationClip current;
    float phase,fade;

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

    internal HasshakuMotion(Animator animator,Action<Vector3,bool> contactSound,bool manualSampling=true)
    {
        actor=animator;
        originalClips=actor.runtimeAnimatorController?.animationClips??Array.Empty<AnimationClip>();
        this.contactSound=contactSound;
        var bones=actor.GetComponentsInChildren<Transform>(true);
        joints=bones.Where(bone=>bone.name.StartsWith("DEF_",StringComparison.Ordinal)).ToArray();
        previousRotations=new Quaternion[joints.Length];
        previousPositions=new Vector3[joints.Length];
        limbs=new[]{Bind("L",false),Bind("R",false),Bind("L",true),Bind("R",true)};
        if(manualSampling)actor.enabled=false;

        Limb Bind(string side,bool hand)
        {
            Transform Bone(string part)=>bones.FirstOrDefault(bone=>bone.name=="DEF_"+part+"."+side);
            var upper=Bone(hand?"UpperArm":"Thigh");
            var lower=Bone(hand?"Forearm":"Shin");
            var tip=Bone(hand?"Hand":"Foot");
            return upper!=null&&lower!=null&&tip!=null?new Limb(upper,lower,tip,hand,
                hand?Bone("Middle01"):null,hand?Bone("Index01"):null,hand?Bone("Pinky01"):null,side=="R"):null;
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
        var pelvis=joints.FirstOrDefault(bone=>bone.name=="DEF_Pelvis");
        var spine=joints.FirstOrDefault(bone=>bone.name=="DEF_Spine01");
        if(pelvis==null||spine==null)return;

        spine.rotation=Quaternion.AngleAxis(leanDegrees,Vector3.Cross(Vector3.up,facing))*spine.rotation;
        LowerWithPlantedFeet(Mathf.Max(0,hat.bounds.max.y-ceiling));
    }

    internal void LowerWithPlantedFeet(float amount)
    {
        if(amount<=0)return;
        var pelvis=joints.FirstOrDefault(bone=>bone.name=="DEF_Pelvis");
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
        if(fade>=1)return;
        float blend=Mathf.SmoothStep(0,1,fade);
        for(int i=0;i<joints.Length;i++)
        {
            joints[i].localRotation=Quaternion.Slerp(previousRotations[i],joints[i].localRotation,blend);
            joints[i].localPosition=Vector3.Lerp(previousPositions[i],joints[i].localPosition,blend);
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

    internal void SurfaceContacts(bool ceiling,Transform root)
    {
        float stance=SupportDuration(ceiling?HasshakuMove.CeilingCrawl:HasshakuMove.WallStraddle);
        float handPhase=ceiling?.55f:.67f;
        for(int i=0;i<limbs.Length;i++)
        {
            var limb=limbs[i];
            if(limb==null)continue;
            float offset=(i%2==0?0:.5f)+(limb.Hand?handPhase:0);
            var outward=ceiling?Vector3.up:root.right*(i%2==0?-1:1);
            UpdatePlant(limb,Mathf.Repeat(phase+offset,1)<(limb.Hand?stance-.025f:stance),outward);
        }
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
            float jointClearance=limb.Hand?.046f:outward==Vector3.down?.082f:.072f;
            limb.Point=surface.point+surface.normal*jointClearance;
            if(!limb.CanReach(limb.Point))return;
            limb.Planted=true;
            contactSound?.Invoke(surface.point,limb.Hand);
        }
        if(!limb.CanReach(limb.Point)){limb.Planted=false;return;}
        limb.Solve(limb.Point);
    }

    sealed class Limb
    {
        readonly Transform upper,lower;
        readonly Transform middle,index,pinky;
        readonly bool right;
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
