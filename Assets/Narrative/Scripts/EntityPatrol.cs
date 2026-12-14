using UnityEngine;

internal sealed class EntityPatrol
{
    internal enum Mode { Roaming, Suspicious, Investigating, Searching, Chasing, Returning, Retreating }
    readonly HallwayEntity entity;
    Vector3[] route;
    readonly int night;
    readonly PursuitStairs stairs=new();
    readonly ElevatorController lift;
    readonly bool allowSurface;
    readonly HasshakuSurfaceRoute.Corridor corridor;
    HasshakuSurfaceRoute surface;
    bool usedRoof,usedWall;
    float nextSurfaceProbe,recentTraversal;
    float crawlAfterStairs;
    bool riding,wasOnFlight;
    float doorPose,doorReach;
    bool committed;
    internal bool CabinCapture=>Captured&&entity.CabinCapture;
    Vector3 liftPosition;
    string lastSurfaceAttack;
    int nextPoint;
    float lostSight, stateTime, pace, captureTime;
    Vector3 lastKnown,previousPlayer,searchOrigin;
    Vector3 progressPosition,retreatTarget;
    float stalledTime;
    float reacquireAfter;
    bool triedAlternateRetreat;
    bool sampledPlayer;
    int stairDirection;
    int pursuitTransitions,lastPursuitLanding=int.MinValue;
    bool departing;
    Vector3 departureOrigin;
    bool pursuitSession,usedPursuitFlight;
    float patrolPause,pursuitSeconds,blockedPatrolSeconds;
    internal bool FinalHunt {get;set;}
    internal int TransitionLimit=>night==6?2:FinalHunt?int.MaxValue:4;
    internal int CompletedFloorTransitions=>pursuitTransitions;
    internal int RemainingFloorTransitions=>Mathf.Max(0,TransitionLimit-pursuitTransitions);
    internal Vector3 LastKnownPosition=>lastKnown;
    internal Vector3 PatrolDestination=>route[nextPoint];
    internal float PursuitSeconds=>pursuitSeconds;
    internal bool RidingElevator=>riding;
    internal bool OnStairFlight=>wasOnFlight;
    internal Vector3[] PatrolRoute=>route;
#if UNITY_EDITOR
    internal void DrawDevelopmentPerception()
    {
        if(entity==null)return;
        stairs.DrawDevelopmentRoute();
        Gizmos.color=Color.cyan;
        foreach(var waypoint in route)Gizmos.DrawWireSphere(waypoint,.16f);
        Gizmos.DrawLine(Position,PatrolDestination);
        var eye=entity.transform.position+Vector3.up*1.2f;
        Gizmos.color=SeesPlayer?Color.red:Color.yellow;
        UnityEditor.Handles.color=Gizmos.color;
        var left=Quaternion.AngleAxis(-67,Vector3.up)*entity.transform.forward;
        UnityEditor.Handles.DrawWireArc(eye,Vector3.up,left,134,DetectionRange);
        Gizmos.DrawLine(eye,eye+left*DetectionRange);
        Gizmos.DrawLine(eye,eye+Quaternion.AngleAxis(67,Vector3.up)*entity.transform.forward*DetectionRange);
        if(State is not Mode.Roaming and not Mode.Returning)
        {
            Gizmos.color=Color.magenta;
            Gizmos.DrawWireSphere(lastKnown,.25f);
            Gizmos.DrawLine(Position,lastKnown);
        }
        Gizmos.color=Color.red;Gizmos.DrawWireSphere(Position,CaptureReach);
        string budget=TransitionLimit==int.MaxValue?"unlimited":TransitionLimit.ToString();
        UnityEditor.Handles.Label(eye+Vector3.up,$"{Activity} · {Movement}\nTransitions {pursuitTransitions}/{budget} · sight {SeesPlayer}");
    }
#endif
    internal string Activity=>Captured?"Capture":surface!=null||corridor?.AboveFloor==true?"SurfaceTraversal":riding?"ElevatorInteraction":
        wasOnFlight?"StairTraversal":State==Mode.Roaming&&patrolPause>0?"Idle":
        State==Mode.Chasing&&stateTime<Anticipation?"ChaseAnticipation":State.ToString();
    internal float PatrolSpeed=>FinalHunt?2.05f:night==7?1.65f:1.45f;
    internal float PursuitSpeed=>FinalHunt?5.45f:night==7?5.15f:5.0f;
    float LoseSightAfter=>FinalHunt?6.5f:4f;
    internal Mode State { get; private set; }
    internal float DetectionRange { get; set; }=8f;
    internal float MovementScale { get; set; }=1f;
    internal float Acceleration { get; set; }=12f;
    internal float Anticipation { get; set; }=.37f;
    internal float CaptureReach { get; set; }=1.16f;
    internal float SearchSeconds { get; set; }=18f;
    internal float StairChaseSpeed { get; set; }=3.60f;
    internal bool Captured { get; private set; }
    internal bool SeesPlayer { get; private set; }
    internal Vector3 Position=>surface?.AboveFloor==true?entity.transform.position:entity.Floor;
    internal Vector3 PresencePosition=>corridor?.AboveFloor==true?entity.transform.position:Position;
    internal HasshakuMove Movement=>entity.Movement;
    internal string ActiveTraversal=>surface?.Stage??corridor?.Stage;
    internal bool SafeForRetry(InteractionScanner player) => !riding&&surface==null&&!wasOnFlight&&corridor?.Transitioning!=true&&
        (State is Mode.Roaming or Mode.Returning)&&Vector3.Distance(Position,player.transform.position)>10&&
        !entity.CanSee(player,11,67);

