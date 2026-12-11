using System;
using UnityEngine;

internal sealed class HasshakuSurfaceRoute
{
    internal enum Form { WallStraddle, Ceiling }
    internal readonly struct Lane
    {
        internal readonly string Label;
        internal readonly Vector3 A,B;
        internal readonly bool ApprovedForGameplay;
        internal Lane(string label,Vector3 a,Vector3 b,bool approvedForGameplay=false)
        {Label=label;A=a;B=b;ApprovedForGameplay=approvedForGameplay;}
    }

    internal static readonly Lane[] Lanes=
    {
        new("1F lift corridor",new Vector3(0,.045f,7.1f),new Vector3(0,.045f,9.42f)),
        new("4F residential corridor",new Vector3(0,8.745f,5.85f),new Vector3(0,8.745f,8.25f),true),
        new("5F residential corridor",new Vector3(0,11.645f,5.93f),new Vector3(0,11.645f,8.33f)),
        new("6F residential corridor",new Vector3(0,14.545f,5.84f),new Vector3(0,14.545f,8.24f)),
        new("6F storage aisle",new Vector3(4.28f,14.545f,3.72f),new Vector3(4.28f,14.545f,4.67f),true),
        new("B1 service corridor",new Vector3(0,-2.86f,5.15f),new Vector3(0,-2.86f,7.40f)),
        new("Stairwell landing",new Vector3(-3.74f,10.15f,12.92f),new Vector3(-2.86f,10.15f,12.92f))
    };

    internal Vector3 Start=>start;
    internal Vector3 End=>end;
    internal Form Kind=>form;
    internal string Stage {get;private set;}="Approach";
    internal bool AboveFloor {get;private set;}
    Vector3 start,end,topStart,topEnd;
    readonly Vector3 forward,wallNormal;
    internal void Rebase(Vector3 offset){start+=offset;end+=offset;topStart+=offset;topEnd+=offset;}
    readonly float duration;
    readonly Form form;
    float time;

    HasshakuSurfaceRoute(Form form,Vector3 start,Vector3 end,Vector3 wallNormal,Vector3 topStart,Vector3 topEnd,float speed)
    {
        this.form=form;
        this.start=start;
        this.end=end;
        this.wallNormal=wallNormal;
        this.topStart=topStart;
        this.topEnd=topEnd;
        forward=Vector3.ProjectOnPlane(end-start,Vector3.up).normalized;
        duration=Vector3.Distance(start,end)/Mathf.Clamp(speed,.55f,2.20f);
    }

    internal static bool FindNear(Vector3 from,Vector3 toward,Form form,float speed,out HasshakuSurfaceRoute route)
    {
        foreach(var lane in Lanes)
        {
            bool reverse=(from-lane.B).sqrMagnitude<(from-lane.A).sqrMagnitude;
            var start=reverse?lane.B:lane.A;
            var end=reverse?lane.A:lane.B;
            if((from-start).sqrMagnitude>.49f*.49f||
               Vector3.Dot(toward-from,end-start)<.25f)continue;
            if(TryBuild(lane,form,speed,out route,reverse))return true;
        }
        route=null;
        return false;
    }

