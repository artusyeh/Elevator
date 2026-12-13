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
        new("B1 service corridor",new Vector3(.04f,-2.86f,5.90f),new Vector3(.04f,-2.86f,8.05f),true),
        new("Stairwell landing",new Vector3(-3.74f,10.15f,12.92f),new Vector3(-2.86f,10.15f,12.92f)),
        new("404 · between partitions",new Vector3(3.91f,8.74f,5.05f),new Vector3(2.85f,8.74f,5.05f),true)
    };

    internal Vector3 Start=>start;
    internal Vector3 End=>end;
    internal Form Kind=>form;
    internal string Stage {get;private set;}="Approach";
    internal bool AboveFloor {get;private set;}
    Vector3 start,end,topStart,topEnd;
    readonly Vector3 forward,wallNormal;
    internal void Rebase(Vector3 offset){start+=offset;end+=offset;topStart+=offset;topEnd+=offset;pursuit?.Rebase(offset);}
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

    internal static bool FindNear(Vector3 from,Vector3 toward,Form form,float speed,out HasshakuSurfaceRoute route,bool chasing=false)
    {
        foreach(var lane in Lanes)
        {
            bool reverse=(from-lane.B).sqrMagnitude<(from-lane.A).sqrMagnitude;
            var start=reverse?lane.B:lane.A;
            var end=reverse?lane.A:lane.B;
            var path=lane;
            if(chasing)
            {
                if(!lane.ApprovedForGameplay||!Corridor.InsideCorridor(start))continue;
                // Check the run-up and landing as well as the original short
                // authored stretch. Never brake to mount an unsuitable route.
                var axis=(end-start).normalized;
                if(form==Form.Ceiling){start-=axis*1.86f;end+=axis*1.86f;}
                if(Vector3.Dot(toward-end,axis)<.10f)continue;
                path=new Lane(lane.Label,start,end,true);
                reverse=false;
            }
            if((from-start).sqrMagnitude>.49f*.49f||
               Vector3.Dot(toward-from,end-start)<.25f)continue;
            if(TryBuild(path,form,speed,out route,reverse))
            {
                if(chasing){route.pursuit=new Corridor();route.chasePace=speed;}
                else route.approaching=true;
                return true;
            }
        }
        route=null;
        return false;
    }

    internal static bool TryRoom404(Vector3 player,out HasshakuSurfaceRoute route)
    {
        // The camera can be raised anywhere in the room. Approach from the
        // unoccupied end and stop short of the player's capsule.
        var lane=Lanes[7];
        bool reverse=player.x>(lane.A.x+lane.B.x)*.5f;
        var from=reverse?lane.B:lane.A;
        var to=reverse?lane.A:lane.B;
        float gap=Mathf.Abs(player.x-from.x)-.96f;
        if(Mathf.Abs(player.z-from.z)<.86f)
            to=Vector3.MoveTowards(from,to,Mathf.Max(0,gap));
        route=null;
        return (to-from).sqrMagnitude>.16f&&
            TryBuild(new Lane(lane.Label,from,to,true),Form.WallStraddle,.89f,out route);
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
                if(!WallPair(ground,sideways,out float left,out float right))return false;
                if(sample==0){leftLimit=left;rightLimit=right;}
                else if(Mathf.Abs(left-leftLimit)>.17f||Mathf.Abs(right-rightLimit)>.17f)return false;
            }
        }
        Vector3 normal=leftLimit<rightLimit?sideways:-sideways;
        if(form==Form.Ceiling&&Mathf.Min(leftLimit,rightLimit)>2.1f)return false;
        route=new HasshakuSurfaceRoute(form,start,end,normal,topStart,topEnd,speed);
        return true;
    }

    static bool WallPair(Vector3 ground,Vector3 axis,out float left,out float right)
    {
        left=Wall(-axis,1.68f);
        right=Wall(axis,1.68f);
        if(left<.67f||right<.67f||left+right>3.025f||Mathf.Abs(left-right)>.51f)return false;
        if(Mathf.Abs(Wall(-axis,1.28f)-left)>.095f||Mathf.Abs(Wall(axis,1.28f)-right)>.095f)return false;
        var torso=ground+Vector3.up*1.56f;
        return !Physics.CheckCapsule(torso-Vector3.up*.18f,torso+Vector3.up*.40f,.32f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        float Wall(Vector3 dir,float height)
        {
            if(!Physics.Raycast(ground+Vector3.up*height,dir,out var hit,1.72f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)||Vector3.Dot(hit.normal,-dir)<.94f)return float.PositiveInfinity;
            var name=hit.collider.name;
            return name.Contains("Wall")||name.Contains("Partition")?hit.distance:float.PositiveInfinity;
        }
    }

    bool approaching;
    Corridor pursuit;
    float chasePace;
    Vector3? ceilingEntry;

    internal void EnterFromCeiling(Vector3 support)=>ceilingEntry=support;

    internal bool Tick(HallwayEntity entity,float dt)
    {
        if(pursuit!=null)
        {
            float left=Vector3.ProjectOnPlane(end-entity.Floor,Vector3.up).magnitude;
            float landing=form==Form.Ceiling?2.6f:.68f;
            // This is a through route. Carry the last stride past its marker
            // using the same collision and ground tests as the rest of the pass.
            float stride=chasePace*dt;
            var goal=left<stride?entity.Floor+forward*stride:end;
            bool usable=pursuit.Step(entity,goal,chasePace,dt,left>landing,out bool moved,
                doorway:left<=landing);
            AboveFloor=pursuit.AboveFloor;
            Stage=pursuit.Stage;
            return usable&&moved&&AboveFloor;
        }
        const float brace=.34f,climb=1.08f,corner=.87f,descent=.94f;
        if(approaching)
        {
            if(Vector3.ProjectOnPlane(start-entity.Floor,Vector3.up).sqrMagnitude>.001f)
                return entity.Step(start,1.35f,dt,move:HasshakuMove.FastSpiderCrawl);
            approaching=false;
        }
        float before=time;
        time+=dt;
        float entry=form==Form.Ceiling?climb+corner:climb;
        if(ceilingEntry.HasValue&&time<climb)
        {
            Stage="Ceiling to wall";
            float u=1-Mathf.SmoothStep(0,1,time/climb);
            var up=Quaternion.AngleAxis(180*u,forward)*Vector3.up;
            var support=Vector3.Lerp(start+Vector3.up*.42f,ceilingEntry.Value,u)-up*(Mathf.Sin(u*Mathf.PI)*.73f);
            Move("WallToCeiling",support,up,dt,progress:u);
        }
        else if(time<brace)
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
            entity.TrackSurfaceFloor(Vector3.Lerp(start,end,t));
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
            Move(form==Form.Ceiling?"CeilingToGround":"GroundToWall",support,normal,dt,progress:form==Form.Ceiling?t:1-t);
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

        enum Phase { Ground, Climb, Crawl, Exchange, Descend }
        Support destination;
        bool towardDoor;
        internal bool OnWall=>phase==Phase.Crawl&&contact.Kind==Form.WallStraddle;
        Phase phase;
        Support contact;
        Vector3 facing=Vector3.forward;
        float time;
        internal bool AboveFloor=>phase!=Phase.Ground;
        internal bool Transitioning=>phase is Phase.Climb or Phase.Descend or Phase.Exchange;
        internal string Stage=>phase switch
        {
            Phase.Climb=>"Climb to corridor surface",
            Phase.Crawl=>contact.Kind==Form.Ceiling?"Ceiling crawl":"Wall straddle",
            Phase.Exchange=>destination.Kind==Form.Ceiling?"Wall to ceiling":"Ceiling to wall",
            Phase.Descend=>"Climb down to ground",
            _=>null
        };
        internal string CaptureMotion=>contact.Kind==Form.Ceiling?"CeilingDrop":"WallInterception";

        internal void Rebase(Vector3 offset){contact=contact.Offset(offset);destination=destination.Offset(offset);}
        internal bool Step(HallwayEntity entity,Vector3 target,float speed,float dt,bool allowSurface,out bool moved,
            bool doorway=false)
        {
            moved=false;
            var ground=entity.Floor;
            var offset=Vector3.ProjectOnPlane(target-ground,Vector3.up);
            float distance=offset.magnitude;
            if(distance>.001f)facing=offset/distance;
            float travel=Mathf.Min(distance,speed*dt);
            // Start landing far enough before a lintel that the change of posture
            // can finish at the current navigation speed.
            float lead=Mathf.Clamp(speed*.54f,.65f,3.4f);
            // A turn directly into an apartment gives less run-out than a
            // straight approach. Finish the drop before the jamb, even then.
            bool roomExit=Mathf.Abs(facing.x)>.65f&&Mathf.Abs(target.x)>1.58f&&target.z<9.94f;
            float toRoom=roomExit?(1.48f-Mathf.Sign(facing.x)*ground.x)/Mathf.Abs(facing.x):float.PositiveInfinity;
            bool inside=allowSurface&&toRoom>lead&&InsideCorridor(ground)&&
                InsideCorridor(ground+facing*Mathf.Min(distance,lead+.36f));
            if(phase==Phase.Ground)
            {
                if(!inside||!ProbeSupport(ground,out contact))return false;
                towardDoor=false;
                phase=Phase.Climb;
                time=0;
            }
            if(!inside&&phase!=Phase.Descend)
            {
                if(phase==Phase.Exchange&&time>.5f)contact=destination;
                towardDoor=doorway||roomExit;
                time=phase==Phase.Climb?1-time:0;
                phase=Phase.Descend;
            }

            // The floor anchor advances exactly once, including on the mount,
            // roll and drop frames. Never advance it through a blocked portal.
            if(travel>.0001f&&GroundAt(ground+facing*travel,out var next))
            {
                var delta=next-ground;
                bool supported=ProbeSupport(next,out var sample);
                if(!supported&&phase!=Phase.Descend)
                {
                    time=phase==Phase.Climb?1-time:0;
                    phase=Phase.Descend;
                }
                var from=phase==Phase.Crawl?contact.Body:ground+Vector3.up*.92f;
                if(!Physics.SphereCast(from,.19f,facing,out _,travel,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    contact=contact.Offset(delta);
                    if(phase==Phase.Exchange)destination=destination.Offset(delta);
                    if(supported&&sample.Kind==contact.Kind)
                    {
                        var point=Vector3.MoveTowards(contact.Point,sample.Point,dt*2.4f);
                        contact=new Support(point,sample.Normal,sample.Wall,sample.Kind);
                    }
                    else if(supported&&phase==Phase.Crawl)
                    {
                        destination=sample;
                        phase=Phase.Exchange;
                        time=0;
                    }
                    if(phase==Phase.Exchange&&supported&&sample.Kind==destination.Kind)destination=sample;
                    ground=next;
                    entity.TrackSurfaceFloor(next);
                    moved=true;
                }
            }

            if(phase==Phase.Climb)
            {
                float duration=contact.Kind==Form.Ceiling?1.45f:.82f;
                time=Mathf.Min(1,time+dt*Mathf.Max(1/duration,speed/(contact.Kind==Form.Ceiling?3.15f:.83f)));
                Transfer(entity,ground,time,true,dt);
                if(time>=1){phase=Phase.Crawl;time=0;}
                return true;
            }
            if(phase==Phase.Exchange)
            {
                time=Mathf.Min(1,time+dt*Mathf.Max(1/.79f,speed/2.15f));
                bool ascending=destination.Kind==Form.Ceiling;
                var top=ascending?destination:contact;
                var low=ascending?contact:destination;
                float u=ascending?time:1-time;
                float blend=Mathf.SmoothStep(0,1,u);
                var normal=Quaternion.AngleAxis(blend*180f,facing)*Vector3.up;
                var pivot=Vector3.Lerp(low.Point,top.Point,blend)-normal*(Mathf.Sin(blend*Mathf.PI)*.67f);
                entity.SurfacePose("WallToCeiling",pivot,normal,facing,0,dt,progress:u);
                if(time>=1){contact=destination;phase=Phase.Crawl;time=0;}
                return true;
            }
            if(phase==Phase.Descend)
            {
                float rate=Mathf.Max(1/.91f,speed/(contact.Kind==Form.Ceiling?2.60f:.68f));
                if(doorway||roomExit)rate=Mathf.Max(rate,speed/Mathf.Max(.01f,Mathf.Min(distance,toRoom))*(1-time));
                time=Mathf.Min(1,time+dt*rate);
                Transfer(entity,ground,1-time,false,dt);
                if(time>=1)
                {
                    phase=Phase.Ground;
                    entity.FinishSurface(ground,facing);
                }
                return true;
            }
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
            // Always roll across the travel axis. A world-X wall is parallel to
            // the elevator approach and cannot define a valid up/forward pair.
            var across=Vector3.Cross(Vector3.up,facing).normalized;
            if(Vector3.Dot(across,contact.Wall)<0)across=-across;
            var wallPoint=roof?ground+Vector3.up*1.27f-across*.83f:contact.Point;
            var wallNormal=roof?across:Vector3.up;
            var point=lowerPart?Vector3.Lerp(ground,wallPoint,blend):Vector3.Lerp(wallPoint,contact.Point,blend);
            var normal=lowerPart?Vector3.Slerp(Vector3.up,wallNormal,blend):Vector3.Slerp(wallNormal,contact.Normal,blend);
            if(towardDoor&&!climbing)
            {
                float u=Mathf.SmoothStep(0,1,amount);
                normal=Quaternion.AngleAxis(180*u,facing)*Vector3.up;
                point=Vector3.Lerp(ground,contact.Point,u)-normal*(Mathf.Sin(u*Mathf.PI)*.82f);
            }
            string clip=!roof?"GroundToWall":climbing?(lowerPart?"GroundToWall":"WallToCeiling"):"CeilingToGround";
            entity.SurfacePose(clip,point,normal,facing,0,dt,progress:climbing||!roof?t:1-amount);
        }

        internal static bool InsideCorridor(Vector3 at)=>at.x is >-1.55f and <1.32f&&
            at.z> (at.y< -2.40f?3.70f:at.y<.50f?1.78f:2.03f)&&at.z<10.98f||
            at.x is >-.72f and <2.51f&&at.z is >9.94f and <11.27f;

        bool ProbeSupport(Vector3 ground,out Support support)
        {
            var ray=ground+Vector3.up*.94f;
            float left=SideWall(ray,Vector3.left,2.10f),right=SideWall(ray,Vector3.right,2.10f);
            Vector3 wall=left<=right?Vector3.right:Vector3.left;
            // B1 has parallel pump/electrical partitions. Upper hallways span
            // four metres, so use their ceilings instead of unsupported poses.
            if(ground.y is >-3.05f and <-2.6f&&ground.z is >5.85f and <8.03f&&Mathf.Abs(facing.z)>.90f&&
                WallPair(ground,Vector3.right,out var l,out var r))
            {
                support=new Support(ground+Vector3.up*.36f+Vector3.right*((r-l)*.5f),Vector3.up,wall,Form.WallStraddle);
                return true;
            }
            if(Physics.Raycast(ray,Vector3.up,out var roof,2.50f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
               roof.distance>1.17f&&roof.normal.y<-.80f)
            {
                support=new Support(roof.point+Vector3.down*.064f,Vector3.down,wall,Form.Ceiling);
                return true;
            }

            support=default;
            return false;
        }
    }
}