    internal RetryPatrolState CaptureRetry(int floor,float remaining)=>new(){floor=floor,remaining=remaining,
        mode=(int)State,waypoint=nextPoint,position=entity.Floor,forward=entity.transform.forward,lastKnown=lastKnown,
        pause=patrolPause};

    internal void RestoreRetry(RetryPatrolState saved)
    {
        Set(saved.mode==(int)Mode.Returning?Mode.Returning:Mode.Roaming);
        nextPoint=Mathf.Clamp(saved.waypoint,0,route.Length-1);
        lastKnown=saved.lastKnown;
        patrolPause=saved.pause;
    }
    internal string CaptureMotion=>CabinCapture?"ElevatorIntrusion":corridor?.AboveFloor==true?corridor.CaptureMotion:recentTraversal>0?lastSurfaceAttack:
        Movement==HasshakuMove.ConfinedElevator?"ElevatorIntrusion":
        Movement is HasshakuMove.SpiderCrawl or HasshakuMove.FastSpiderCrawl or HasshakuMove.StaircaseChase
            or HasshakuMove.StaircaseEnter?"CrawlLunge":"CaptureAttack";
    internal EntityPatrol(HallwayEntity entity,Vector3[] route,int night,ElevatorController lift=null,bool allowSurface=true)
    {
        this.entity=entity;this.route=route;this.night=night;this.lift=lift;this.allowSurface=allowSurface;
        if(night==7&&allowSurface)corridor=new HasshakuSurfaceRoute.Corridor();
    }

    internal void ChangeRoute(Vector3[] waypoints)
    {
        if(waypoints==null||waypoints.Length==0)return;
        route=waypoints;
        nextPoint=0;
        patrolPause=0;
        blockedPatrolSeconds=0;
    }

    internal void ContinueIntoAlley(Vector3 offset)
    {
        // A scene-origin conversion, shared with Aki and the retained collision geometry.
        // Neither the actor nor its perception/pursuit history is recreated here.
        departing=true;departureOrigin=offset;riding=false;
        stairs.Rebase(offset);surface?.Rebase(offset);corridor?.Rebase(offset);
        entity.CarryWithLift(offset);
        lastKnown+=offset;previousPlayer+=offset;liftPosition+=offset;
        for(int i=0;i<route.Length;i++)route[i]+=offset;
        ChangeRoute(new[]{new Vector3(22,.04f,58),new Vector3(0,.04f,58),new Vector3(0,.04f,0)});
    }

    internal void FaceDoorwayWitness(InteractionScanner player)
    {
        if(!entity.CanSee(player,8,115))return;
        lastKnown=player.transform.position;
        Set(Mode.Suspicious);
    }

