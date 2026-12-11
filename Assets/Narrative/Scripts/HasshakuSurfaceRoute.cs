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
}
