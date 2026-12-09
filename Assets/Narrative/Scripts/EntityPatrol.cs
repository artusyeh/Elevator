using UnityEngine;

internal sealed class EntityPatrol
{
    internal enum Mode { Roaming, Suspicious, Investigating, Searching, Chasing, Returning }
    readonly HallwayEntity entity;
    readonly Vector3[] route;
    readonly int night;
    readonly PursuitStairs stairs=new();
    readonly ElevatorController lift;
    readonly bool allowSurface;
    HasshakuSurfaceRoute surface;
    bool usedRoof,usedWall;
    float nextSurfaceProbe,recentTraversal;
    float crawlAfterStairs;
    bool riding,wasOnFlight;
    Vector3 liftPosition;
    string lastSurfaceAttack;
    int nextPoint;
    float lostSight, stateTime, pace, captureTime;
    Vector3 lastKnown,previousPlayer;
    bool sampledPlayer;
    int stairDirection;
    internal Mode State { get; private set; }
    internal float DetectionRange { get; set; }=8f;
    internal float MovementScale { get; set; }=1f;
    internal float Acceleration { get; set; }=12f;
    internal float Anticipation { get; set; }=.37f;
    internal float CaptureReach { get; set; }=1.16f;
    internal float SearchSeconds { get; set; }=6.2f;
    internal float StairChaseSpeed { get; set; }=3.60f;
    internal bool Captured { get; private set; }
    internal bool SeesPlayer { get; private set; }
    internal Vector3 Position=>surface?.AboveFloor==true?entity.transform.position:entity.Floor;
    internal HasshakuMove Movement=>entity.Movement;
    internal string ActiveTraversal=>surface?.Stage;
    internal bool SafeForRetry(InteractionScanner player) => !riding&&surface==null&&!wasOnFlight&&
        (State is Mode.Roaming or Mode.Returning)&&Vector3.Distance(Position,player.transform.position)>6&&
        !entity.CanSee(player,11,67);

    internal RetryPatrolState CaptureRetry(int floor,float remaining)=>new(){floor=floor,remaining=remaining,
        mode=(int)State,waypoint=nextPoint,position=entity.Floor,forward=entity.transform.forward,lastKnown=lastKnown};

    internal void RestoreRetry(RetryPatrolState saved)
    {
        Set(saved.mode==(int)Mode.Returning?Mode.Returning:Mode.Roaming);
        nextPoint=Mathf.Clamp(saved.waypoint,0,route.Length-1);
        lastKnown=saved.lastKnown;
    }
    internal string CaptureMotion=>recentTraversal>0?lastSurfaceAttack:
        Movement==HasshakuMove.ConfinedElevator?"ElevatorIntrusion":
        Movement is HasshakuMove.SpiderCrawl or HasshakuMove.FastSpiderCrawl or HasshakuMove.StaircaseChase
            or HasshakuMove.StaircaseEnter?"CrawlLunge":"CaptureAttack";
    internal EntityPatrol(HallwayEntity entity,Vector3[] route,int night,ElevatorController lift=null,bool allowSurface=true)
    {this.entity=entity;this.route=route;this.night=night;this.lift=lift;this.allowSurface=allowSurface;}