    internal void InvestigateDisturbance(Vector3 position)
    {
        if(State==Mode.Chasing)return;
        lastKnown=position;
        Set(Mode.Investigating);
    }

    internal void PursueAt(Vector3 position)
    {
        lastKnown=position;
        lostSight=0;
        Set(Mode.Chasing);
    }

    internal void ClearReceptionApproach(Vector3 player)
    {
        if(State==Mode.Retreating&&retreatTarget.z>=7.5f)return;
        BeginRetreat(player);
        retreatTarget=new Vector3(.09f,Position.y,8.35f);
    }

    internal void Tick(InteractionScanner player,bool protectedArea,float seconds,bool liftUnlocked=false)
    {
        if(entity==null||route.Length==0||Captured)return;
        if(protectedArea&&committed)
        {
            if(lift!=null&&lift.ThresholdOccupant==entity.transform)lift.ThresholdOccupant=null;
            doorPose=doorReach=0;committed=false;
        }
        bool carAvailable=lift!=null&&!lift.Moving&&!lift.EmergencyHold&&lift.DoorAmount>.82f;
        if(night==7&&!departing&&lift!=null&&!protectedArea&&
            (committed||doorPose>0||State==Mode.Chasing)&&TryEnterLift(player,seconds))return;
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
        bool stairArea=stairs.ContainsWorld(feet)||stairs.ContainsWorld(entity.Floor);
        bool playerInLift=lift!=null&&lift.IsInside(player.transform);
        bool cabinChase=(liftUnlocked||night==7)&&carAvailable&&Mathf.Abs(feet.y-entity.Floor.y)<.50f;
        protectedArea|=playerInLift&&!cabinChase;
        if(night==6&&allowSurface&&surface==null&&!usedWall&&!protectedArea&&
           State is Mode.Roaming or Mode.Investigating&&Time.time>=nextSurfaceProbe)
        {
            nextSurfaceProbe=Time.time+.22f;
            Vector3 toward=State==Mode.Roaming?route[nextPoint]:lastKnown;
            if(HasshakuSurfaceRoute.FindNear(entity.Floor,toward,HasshakuSurfaceRoute.Form.WallStraddle,1.15f,out surface))
                usedWall=true;
        }
        if(surface!=null)
        {
            var before=entity.Floor;
            if(surface.Tick(entity,seconds))return;
            bool landed=entity.Floor!=before;
            lastSurfaceAttack=surface.Kind==HasshakuSurfaceRoute.Form.Ceiling?"CeilingDrop":"WallInterception";
            surface=null;
            recentTraversal=2.1f;
            if(landed)return;
        }
        else recentTraversal=Mathf.Max(0,recentTraversal-seconds);
        var distance=Vector3.Distance(feet,Position);
        if(State==Mode.Retreating)
        {
            Retreat(feet,seconds);
            return;
        }
        if(protectedArea&&State is Mode.Chasing or Mode.Investigating or Mode.Suspicious)
        {
            BeginRetreat(feet);
            return;
        }
        var walker=player.GetComponent<AlleyStudy.AlleyWalker>();
        var flashlight=player.GetComponentInChildren<PhoneControls>(true)?.flashlight;
        bool canSense=!protectedArea&&Time.time>=reacquireAfter;
        bool inRange=canSense&&Mathf.Abs(feet.y-Position.y)<(stairArea?2.7f:1.24f);
        bool mounted=corridor?.AboveFloor==true;
        bool sight=inRange&&entity.CanSee(player,DetectionRange*(flashlight?.IsOn==true?1.28f:1),67,mounted);
        SeesPlayer=sight;
        bool running=walker!=null&&(walker.GroundVelocity.magnitude>2.65f||
            horizontalTravel>Mathf.Max(.014f,2.65f*seconds)&&horizontalTravel<.43f);
        bool stairSound=canSense&&running&&stairs.HearStairs(Position,feet,extended:corridor!=null);
        bool sound=stairSound||inRange&&running&&distance<5.1f&&entity.CanSee(player,5.1f,180,mounted);
        if(sight||stairSound)
        {
            if(!stairs.ContainsWorld(feet))stairDirection=0;
            else if(corridor!=null?Mathf.Abs(playerMotion.y)>seconds*.75f&&horizontalTravel>seconds*.9f&&Mathf.Abs(playerMotion.y)<.28f:
                Mathf.Abs(playerMotion.y)>.019f&&horizontalTravel>.018f&&Mathf.Abs(playerMotion.y)<.28f)
                stairDirection=playerMotion.y>0?1:-1;
        }
        Vector3 target=lastKnown;
        bool followingStairExit=!sight&&!stairSound&&stairDirection!=0&&stairs.ContainsWorld(lastKnown);
        if(followingStairExit)
            target=stairs.ExitAlong(lastKnown,stairDirection,intoCorridor:corridor!=null);
        stateTime+=seconds;
        if(pursuitSession)pursuitSeconds+=seconds;
        if(sight)
        {
            target=lastKnown=feet;
            lostSight=0;
            if(State==Mode.Roaming||State==Mode.Returning)Set(Mode.Suspicious);
            if(State==Mode.Suspicious&&stateTime>.20f||State is Mode.Searching or Mode.Investigating)
                Set(Mode.Chasing);
        }
        else if(stairSound&&pursuitTransitions<TransitionLimit&&State is Mode.Chasing or Mode.Investigating or Mode.Searching)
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
            if(State==Mode.Chasing&&lostSight>LoseSightAfter&&
               (distanceToLastKnown()<.62f||lostSight>LoseSightAfter+(corridor!=null&&followingStairExit?6:3)))Set(Mode.Investigating);
        }
        if(pursuitSession&&pursuitTransitions>=TransitionLimit&&!sight&&lostSight>LoseSightAfter&&
            State is Mode.Chasing or Mode.Investigating)Set(Mode.Searching);
        if(pursuitSession&&pursuitTransitions>=TransitionLimit&&!sight&&
            Mathf.Abs(target.y-Position.y)>1.4f)
        {
            // The budget is spent at a completed landing. Do not start a third flight
            // during the loss-of-sight grace period, even if Aki doubles back.
            target=new Vector3(-.73f,Mathf.Round(stairs.Local(Position).y/2.9f)*2.9f,9.56f)+departureOrigin;
        }
        crawlAfterStairs=Mathf.Max(0,crawlAfterStairs-seconds);

