using System;
using System.Linq;
using UnityEngine;

internal sealed class HallwayEntity : MonoBehaviour
{
    HasshakuPlacement placement;
    Animator actor;
    AnimationClip walk, crouch;
    Transform[] legs,headAndSpine;
    Transform head;
    Renderer hat;
    Vector3 faceInHead;
    Quaternion windowTurnStart,windowTurnEnd;
    Quaternion[] walkingLegs,standingTorso;
    AudioSource[] steps;
    AudioClip[] boots, surfaceSounds;
    HasshakuMotion motion;
    readonly RaycastHit[] sightHits=new RaycastHit[16];
    Vector3 floor;
    float phase,clearanceRefresh,ceiling=2.8f;
    float renderedHeight,stairVelocity,stairEntryTime;
    bool onStairFlight;
    int footstep;

    internal Vector3 Floor => floor;
    internal HasshakuMove Movement {get;private set;}
    internal string CurrentMotion=>motion?.ClipName;
    internal float MotionPhase=>motion?.Phase??0;
    internal bool StairEntryFinished=>stairEntryTime>=.58f;

    internal void SetCameraOnly(PhoneCameraSubject.Appearance appearance)
    {
        var subject=gameObject.AddComponent<PhoneCameraSubject>();
        subject.appearance=appearance;
        placement.reactionEnabled=false;
    }

    internal static HallwayEntity Spawn(Transform parent,Vector3 at,Vector3 forward,bool revealFace=false,bool openFace=false)
    {
        var media=Resources.Load<NightThreeAssets>("Night 3/Media");
        var source=media?.figure;
        if(source==null)return null;
        var model=Instantiate(source,parent,false);
        model.name="Hasshaku-sama · hallway";
        model.transform.rotation=Quaternion.LookRotation(forward);
        media.FitCloseHair(model,revealFace&&openFace);
        return Attach(model,at,HasshakuPlacement.Fit(model,HasshakuPlacement.IndoorHeight),startInRestPose:true);
    }

    internal static HallwayEntity Attach(GameObject model,Vector3 at,HasshakuPlacement placement,bool startInRestPose=false)
    {
        var entity=model.AddComponent<HallwayEntity>();
        entity.floor=at;
        entity.placement=placement;
        entity.hat=model.GetComponentsInChildren<Renderer>(true).FirstOrDefault(item=>item.name=="Hat");
        foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        entity.actor=model.GetComponentInChildren<Animator>();
        if(entity.actor!=null)
        {
            var clips=entity.actor.runtimeAnimatorController?.animationClips;
            entity.walk=clips?.FirstOrDefault(clip=>clip.name=="SlowWalk");
            entity.crouch=clips?.FirstOrDefault(clip=>clip.name=="BendDown");
            var joints=entity.actor.GetComponentsInChildren<Transform>(true);
            entity.head=joints.FirstOrDefault(joint=>joint.name=="DEF_Head");
            if(entity.head!=null)entity.faceInHead=entity.head.InverseTransformDirection(model.transform.forward);
            entity.legs=joints.Where(t=>t.name.StartsWith("DEF_")&&(t.name.Contains("Thigh")||
                t.name.Contains("Shin")||t.name.Contains("Foot")||t.name.Contains("Toes"))).ToArray();
            entity.walkingLegs=new Quaternion[entity.legs.Length];
            entity.headAndSpine=joints.Where(t=>t.name is "DEF_Head" or "DEF_Chest" or "DEF_Neck").ToArray();
            entity.standingTorso=entity.headAndSpine.Select(t=>t.localRotation).ToArray();
            entity.actor.enabled=false;
            entity.motion=new HasshakuMotion(entity.actor,entity.PlayContact);
        }
        entity.steps=new AudioSource[4];
        for(int index=0;index<entity.steps.Length;index++)
        {
            var contact=new GameObject("Limb contact "+(index+1));
            contact.transform.SetParent(model.transform,false);
            var sourceAudio=contact.AddComponent<AudioSource>();
            sourceAudio.playOnAwake=false;
            sourceAudio.spatialBlend=1;
            sourceAudio.minDistance=1.5f;
            sourceAudio.maxDistance=15;
            GameOptions.Route(sourceAudio,"Effects");
            entity.steps[index]=sourceAudio;
        }
        entity.boots=Enumerable.Range(1,5).Select(i=>Resources.Load<AudioClip>($"Audio/Entity/Figure Footstep {i:00}"))
            .Where(clip=>clip!=null).ToArray();
        entity.surfaceSounds=Enumerable.Range(1,3).Select(i=>Resources.Load<AudioClip>($"Audio/Alley/Passage Metal {i}"))
            .Where(clip=>clip!=null).ToArray();
        if(startInRestPose)entity.Pose(0,1);
        return entity;
    }