    internal void Tick(InteractionScanner player,bool protectedArea,float seconds,bool liftUnlocked=false)
    {
        if(entity==null||route.Length==0||Captured)return;
        bool carAvailable=lift!=null&&!lift.Moving&&!lift.EmergencyHold&&lift.DoorAmount>.82f;
        if(riding&&lift!=null)
        {
            entity.CarryWithLift(lift.cabin.position-liftPosition);
            liftPosition=lift.cabin.position;
            if(!carAvailable)
            {
                entity.PlayPose("ConfinedElevator",seconds,loop:true);
                return;
            }
        }
        var feet=player.transform.position;
        Vector3 playerMotion=sampledPlayer?feet-previousPlayer:Vector3.zero;
        float horizontalTravel=Vector3.ProjectOnPlane(playerMotion,Vector3.up).magnitude;
        sampledPlayer=true;
        previousPlayer=feet;
        bool stairArea=PursuitStairs.Contains(feet)||PursuitStairs.Contains(entity.Floor);
        bool playerInLift=lift!=null&&lift.IsInside(player.transform);
        bool cabinChase=liftUnlocked&&carAvailable&&Mathf.Abs(feet.y-entity.Floor.y)<.50f;
        protectedArea|=playerInLift&&!cabinChase;
        if(surface!=null)
        {
            if(surface.Tick(entity,seconds))return;
            lastSurfaceAttack=surface.Kind==HasshakuSurfaceRoute.Form.Ceiling?"CeilingDrop":"WallInterception";
            surface=null;
            recentTraversal=2.1f;
        }
        else recentTraversal=Mathf.Max(0,recentTraversal-seconds);
        var distance=Vector3.Distance(feet,Position);
        var walker=player.GetComponent<AlleyStudy.AlleyWalker>();
        var flashlight=player.GetComponentInChildren<PhoneControls>(true)?.flashlight;
        bool inRange=!protectedArea&&Mathf.Abs(feet.y-Position.y)<(stairArea?2.7f:1.24f);
        bool sight=inRange&&entity.CanSee(player,DetectionRange*(flashlight?.IsOn==true?1.28f:1),67);
        SeesPlayer=sight;
        bool running=walker!=null&&(walker.GroundVelocity.magnitude>2.65f||
            horizontalTravel>Mathf.Max(.014f,2.65f*seconds)&&horizontalTravel<.43f);
        bool stairSound=!protectedArea&&running&&stairs.HearStairs(Position,feet);
        bool sound=stairSound||inRange&&running&&distance<5.1f;
        if(sight||stairSound)
        {
            if(!PursuitStairs.Contains(feet))stairDirection=0;
            else if(Mathf.Abs(playerMotion.y)>.019f&&horizontalTravel>.018f&&Mathf.Abs(playerMotion.y)<.28f)
                stairDirection=playerMotion.y>0?1:-1;
        }
        Vector3 target=lastKnown;
        if(!sight&&!stairSound&&stairDirection!=0&&PursuitStairs.Contains(lastKnown))
            target=stairs.ExitAlong(lastKnown,stairDirection);
        stateTime+=seconds;
        if(sight)
        {
            target=lastKnown=feet;
            lostSight=0;
            if(State==Mode.Roaming||State==Mode.Returning)Set(Mode.Suspicious);
            if(State==Mode.Suspicious&&stateTime>.20f||State is Mode.Searching or Mode.Investigating)
                Set(Mode.Chasing);
        }
        else if(stairSound&&State is Mode.Chasing or Mode.Investigating or Mode.Searching)
        {
            target=lastKnown=feet;
            lostSight=0;
            Set(Mode.Chasing);
        }
        else if(sound&&State is Mode.Roaming or Mode.Returning)
        {
            target=lastKnown=feet;
            Set(Mode.Investigating);
        }
        else if(!sight)
        {
            lostSight+=seconds;
            if(State==Mode.Suspicious&&stateTime>.75f)Set(Mode.Investigating);
            if(State==Mode.Chasing&&lostSight>1.55f&&
               (distanceToLastKnown()<.62f||lostSight>10f))Set(Mode.Investigating);
        }
        if(protectedArea&&State==Mode.Chasing)Set(Mode.Searching);
        crawlAfterStairs=Mathf.Max(0,crawlAfterStairs-seconds);

        switch(State)
        {
            case Mode.Roaming:
            case Mode.Returning:
                if(Vector3.Distance(Position,route[nextPoint])<.30f)
                {
                    nextPoint=(nextPoint+1)%route.Length;
                    Set(Mode.Roaming);
                }
                var roam=entity.CeilingClearance()<(night>=6?2.50f:2.38f)?HasshakuMove.SpiderCrawl:HasshakuMove.Hunched;
                if(!WalkToward(route[nextPoint],.94f*MovementScale,seconds,roam,false)&&stateTime>4)
                {
                    nextPoint=(nextPoint+1)%route.Length;
                    stateTime=0;
                }
                break;
            case Mode.Suspicious:
                Face(lastKnown,seconds);
                if(!WalkToward(lastKnown,1.08f,seconds,HasshakuMove.Hunched,false))
                    entity.PlayPose("ThreatenedPosture",seconds);
                break;
            case Mode.Searching:
                pace=Mathf.MoveTowards(pace,0,seconds*Acceleration);
                Face(lastKnown+entity.transform.right*Mathf.Sin(stateTime*1.6f),seconds);
                entity.PlayPose("SlowHeadTurn",seconds,loop:true);
                if(stateTime>SearchSeconds+(night==7?2.4f:0))Set(Mode.Returning);
                break;
            case Mode.Investigating:
            case Mode.Chasing:
                bool chase=State==Mode.Chasing;
                if(allowSurface&&chase&&stateTime>Anticipation&&night>=6&&sight&&!stairArea&&!(feet.z>8.8f&&feet.x<.35f)&&
                    !playerInLift&&!riding&&distance>2.2f&&distance<6.4f&&Time.time>=nextSurfaceProbe)
                {
                    nextSurfaceProbe=Time.time+.29f;
                    if(!usedWall&&HasshakuSurfaceRoute.FindNear(entity.Floor,feet,HasshakuSurfaceRoute.Form.WallStraddle,1.38f,out surface))
                    {usedWall=true;break;}
                    if(!usedRoof&&HasshakuSurfaceRoute.FindNear(entity.Floor,feet,HasshakuSurfaceRoute.Form.Ceiling,1.74f,out surface))
                    {usedRoof=true;break;}
                }
                float top=night>=7?5.08f:night==6?4.82f:4.55f;
                float burst=chase&&night>=6&&sight&&stateTime is >.38f and <.88f&&distance>2.6f?.36f:0;
                pace=Mathf.MoveTowards(pace,(chase?top+burst:1.53f)*MovementScale,Acceleration*seconds);
                float speed=pace;
                float clearance=entity.CeilingClearance();
                var move=chase?clearance<2.70f&&night>=6?HasshakuMove.FastSpiderCrawl:
                    clearance<3.02f?HasshakuMove.HunchedSprint:HasshakuMove.FrenziedSprint:
                    clearance<2.50f&&night>=6?HasshakuMove.SpiderCrawl:HasshakuMove.Hunched;
                if(riding||playerInLift&&cabinChase&&distance<1.58f)move=HasshakuMove.ConfinedElevator;
                bool reaching=chase&&!protectedArea&&Vector3.Distance(feet,Position)<CaptureReach&&
                    entity.CanReachPlayer(player,CaptureReach);
                captureTime=reaching?captureTime+seconds:0;
                if(captureTime>=.16f){Captured=true;break;}
                float anticipation=chase&&!stairArea&&clearance>2.42f&&stateTime<Anticipation?
                    stateTime/Anticipation:-1;
                bool moved=!protectedArea&&WalkToward(target,speed,seconds,move,chase,anticipation);
                if(!moved&&!protectedArea&&!stairArea&&Mathf.Abs(lastKnown.y-Position.y)<.4f&&
                    Mathf.Abs(lastKnown.x-Position.x)>.85f&&Mathf.Abs(lastKnown.z-Position.z)>.4f)
                    entity.Step(new Vector3(Position.x,Position.y,lastKnown.z),speed,seconds,move:move);
                if(carAvailable)
                {
                    riding=lift.IsInside(entity.transform);
                    if(riding)liftPosition=lift.cabin.position;
                }
                if(!chase&&(protectedArea||distanceToLastKnown()<.57f||stateTime>8f))Set(Mode.Searching);
                break;
        }

        float distanceToLastKnown()=>Vector3.Distance(target,Position);
    }