        switch(State)
        {
            case Mode.Roaming:
            case Mode.Returning:
                int firstPoint=nextPoint;
                while(!stairs.CanRoamTo(Position,route[nextPoint]))
                {
                    nextPoint=(nextPoint+1)%route.Length;
                    if(nextPoint==firstPoint)break;
                }
                if(Vector3.Distance(Position,route[nextPoint])<.30f)
                {
                    nextPoint=(nextPoint+1)%route.Length;
                    Set(Mode.Roaming);
                    blockedPatrolSeconds=0;
                    patrolPause=UnityEngine.Random.Range(3f,8f);
                }
                if(patrolPause>0)
                {
                    patrolPause-=seconds;
                    IdlePose(entity.CeilingClearance()>3.1f?"UprightIdle":"SlowHeadTurn",seconds);
                    break;
                }
                float patrolClearance=entity.CeilingClearance();
                var roam=departing&&patrolClearance>3.1f?HasshakuMove.Upright:
                    patrolClearance<2.50f?HasshakuMove.SpiderCrawl:HasshakuMove.Hunched;
                if(WalkToward(route[nextPoint],PatrolSpeed*MovementScale,seconds,roam,false))
                    blockedPatrolSeconds=0;
                else if((blockedPatrolSeconds+=seconds)>4f)
                {
                    // Wait for a real obstruction before skipping a waypoint.
                    // Turning at a landing or waiting for a leaf to clear is routine.
                    if(stairs.ContainsWorld(Position))BeginRetreat(feet);
                    else nextPoint=(nextPoint+1)%route.Length;
                    blockedPatrolSeconds=0;
                }
                break;
            case Mode.Suspicious:
                Face(lastKnown,seconds);
                if(!WalkToward(lastKnown,1.08f,seconds,HasshakuMove.Hunched,false))
                    IdlePose("ThreatenedPosture",seconds);
                break;
            case Mode.Searching:
                pace=Mathf.MoveTowards(pace,0,seconds*Acceleration);
                var localSearch=stairs.Local(searchOrigin);
                if(!protectedArea&&!stairs.ContainsWorld(searchOrigin)&&!departing&&
                   Mathf.Abs(localSearch.x)<1.1f&&localSearch.z is >2.4f and <8.75f)
                {
                    float offset=stateTime switch
                    {
                        >3f and <7f=>1.20f,
                        >10f and <14f=>-1.05f,
                        >20f and <25f=>.65f,
                        _=>0
                    };
                    if(offset!=0)
                    {
                        var sweep=searchOrigin+Vector3.forward*offset;
                        if(WalkToward(sweep,.88f,seconds,HasshakuMove.SpiderCrawl,false))break;
                    }
                }
                Face(lastKnown+entity.transform.right*Mathf.Sin(stateTime*1.6f),seconds);
                IdlePose("SlowHeadTurn",seconds);
                if(stateTime>(FinalHunt?34:SearchSeconds))Set(Mode.Returning);
                break;
            case Mode.Investigating:
            case Mode.Chasing:
                bool chase=State==Mode.Chasing;
                if(corridor==null&&allowSurface&&!departing&&chase&&stateTime>Anticipation&&night>=6&&sight&&!stairArea&&!(feet.z>8.8f&&feet.x<.35f)&&
                    !playerInLift&&!riding&&distance>2.2f&&distance<6.4f&&Time.time>=nextSurfaceProbe)
                {
                    nextSurfaceProbe=Time.time+.29f;
                    if(!usedWall&&HasshakuSurfaceRoute.FindNear(entity.Floor,feet,HasshakuSurfaceRoute.Form.WallStraddle,PursuitSpeed*MovementScale,out surface,chasing:true))
                    {usedWall=true;surface.Tick(entity,seconds);break;}
                    if(!usedRoof&&HasshakuSurfaceRoute.FindNear(entity.Floor,feet,HasshakuSurfaceRoute.Form.Ceiling,PursuitSpeed*MovementScale,out surface,chasing:true))
                    {usedRoof=true;surface.Tick(entity,seconds);break;}
                }
                float burst=chase&&night>=6&&sight&&stateTime is >.38f and <.88f&&distance>2.6f?.75f:0;
                pace=Mathf.MoveTowards(pace,(chase?PursuitSpeed+burst:2.3f)*MovementScale,Acceleration*seconds);
                float speed=pace;
                float clearance=entity.CeilingClearance();
                var move=chase?clearance<2.70f&&night>=6?HasshakuMove.FastSpiderCrawl:
                    clearance<3.02f?HasshakuMove.HunchedSprint:HasshakuMove.FrenziedSprint:
                    clearance<2.50f&&night>=6?HasshakuMove.SpiderCrawl:HasshakuMove.Hunched;
                if(riding||playerInLift&&cabinChase&&distance<1.58f)move=HasshakuMove.ConfinedElevator;
                bool reaching=chase&&!(night==7&&playerInLift)&&!protectedArea&&!(departing&&mounted)&&corridor?.Transitioning!=true&&
                    Vector3.Distance(feet,Position)<CaptureReach&&
                    entity.CanReachPlayer(player,mounted?CaptureReach+.36f:CaptureReach,mounted);
                captureTime=reaching?captureTime+seconds:0;
                if(captureTime>=.16f){Captured=true;break;}
                float anticipation=chase&&!stairArea&&clearance>2.42f&&stateTime<Anticipation?
                    stateTime/Anticipation:-1;
                bool moved=!protectedArea&&WalkToward(target,speed,seconds,move,chase,anticipation);
                if(!moved&&corridor?.AboveFloor!=true&&!protectedArea&&!stairArea&&Mathf.Abs(lastKnown.y-Position.y)<.4f&&
                    Mathf.Abs(lastKnown.x-Position.x)>.85f&&Mathf.Abs(lastKnown.z-Position.z)>.4f)
                    entity.Step(new Vector3(Position.x,Position.y,lastKnown.z),speed,seconds,move:move);
                if(carAvailable)
                {
                    riding=corridor?.AboveFloor!=true&&lift.IsInside(entity.transform);
                    if(riding)liftPosition=lift.cabin.position;
                }
                if((chase||Vector3.Distance(target,Position)>.68f)&&IsStalled(seconds))
                {
                    BeginRetreat(feet);
                    break;
                }
                if(!chase&&(protectedArea||distanceToLastKnown()<.57f||
                    stateTime>(Mathf.Abs(target.y-Position.y)>1.6f?26f:8f)))Set(Mode.Searching);
                break;
        }