    internal Transform TurnFaceToward(Vector3 observer)
    {
        if(head==null)return null;
        var desired=observer-head.position;
        if(desired.sqrMagnitude<.01f)return head;
        var correction=Quaternion.FromToRotation(head.TransformDirection(faceInHead),desired);
        head.rotation=Quaternion.RotateTowards(Quaternion.identity,correction,37)*head.rotation;
        return head;
    }

    internal void SetPosture(Vector3 heading,float bend)
    {
        heading=Vector3.ProjectOnPlane(heading,Vector3.up);
        if(heading.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(heading);
        Pose(0,Mathf.Clamp01(bend));
    }

    internal void PlayPose(string clip,float dt,bool loop=false,float? position=null)
    {
        placement.PlaceOnSurface(floor,Vector3.up);
        motion?.Sample(clip,dt,loop:loop,position:position);
        if(clip!="WindowBend")FitHeadroom();
        motion?.KeepFabricAboveFloor(floor.y);
    }

    internal Vector3 PoseFeeding(Vector3 mouthTarget,Vector3 grip,Vector3 facing,float settle,float dt)
    {
        placement.PlaceOnSurface(floor,Vector3.up);
        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(facing),280f*dt);
        if(motion==null)return mouthTarget;
        motion.Sample("SpiderCrawl",dt,position:.19f);
        var mouth=motion.BraceFeeding(mouthTarget,grip,floor,faceInHead,settle);
        motion.KeepFabricAboveFloor(floor.y);
        return mouth;
    }

    internal void BeginWindowTurn(Vector3 facing)
    {
        windowTurnStart=transform.rotation;
        windowTurnEnd=Quaternion.LookRotation(facing);
        motion?.BeginWindowTurn(floor,windowTurnStart,windowTurnEnd);
    }