    bool WalkToward(Vector3 target,float speed,float dt,HasshakuMove ground,bool chase,float anticipation=-1)
    {
        if(!stairs.TryGuide(entity.Floor,target,out var next,out bool flight,out bool stairRoute))return false;
        bool inStairs=PursuitStairs.Contains(entity.Floor);
        HasshakuMove move=ground;
        if(flight&&inStairs)
        {
            if(chase)
            {
                move=wasOnFlight&&(Movement==HasshakuMove.StaircaseChase||entity.StairEntryFinished)?
                    HasshakuMove.StaircaseChase:HasshakuMove.StaircaseEnter;
                speed=Mathf.Min(speed,StairChaseSpeed)*(move==HasshakuMove.StaircaseEnter?.66f:1);
            }
            else move=HasshakuMove.StaircaseTraversal;
        }
        else if(chase)
        {
            if(wasOnFlight)crawlAfterStairs=2.5f;
            if(stairRoute||crawlAfterStairs>0)move=HasshakuMove.FastSpiderCrawl;
        }
        wasOnFlight=flight&&inStairs;
        return entity.Step(next,speed,dt,onStairs:stairRoute||inStairs,move:move,
            anticipation:!stairRoute&&!inStairs&&move!=HasshakuMove.ConfinedElevator?anticipation:-1);
    }

    void Face(Vector3 at,float seconds)
    {
        var heading=Vector3.ProjectOnPlane(at-Position,Vector3.up);
        if(heading.sqrMagnitude>.015f)
            entity.transform.rotation=Quaternion.RotateTowards(entity.transform.rotation,Quaternion.LookRotation(heading),seconds*100);
    }

    void Set(Mode next)
    {
        if(State==next)return;
        State=next;
        stateTime=0;
        captureTime=0;
    }

#if UNITY_EDITOR
    internal void PreviewState(Mode value,Vector3 at)
    {
        lastKnown=at;
        Set(value);
    }
#endif
}