    internal static bool TryBuild(Lane lane,Form form,float speed,out HasshakuSurfaceRoute route,
        bool reverse=false,bool preview=false)
    {
        route=null;
        if(!preview&&!lane.ApprovedForGameplay)return false;
        var start=reverse?lane.B:lane.A;
        var end=reverse?lane.A:lane.B;
        Vector3 direction=Vector3.ProjectOnPlane(end-start,Vector3.up).normalized;
        if(direction.sqrMagnitude<.1f)return false;
        Vector3 sideways=Vector3.Cross(Vector3.up,direction);
        Vector3 topStart=default,topEnd=default;
        float leftLimit=0,rightLimit=0;
        for(int sample=0;sample<=8;sample++)
        {
            Vector3 point=Vector3.Lerp(start,end,sample/8f);
            if(!GroundAt(point,out var ground))return false;
            if(sample==0)start=ground;
            if(sample==8)end=ground;
            var low=ground+Vector3.up*.95f;
            if(form==Form.Ceiling)
            {
                if(!Physics.Raycast(low,Vector3.up,out var ceiling,2.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                   ceiling.distance<1.30f||Vector3.Dot(ceiling.normal,Vector3.down)<.84f)return false;
                var body=ceiling.point+Vector3.down*.52f;
                if(Physics.CheckSphere(body,.26f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                if(sample==0)topStart=ceiling.point+Vector3.down*.058f;
                else if(Mathf.Abs(ceiling.point.y-topStart.y)>.18f)return false;
                if(sample==8)topEnd=ceiling.point+Vector3.down*.058f;
                if(sample==0||sample==8)
                {
                    float left=SideWall(low,-sideways,2.15f);
                    float right=SideWall(low,sideways,2.15f);
                    if(sample==0){leftLimit=left;rightLimit=right;}
                    else{leftLimit=Mathf.Max(leftLimit,left);rightLimit=Mathf.Max(rightLimit,right);}
                }
            }
            else
            {
                float left=SideWall(low,-sideways,1.46f);
                float right=SideWall(low,sideways,1.46f);
                if(left<.53f||right<.53f||left+right>2.54f)return false;
                if(sample==0){leftLimit=left;rightLimit=right;}
                else if(Mathf.Abs(left-leftLimit)>.17f||Mathf.Abs(right-rightLimit)>.17f)return false;
            }
        }
        Vector3 normal=leftLimit<rightLimit?sideways:-sideways;
        if(form==Form.Ceiling&&Mathf.Min(leftLimit,rightLimit)>2.1f)return false;
        route=new HasshakuSurfaceRoute(form,start,end,normal,topStart,topEnd,speed);
        return true;
    }

    internal bool Tick(HallwayEntity entity,float dt)
    {
        const float brace=.34f,climb=1.08f,corner=.87f,descent=.94f;
        float before=time;
        time+=dt;
        float entry=form==Form.Ceiling?climb+corner:climb;
        if(time<brace)
        {
            Stage="Establish hand contact";
            Move("GroundToWall",start,Vector3.up,dt,progress:Mathf.InverseLerp(0,brace,time)*.32f);
        }
        else if(time<climb)
        {
            Stage="Raise from wall support";
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(brace,climb,time));
            Vector3 lift=Vector3.up*(form==Form.Ceiling?1.25f:.42f);
            Vector3 shift=form==Form.Ceiling?-wallNormal*.42f:Vector3.zero;
            Vector3 normal=form==Form.Ceiling?Vector3.Slerp(Vector3.up,wallNormal,t):Vector3.up;
            Move("GroundToWall",start+(lift+shift)*t,normal,dt,progress:Mathf.Lerp(.32f,1,t));
        }
        else if(form==Form.Ceiling&&time<entry)
        {
            Stage="Wall to ceiling";
            float t=Mathf.SmoothStep(0,1,(time-climb)/corner);
            Move("WallToCeiling",Vector3.Lerp(start+Vector3.up*1.25f-wallNormal*.42f,topStart,t),
                Vector3.Slerp(wallNormal,Vector3.down,t),dt,progress:t);
        }
        else if(time<entry+duration)
        {
            bool overhead=form==Form.Ceiling;
            Stage=overhead?"Ceiling crawl":"Wall straddle";
            float t=Mathf.Clamp01((time-entry)/duration);
            float distance=(t-Mathf.Clamp01((before-entry)/duration))*Vector3.Distance(start,end);
            var support=overhead?Vector3.Lerp(topStart,topEnd,t):Vector3.Lerp(start,end,t)+Vector3.up*.42f;
            Move(overhead?"CeilingCrawl":"WallStraddle",support,overhead?Vector3.down:Vector3.up,dt,distance);
        }
        else
        {
            Stage=form==Form.Ceiling?"Transfer back through wall support":"Ground contact";
            float t=Mathf.Clamp01((time-entry-duration)/descent);
            Vector3 from=form==Form.Ceiling?topEnd:end+Vector3.up*.42f;
            Vector3 normal=form==Form.Ceiling?Vector3.Slerp(Vector3.down,wallNormal,t*2):Vector3.up;
            if(form==Form.Ceiling&&t>.5f)normal=Vector3.Slerp(wallNormal,Vector3.up,t*2-1);
            Vector3 onWall=end+Vector3.up*1.20f-wallNormal*.34f;
            Vector3 support=form!=Form.Ceiling?Vector3.Lerp(from,end,t):t<.5f?
                Vector3.Lerp(from,onWall,Mathf.SmoothStep(0,1,t*2)):
                Vector3.Lerp(onWall,end,Mathf.SmoothStep(0,1,t*2-1));
            Move("CeilingToGround",support,normal,dt,progress:t);
            if(t>=1){entity.FinishSurface(end,forward);AboveFloor=false;return false;}
        }
        AboveFloor=true;
        return true;

        void Move(string clip,Vector3 point,Vector3 normal,float seconds,float distance=0,float? progress=null)
            =>entity.SurfacePose(clip,point,normal,forward,distance,seconds,
                clip=="CeilingCrawl",clip=="WallStraddle",progress);
    }

    static bool GroundAt(Vector3 at,out Vector3 grounded)
    {
        grounded=at;
        if(!Physics.Raycast(at+Vector3.up*.32f,Vector3.down,out var floor,.65f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
           floor.normal.y<.80f||Mathf.Abs(floor.point.y-at.y)>.16f)return false;
        grounded=floor.point;
        return true;
    }

    static float SideWall(Vector3 from,Vector3 direction,float distance)
        =>Physics.Raycast(from,direction,out var hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
            Vector3.Dot(hit.normal,-direction)>.84f?hit.distance:float.PositiveInfinity;

    // The final-night patrol follows a live target while mounted. The short
    // authored routes above remain available for individual apparitions.
    internal sealed class Corridor
    {
        readonly struct Support
        {
            internal readonly Vector3 Point,Normal,Wall;
            internal readonly Form Kind;
            internal Support(Vector3 point,Vector3 normal,Vector3 wall,Form kind)
            {Point=point;Normal=normal;Wall=wall;Kind=kind;}
            internal Support Offset(Vector3 delta)=>new(Point+delta,Normal,Wall,Kind);
            internal Vector3 Body=>Point+Normal*(Kind==Form.Ceiling?.49f:.72f);
        }

        enum Phase { Ground, Climb, Crawl, Descend }
        Phase phase;
        Support contact;
        Vector3 facing=Vector3.forward;
        float time;
        internal bool AboveFloor=>phase!=Phase.Ground;
        internal bool Transitioning=>phase is Phase.Climb or Phase.Descend;
        internal string Stage=>phase switch
        {
            Phase.Climb=>"Climb to corridor surface",
            Phase.Crawl=>contact.Kind==Form.Ceiling?"Ceiling crawl":"Wall straddle",
            Phase.Descend=>"Climb down to ground",
            _=>null
        };
        internal string CaptureMotion=>contact.Kind==Form.Ceiling?"CeilingDrop":"WallInterception";

        internal void Rebase(Vector3 offset)=>contact=contact.Offset(offset);

        internal bool Step(HallwayEntity entity,Vector3 target,float speed,float dt,bool allowSurface,out bool moved)
        {
            moved=false;
            var ground=entity.Floor;
            var offset=Vector3.ProjectOnPlane(target-ground,Vector3.up);
            if(offset.sqrMagnitude>.0004f)facing=offset.normalized;
            var ahead=ground+facing*Mathf.Min(.44f,offset.magnitude);
            bool inside=allowSurface&&InsideCorridor(ground)&&InsideCorridor(ahead);
            if(phase==Phase.Ground)
            {
                if(!inside||!ProbeSupport(ground,out contact))return false;
                phase=Phase.Climb;
                time=0;
            }
            if(phase==Phase.Climb&&!inside)
            {
                // Finish the mount before reversing it so the pose stays continuous.
                facing=Vector3.ProjectOnPlane(entity.transform.forward,Vector3.up).normalized;
            }
            if(phase==Phase.Crawl&&!inside){phase=Phase.Descend;time=0;}

            if(phase==Phase.Climb)
            {
                time+=dt;
                float duration=contact.Kind==Form.Ceiling?1.45f:.82f;
                Transfer(entity,ground,Mathf.Clamp01(time/duration),true,dt);
                if(time>=duration){phase=Phase.Crawl;time=0;}
                moved=true;
                return true;
            }
            if(phase==Phase.Descend)
            {
                time+=dt;
                float progress=Mathf.Clamp01(time/.91f);
                Transfer(entity,ground,1-progress,false,dt);
                if(progress>=1)
                {
                    phase=Phase.Ground;
                    entity.FinishSurface(ground,facing);
                }
                moved=true;
                return true;
            }

            float travel=Mathf.Min(offset.magnitude,speed*dt);
            if(travel>.0001f&&GroundAt(ground+facing*travel,out var next)&&ProbeSupport(next,out var nextContact))
            {
                var delta=nextContact.Body-contact.Body;
                if(delta.sqrMagnitude<.0001f||!Physics.SphereCast(contact.Body,.19f,delta.normalized,out _,
                       delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    float change=dt*5.5f;
                    contact=new Support(Vector3.MoveTowards(contact.Point,nextContact.Point,Mathf.Max(travel,delta.magnitude*change)),
                        Vector3.Slerp(contact.Normal,nextContact.Normal,change),nextContact.Wall,nextContact.Kind);
                    entity.TrackSurfaceFloor(next);
                    moved=true;
                }
            }
            if(!moved&&travel>.0001f&&ProbeSupport(ground,out var stationary)&&
               (contact.Point-stationary.Point).sqrMagnitude>.0025f)
                contact=new Support(Vector3.MoveTowards(contact.Point,stationary.Point,dt*2.4f),stationary.Normal,
                    stationary.Wall,stationary.Kind);
            bool roof=contact.Kind==Form.Ceiling;
            entity.SurfacePose(roof?"CeilingCrawl":"WallStraddle",contact.Point,contact.Normal,facing,moved?travel:0,dt,
                ceilingCrawl:roof,wallStraddle:!roof,progress:moved?null:entity.MotionPhase);
            return true;
        }

        void Transfer(HallwayEntity entity,Vector3 ground,float amount,bool climbing,float dt)
        {
            bool roof=contact.Kind==Form.Ceiling;
            const float corner=.55f;
            bool lowerPart=!roof||amount<corner;
            float t=roof?(lowerPart?amount/corner:(amount-corner)/(1-corner)):amount;
            float blend=Mathf.SmoothStep(0,1,t);
            var wallPoint=roof?ground+Vector3.up*1.18f-contact.Wall*.42f:contact.Point;
            var wallNormal=roof?contact.Wall:Vector3.up;
            var point=lowerPart?Vector3.Lerp(ground,wallPoint,blend):Vector3.Lerp(wallPoint,contact.Point,blend);
            var normal=lowerPart?Vector3.Slerp(Vector3.up,wallNormal,blend):Vector3.Slerp(wallNormal,contact.Normal,blend);
            string clip=climbing?(lowerPart?"GroundToWall":"WallToCeiling"):"CeilingToGround";
            entity.SurfacePose(clip,point,normal,facing,0,dt,progress:climbing?t:1-amount);
        }

        static bool InsideCorridor(Vector3 at)=>at.x is >-1.55f and <1.32f&&
            at.z> (at.y< -2.40f?3.70f:at.y<.50f?1.78f:2.03f)&&at.z<9.94f;

        static bool ProbeSupport(Vector3 ground,out Support support)
        {
            var ray=ground+Vector3.up*.94f;
            float left=SideWall(ray,Vector3.left,2.10f),right=SideWall(ray,Vector3.right,2.10f);
            Vector3 wall=left<=right?Vector3.right:Vector3.left;
            if(Physics.Raycast(ray,Vector3.up,out var roof,2.50f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
               roof.distance>1.17f&&roof.normal.y<-.80f)
            {
                support=new Support(roof.point+Vector3.down*.064f,Vector3.down,wall,Form.Ceiling);
                return true;
            }
            if(left+right<2.90f&&left>.43f&&right>.43f)
            {
                support=new Support(ground+Vector3.up*.42f,Vector3.up,wall,Form.WallStraddle);
                return true;
            }
            support=default;
            return false;
        }
    }
}