    internal Transform PoseAtWindow(Vector3 observer,Bounds pane,Vector3? ceilingHand,Vector3 sillHand,
        float leftStep,float rightStep,float bend,float gaze,float dt)
    {
        if(head==null){SetPosture(Vector3.left,Mathf.Lerp(.65f,1,bend));return null;}
        float turn=.49f*Mathf.SmoothStep(0,1,leftStep)+.51f*Mathf.SmoothStep(0,1,rightStep);
        transform.rotation=Quaternion.Slerp(windowTurnStart,windowTurnEnd,turn);
        PlayPose("WindowBend",dt,position:Mathf.Lerp(.10f,.78f,bend));
        motion?.LeanWindowTorso(transform.forward,13f*bend);
        float lower=Mathf.Max(head.position.y-(pane.center.y+.21f),
            hat!=null&&ceilingHand.HasValue?hat.bounds.max.y-(ceilingHand.Value.y-.08f):0);
        motion?.LowerWithPlantedFeet(Mathf.Clamp(lower,0,.69f)*bend);
        var faceDirection=head.TransformDirection(faceInHead);
        var desired=observer-head.position;
        if(desired.sqrMagnitude>.01f&&gaze>0)
        {
            var look=Quaternion.FromToRotation(faceDirection,desired);
            head.rotation=Quaternion.RotateTowards(Quaternion.identity,look,42f*gaze)*head.rotation;
            head.rotation=Quaternion.AngleAxis(-27f*gaze,head.TransformDirection(faceInHead))*head.rotation;
        }
        float leadingEdge=head.position.x-.31f;
        if(hat!=null)leadingEdge=Mathf.Min(leadingEdge,hat.bounds.min.x);
        foreach(var part in headAndSpine)leadingEdge=Mathf.Min(leadingEdge,part.position.x-.22f);
        transform.position+=Vector3.right*Mathf.Max(0,pane.max.x+.10f-leadingEdge);
        motion?.PlaceWindowFeet(leftStep,rightStep,transform.forward);
        motion?.BraceAtWindow(ceilingHand,sillHand,bend*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.74f,leftStep)),
            bend*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.94f,rightStep)));
        motion?.KeepFabricAboveFloor(floor.y);
        return head;
    }

    internal void SurfacePose(string clip,Vector3 support,Vector3 normal,Vector3 forward,float travel,float dt,
        bool ceilingCrawl=false,bool wallStraddle=false,float? progress=null)
    {
        var surfaceMove=ceilingCrawl?HasshakuMove.CeilingCrawl:HasshakuMove.WallStraddle;
        float stride=HasshakuMotion.Stride(surfaceMove)*transform.lossyScale.x;
        var heading=Vector3.ProjectOnPlane(forward,normal);
        if(heading.sqrMagnitude<.0001f)heading=Vector3.Cross(transform.right,normal);
        if(heading.sqrMagnitude<.0001f)return;
        var turn=Quaternion.LookRotation(heading,normal);
        transform.rotation=Quaternion.RotateTowards(transform.rotation,turn,dt*(progress.HasValue?660f:285f));
        placement.PlaceOnSurface(support,normal);
        motion?.Sample(clip,dt,travel,progress.HasValue?0:stride,!progress.HasValue,progress);
        if(ceilingCrawl||wallStraddle)
        {
            Movement=surfaceMove;
            motion?.SurfaceContacts(ceilingCrawl,transform);
        }
        else if(clip is "GroundToWall" or "WallToCeiling" or "CeilingToGround")
            motion?.FitTransfer(floor,forward,hat);
        motion?.KeepFeetBelowCeiling(floor);
        motion?.KeepFabricAboveFloor(floor.y);
    }

    internal void BraceEntrance(Transform cabin,float dt)
    {
        float alignment=Mathf.Clamp01((Vector3.Dot(transform.up,Vector3.up)+1)*.5f);
        motion?.BraceEntrance(cabin,Mathf.Sin(alignment*Mathf.PI));
    }

    internal bool CabinCapture {get;set;}

    internal void CabinPose(Transform cabin,Vector3 point,Vector3 target,float dt,float enter,float reach,float brace)
    {
        floor=point;
        transform.rotation=Quaternion.RotateTowards(transform.rotation,cabin.rotation,245f*dt);
        placement.PlaceOnSurface(floor,Vector3.up);
        Movement=HasshakuMove.ConfinedElevator;
        if(enter<1)motion?.Sample("ElevatorEntry",dt,position:enter);
        else if(reach>0||CabinCapture)motion?.Sample("ElevatorIntrusion",dt,position:.13f+.56f*reach);
        else motion?.Sample("ConfinedElevator",dt,loop:true);
        // The sill lintel is lower than the cabin roof.
        if(hat!=null)motion?.FitStandingBend(hat,cabin.position.y+2.01f,cabin.forward,18);
        if(head!=null)
        {
            float depth=cabin.InverseTransformPoint(head.position).z;
            float limit=Mathf.Clamp(cabin.InverseTransformPoint(target).z-.61f,-.15f,.60f);
            transform.position-=cabin.forward*Mathf.Clamp(depth-limit,0,.62f);
        }
        var eyeLine=target+Vector3.up*(.30f*reach);
        TurnFaceToward(eyeLine);
        if(hat!=null)motion?.LowerWithPlantedFeet(Mathf.Max(0,hat.bounds.max.y-cabin.position.y-2.04f));
        motion?.DoorContact(cabin,target,brace,reach);
    }

    internal void FinishSurface(Vector3 ground,Vector3 facing)
    {
        floor=ground;
        transform.rotation=Quaternion.LookRotation(facing);
        placement.PlaceOnSurface(ground,Vector3.up);
        motion?.ResetContacts();
        clearanceRefresh=0;
    }

    internal void TrackSurfaceFloor(Vector3 ground)
    {
        floor=ground;
        clearanceRefresh=0;
    }

    internal bool Step(Vector3 goal,float speed,float dt,float bend=1,bool onStairs=false,
        HasshakuMove move=HasshakuMove.Automatic,float playbackSpeed=1,float anticipation=-1)
    {
        if(move==HasshakuMove.Automatic)
            move=onStairs?HasshakuMove.StaircaseTraversal:
                bend<.33f&&CeilingClearance()>3f?HasshakuMove.Upright:HasshakuMove.Hunched;
        var offset=Vector3.ProjectOnPlane(goal-floor,Vector3.up);
        if(offset.sqrMagnitude<.00000001f)return false;
        var direction=offset.normalized;
        bool stairChase=onStairs&&move is HasshakuMove.StaircaseEnter or HasshakuMove.StaircaseChase or HasshakuMove.FastSpiderCrawl;
        if(!stairChase&&(onStairs||move is HasshakuMove.FrenziedSprint or HasshakuMove.HunchedSprint or HasshakuMove.FastSpiderCrawl))
            speed*=Mathf.Lerp(1f,onStairs?.40f:.52f,Mathf.InverseLerp(28f,100f,Vector3.Angle(transform.forward,direction)));
        float length=Mathf.Min(offset.magnitude,speed*dt);
        if(length<.0001f)return false;
        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),dt*215);
        bool low=move is HasshakuMove.SpiderCrawl or HasshakuMove.FastSpiderCrawl or HasshakuMove.ElevatorEntry
            or HasshakuMove.StaircaseEnter or HasshakuMove.StaircaseChase or HasshakuMove.ConfinedElevator;
        float radius=onStairs?.19f:.25f;
        if(Obstructed(onStairs?.68f:.42f)||Obstructed(low?1f:onStairs?1.37f:1.56f))
        {
            if(!onStairs)PlayPose("ThreatenedPosture",dt);
            return false;
        }
        var next=floor+direction*length;
        float probe=onStairs?.39f:.34f;
        bool Tread(Vector3 point,out RaycastHit hit)=>
            Physics.Raycast(point+Vector3.up*probe,Vector3.down,out hit,onStairs?.79f:.72f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y>=.66f;
        // At the shared tread/riser edge the mesh can return a vertical normal.
        // Sample the sole either side without changing stride or bypassing the wall sweep.
        if(!Tread(next,out var ground)&&(!onStairs||
            !Tread(next+direction*.035f,out ground)&&!Tread(next-direction*.035f,out ground)))return false;
        next.y=ground.point.y;
        floor=next;
        AnimateStep(move,length,dt,playbackSpeed,onStairs,anticipation);
        return true;

        bool Obstructed(float height)=>Physics.SphereCast(floor+Vector3.up*height,radius,direction,out var contact,length+.055f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&contact.normal.y<.60f;
    }

    internal float CeilingClearance()
    {
        if(Time.time<clearanceRefresh)return ceiling;
        clearanceRefresh=Time.time+.12f;
        ceiling=Physics.Raycast(floor+Vector3.up*.13f,Vector3.up,out var hit,6f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)?hit.distance+.13f:6.13f;
        return ceiling;
    }

    void AnimateStep(HasshakuMove move,float distance,float dt,float playbackSpeed,bool onStairs,float anticipation)
    {
        if(move==HasshakuMove.StaircaseEnter)
            stairEntryTime=(Movement==move?stairEntryTime:0)+dt;
        else stairEntryTime=0;
        Movement=move;
        string clip=move switch
        {
            HasshakuMove.Upright=>"SlowWalk",
            HasshakuMove.Hunched=>"HunchedWalk",
            _=>move.ToString()
        };
        var viewFloor=floor;
        if(onStairs||onStairFlight)
        {
            if(!onStairFlight){renderedHeight=transform.position.y;stairVelocity=0;}
            renderedHeight=Mathf.SmoothDamp(renderedHeight,floor.y,ref stairVelocity,.085f,4.5f,dt);
            viewFloor.y=renderedHeight;
        }
        onStairFlight=onStairs;
        placement.PlaceOnSurface(viewFloor,Vector3.up);
        if(anticipation>=0)
            motion?.Sample("ChaseAnticipation",dt,position:Mathf.Clamp01(anticipation));
        else if(move==HasshakuMove.StaircaseEnter)
            motion?.Sample(clip,dt,position:stairEntryTime/.58f);
        else
            motion?.Sample(clip,dt,distance*playbackSpeed,HasshakuMotion.Stride(move)*transform.lossyScale.x,
                loop:move!=HasshakuMove.ElevatorEntry);
        FitHeadroom();
        motion?.GroundContacts(move,distance);
        motion?.KeepFabricAboveFloor(viewFloor.y);
    }

    internal void CarryWithLift(Vector3 delta)
    {
        floor+=delta;
        transform.position+=delta;
        clearanceRefresh=0;
    }

    void FitHeadroom()=>motion?.FitGroundHeadroom(hat,floor.y,transform.forward);

    void PlayContact(Vector3 point,bool hand)
    {
        var collection=(hand||Movement is HasshakuMove.WallStraddle or HasshakuMove.CeilingCrawl)&&surfaceSounds.Length>0?
            surfaceSounds:boots;
        if(collection.Length==0)return;
        var source=steps[footstep%steps.Length];
        source.transform.position=point;
        float gain=Movement is HasshakuMove.FrenziedSprint or HasshakuMove.HunchedSprint?.73f:hand?.38f:.48f;
        if(placement.reactionEnabled)source.PlayOneShot(collection[footstep++%collection.Length],gain);
    }

    void Pose(float travel,float bend,float cyclesPerMetre=.57f)
    {
        if(walk!=null&&actor!=null&&crouch!=null)
        {
            phase=Mathf.Repeat(phase+travel*cyclesPerMetre,1);
            walk.SampleAnimation(actor.gameObject,phase*walk.length);
            for(int i=0;i<legs.Length;i++)walkingLegs[i]=legs[i].localRotation;
            bool cramped=Physics.Raycast(floor+Vector3.up*1.23f,Vector3.up,out var ceiling,1.6f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&ceiling.point.y-floor.y<2.31f;
            float posture=cramped?Mathf.Max(.92f,bend):bend;
            crouch.SampleAnimation(actor.gameObject,Mathf.Lerp(.16f,.98f,posture)*crouch.length);
            for(int i=0;i<legs.Length;i++)legs[i].localRotation=walkingLegs[i];
            if(cramped)
                for(int i=0;i<headAndSpine.Length;i++)
                    headAndSpine[i].localRotation=Quaternion.Slerp(standingTorso[i],headAndSpine[i].localRotation,.99f);
        }
        placement.Place(floor);
        FitHeadroom();
        motion?.KeepFabricAboveFloor(floor.y);
    }

    internal bool CanSee(InteractionScanner player,float range,float cone,bool fromSurface=false)
    {
        bool low=Movement is HasshakuMove.SpiderCrawl or HasshakuMove.FastSpiderCrawl or HasshakuMove.StaircaseEnter
            or HasshakuMove.StaircaseChase;
        var from=(low||fromSurface)&&head!=null?head.position:floor+Vector3.up*1.64f;
        return ClearView(player,from,range,cone);
    }

    internal bool CanReachPlayer(InteractionScanner player,float reach=1.20f,bool fromSurface=false)
    {
        var from=fromSurface&&head!=null?head.position:floor+Vector3.up*.90f;
        return ClearView(player,from,reach,100);
    }

    bool ClearView(InteractionScanner player,Vector3 from,float range,float cone)
    {
        var at=player.transform.position+Vector3.up*1.12f-from;
        if(at.sqrMagnitude>range*range||Vector3.Angle(transform.forward,at)>cone)return false;
        int hits=Physics.RaycastNonAlloc(from,at.normalized,sightHits,at.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        if(hits==sightHits.Length)return false;
        for(int i=0;i<hits;i++)
            if(!sightHits[i].transform.IsChildOf(player.transform)&&!sightHits[i].transform.IsChildOf(transform))return false;
        return true;
    }
}