        float distanceToLastKnown()=>Vector3.Distance(target,Position);
    }

    // Only follow a visible passenger at the actual landing. Never read a
    // destination request, or pull the actor from elsewhere on the floor.
    bool TryEnterLift(InteractionScanner player,float dt)
    {
        var cabin=lift.cabin;
        var local=cabin.InverseTransformPoint(entity.Floor);
        bool inside=lift.IsInside(player.transform);
        bool sameLevel=Mathf.Abs(local.y)<.27f;
        float gap=lift.ClearDoorWidth;
        if(!sameLevel||!lift.CanAdmitEntity||!inside||gap<.25f)
        {
            if(lift.ThresholdOccupant==entity.transform)lift.ThresholdOccupant=null;
            doorReach=doorPose=0;
            committed=false;
            return false;
        }
        bool mounted=corridor?.AboveFloor==true;
        if(!committed&&doorPose<=0&&(!entity.CanSee(player,DetectionRange,92,mounted)||
            local.z< -5.4f||Mathf.Abs(local.x)>2.15f))return false;
        // Set down outside the lintel. Her inverted reach extends almost two
        // metres ahead of the support point before her shoulders fold in.
        const float approachZ=-1.96f;
        var mark=cabin.TransformPoint(new Vector3(0,local.y,approachZ));
        if(!committed&&(local.z<approachZ-.05f||Mathf.Abs(local.x)>.12f||mounted))
        {
            if(gap<1.02f)return false;
            var side=cabin.TransformPoint(new Vector3(0,local.y,Mathf.Min(approachZ,local.z)));
            bool aligning=Mathf.Abs(local.x)>.55f;
            var goal=aligning?side:mark;
            pace=Mathf.MoveTowards(pace,PursuitSpeed*MovementScale,Acceleration*dt);
            bool landing=!aligning&&approachZ-local.z<=Mathf.Clamp(pace*.54f+.32f,1.25f,2.55f);
            if(mounted&&corridor.Step(entity,goal,pace,dt,!landing,out _,doorway:landing))
            {
                if(landing)entity.BraceEntrance(cabin,dt);
                return true;
            }
            return entity.Step(goal,pace,dt,move:HasshakuMove.FastSpiderCrawl);
        }
        var chest=player.transform.position+Vector3.up*1.19f;
        var passenger=cabin.InverseTransformPoint(chest);
        doorPose=local.z>.08f?1:Mathf.Min(1,doorPose+dt/.62f);
        bool wide=gap>=1.06f;
        if(!committed&&wide&&doorPose>=.34f)
        {
            if(Physics.SphereCast(cabin.TransformPoint(new Vector3(0,1.3f,-.94f)),.40f,cabin.forward,
                out var obstruction,1.13f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                !obstruction.transform.IsChildOf(player.transform))return false;
            committed=true;
            lift.ThresholdOccupant=entity.transform;
        }
        var at=entity.Floor;
        if(committed)
        {
            float advance=Mathf.SmoothStep(.56f,1.32f,doorPose);
            var approach=new Vector3(Mathf.Clamp(passenger.x*.38f,-.16f,.16f),local.y,
                Mathf.Clamp(passenger.z-1.03f,.135f,.42f));
            at=Vector3.MoveTowards(at,cabin.TransformPoint(approach),advance*dt);
            // The existing landing doors see the body only after she has committed to crossing.
            if(local.z>-.93f)lift.ThresholdOccupant=entity.transform;
        }
        float range=Vector3.Distance(at+Vector3.up*1.16f,chest);
        bool lastReach=!wide&&!committed&&gap>=.32f&&range<1.48f&&Mathf.Abs(passenger.x)<gap*.45f;
        bool contact=(committed&&local.z>.08f&&range<CaptureReach+.25f||lastReach)&&
            entity.CanReachPlayer(player,lastReach?1.52f:CaptureReach+.32f);
        doorReach=Mathf.MoveTowards(doorReach,contact?1:0,dt*(lastReach?4.3f:2.8f));
        entity.CabinPose(cabin,at,chest,dt,lastReach?1:doorPose,doorReach,
            wide?Mathf.Sin(doorPose*Mathf.PI):0);
        if(contact&&doorReach>=.98f&&lift.ClearDoorWidth>=.30f&&!lift.Moving)
        {
            Captured=entity.CabinCapture=true;
            lift.ThresholdOccupant=null;
        }
        if(!wide&&!committed&&!lastReach){doorReach=doorPose=0;return false;}
        return true;
    }

    void BeginRetreat(Vector3 player)
    {
        Set(Mode.Retreating);
        SeesPlayer=false;
        stairDirection=0;
        triedAlternateRetreat=false;
        retreatTarget=RetreatDestination(player,false);
    }

    void Retreat(Vector3 player,float seconds)
    {
        stateTime+=seconds;
        bool reached=Vector3.Distance(Position,retreatTarget)<.40f;
        if(!reached)
        {
            WalkToward(retreatTarget,1.72f*MovementScale,seconds,HasshakuMove.SpiderCrawl,false);
            if(IsStalled(seconds)&&!triedAlternateRetreat)
            {
                triedAlternateRetreat=true;
                retreatTarget=RetreatDestination(player,true);
                progressPosition=Position;
                stalledTime=0;
            }
            else if(triedAlternateRetreat&&stalledTime>3.4f&&Vector3.Distance(player,Position)>5.3f)
                reached=true;
        }
        if(!reached||stateTime<3f)return;
        lostSight=0;
        reacquireAfter=Time.time+2.2f;
        float best=float.PositiveInfinity;
        for(int index=0;index<route.Length;index++)
        {
            if(Vector3.Distance(route[index],player)<3.1f)continue;
            float penalty=Mathf.Abs(route[index].y-Position.y)>2.9f?3f:0;
            float distance=Vector3.Distance(route[index],Position)+penalty;
            if(distance>=best)continue;
            best=distance;
            nextPoint=index;
        }
        Set(Mode.Returning);
    }

    Vector3 RetreatDestination(Vector3 player,bool alternate)
    {
        if(PursuitStairs.Contains(Position))return stairs.RetreatLanding(Position,player,alternate);
        float y=Position.y;
        // Clear the stair approach or the office threshold before listening again.
        // Keep the fallback on this floor, on the opposite side of the hall.
        bool north=Position.z<4.8f;
        if(alternate)north=!north;
        return new Vector3(0,y,north?7.75f:2.80f);
    }

    bool IsStalled(float seconds)
    {
        if(corridor?.Transitioning==true||Vector3.Distance(progressPosition,Position)>.32f)
        {
            progressPosition=Position;
            stalledTime=0;
        }
        else stalledTime+=seconds;
        return stalledTime>1.9f;
    }

    bool WalkToward(Vector3 target,float speed,float dt,HasshakuMove ground,bool chase,float anticipation=-1)
    {
        if(departing)target=AlleyGuide(target);
        if(!stairs.TryGuide(entity.Floor,target,out var next,out bool flight,out bool stairRoute))return false;
        bool inStairs=stairs.ContainsWorld(entity.Floor);
        var local=stairs.Local(entity.Floor);
        if(pursuitSession&&inStairs)
        {
            if(flight)usedPursuitFlight=true;
            if(!flight&&usedPursuitFlight&&Mathf.Abs(local.z-9.56f)<.45f&&
                Mathf.Abs(local.y-Mathf.Round(local.y/2.9f)*2.9f)<.25f)
            {
                int landing=Mathf.RoundToInt(local.y/2.9f);
                if(lastPursuitLanding!=int.MinValue&&landing!=lastPursuitLanding)pursuitTransitions++;
                lastPursuitLanding=landing;
                usedPursuitFlight=false;
            }
        }
        HasshakuMove move=ground;
        if(flight&&inStairs)
        {
            if(chase)
            {
                move=wasOnFlight&&(Movement==HasshakuMove.StaircaseChase||entity.StairEntryFinished)?
                    HasshakuMove.StaircaseChase:HasshakuMove.StaircaseEnter;
                speed=Mathf.Min(speed,StairChaseSpeed);
            }
            else move=HasshakuMove.StaircaseTraversal;
        }
        else if(chase)
        {
            if(wasOnFlight)crawlAfterStairs=2.5f;
            if(stairRoute||crawlAfterStairs>0)move=HasshakuMove.FastSpiderCrawl;
        }
        wasOnFlight=flight&&inStairs;
        bool nearStairs=stairRoute&&Mathf.Abs(local.z-9.56f)<Mathf.Max(1.1f,speed*.56f+.48f)&&local.x<1.32f;
        if(corridor!=null&&corridor.Step(entity,next,speed,dt,
            !departing&&!inStairs&&!nearStairs&&!riding&&move!=HasshakuMove.ConfinedElevator,out bool moved))return moved;
        return entity.Step(next,speed,dt,onStairs:stairRoute||inStairs,move:move,
            anticipation:!stairRoute&&!inStairs&&move!=HasshakuMove.ConfinedElevator?anticipation:-1);
    }

    Vector3 AlleyGuide(Vector3 target)
    {
        var from=entity.Floor;
        // Entrance at (22,64), west along the existing side street at z=58,
        // then south down the original alley. Guide around the solid corner houses.
        if(from.z>departureOrigin.z-.8f&&target.z<departureOrigin.z-.8f)
            return departureOrigin+new Vector3(0,.04f,-1.5f);
        if(from.z>59&&target.z<59)return new Vector3(22,.04f,58);
        if(from.x>1&&target.z<55)return new Vector3(0,.04f,58);
        if(from.z<55&&target.x>3)return new Vector3(0,.04f,58);
        return target;
    }

    void Face(Vector3 at,float seconds)
    {
        if(corridor?.AboveFloor==true)return;
        var heading=Vector3.ProjectOnPlane(at-Position,Vector3.up);
        if(heading.sqrMagnitude>.015f)
            entity.transform.rotation=Quaternion.RotateTowards(entity.transform.rotation,Quaternion.LookRotation(heading),seconds*100);
    }

    void IdlePose(string clip,float seconds)
    {
        if(corridor!=null&&corridor.Step(entity,entity.Floor,0,seconds,
            !departing&&!riding&&!stairs.ContainsWorld(entity.Floor),out _))return;
        entity.PlayPose(clip,seconds,loop:clip!="ThreatenedPosture");
    }

    void Set(Mode next)
    {
        if(State==next)return;
        if(next==Mode.Chasing&&!pursuitSession)
        {
            pursuitSession=true;pursuitTransitions=0;pursuitSeconds=0;usedPursuitFlight=false;
            float height=stairs.Local(Position).y;
            lastPursuitLanding=Mathf.Abs(height-Mathf.Round(height/2.9f)*2.9f)<.25f?
                Mathf.RoundToInt(height/2.9f):int.MinValue;
        }
        if(next==Mode.Returning){pursuitSession=false;stairDirection=0;}
        if(next==Mode.Searching)searchOrigin=Position;
        State=next;
        stateTime=0;
        captureTime=0;
        progressPosition=Position;
        stalledTime=0;
    }

#if UNITY_EDITOR
    internal void PreviewCeilingApproach(Vector3 goal)
    {
        // This preview starts in the middle of a chase. Settle the production
        // mount at the real ceiling before the first visible frame.
        if(corridor==null)return;
        for(int i=0;i<48;i++)
        {
            if(!corridor.Step(entity,goal,0,1f/30,true,out _)||!corridor.Transitioning)break;
        }
    }

    internal void PreviewState(Mode value,Vector3 at)
    {
        lastKnown=at;
        Set(value);
    }
#endif
}
