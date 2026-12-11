using UnityEngine;

// Centre line of the two concrete flights and the landings built by StairwellReconstruction.
// HallwayEntity still checks the live doors, floor and walls before taking each step.
internal sealed class PursuitStairs
{
    const int Floors=7;
    const float Storey=2.9f,LandingZ=9.56f,TurnZ=13.10f,Left=-4.68f,Right=-2.94f;
    readonly Vector3[] line=new Vector3[(Floors-1)*5+1];
    readonly StairAccessDoor[] doors=new StairAccessDoor[Floors];
    Vector3 origin;
    internal void Rebase(Vector3 offset)=>origin+=offset;
    internal bool ContainsWorld(Vector3 at)=>Contains(at-origin);
    internal Vector3 Local(Vector3 at)=>at-origin;

#if UNITY_EDITOR
    internal void DrawDevelopmentRoute()
    {
        Gizmos.color=new Color(.2f,.75f,1,.7f);
        for(int i=1;i<line.Length;i++)Gizmos.DrawLine(line[i-1]+origin,line[i]+origin);
        for(int i=0;i<doors.Length;i++)
        {
            var door=doors[i];
            bool accessible=door==null||!door.locked&&!door.MaintenanceClosure&&
                (door.basementAccess==null||door.basementAccess.CanEnter);
            Gizmos.color=accessible?Color.cyan:Color.red;
            Gizmos.DrawLine(Portal(i,true)+origin,HallCorner(i)+origin);
        }
    }
#endif

    internal PursuitStairs()
    {
        for(int floor=0;floor<Floors;floor++)
        {
            float y=Height(floor);
            int index=floor*5;
            line[index]=new Vector3(Right,y,LandingZ);
            if(floor==Floors-1)break;
            line[index+1]=new Vector3(Left,y,LandingZ);
            line[index+2]=new Vector3(Left,y+Storey*.5f,12.61f);
            line[index+3]=new Vector3(Left,y+Storey*.5f,TurnZ);
            line[index+4]=new Vector3(Right,y+Storey*.5f,TurnZ);
        }
        foreach(var door in Object.FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None))
            if(door.name=="Stairwell Door"&&InsideShaftWall(door.transform.position))
                doors[Level(door.transform.position)]=door;
    }

    static bool InsideShaftWall(Vector3 at)=>Mathf.Abs(at.x+2.21f)<.65f&&Mathf.Abs(at.z-LandingZ)<.55f;
    internal static bool Contains(Vector3 at)=>at.x< -2.34f&&at.x> -5.34f&&at.z>8.49f&&at.z<13.90f&&at.y> -3.13f;
    static int Level(Vector3 at)=>Mathf.Clamp(Mathf.RoundToInt(at.y/Storey)+1,0,Floors-1);
    static float Height(int level)=>(level-1)*Storey;
    static Vector3 Portal(int floor,bool inside)=>new(inside?-2.72f:-1.53f,Height(floor),LandingZ);
    static Vector3 HallCorner(int floor)=>new(-.73f,Height(floor),LandingZ);
    static float FlatDistance(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(b-a,Vector3.up).magnitude;

    internal bool TryGuide(Vector3 from,Vector3 target,out Vector3 next,out bool flight,out bool stairRoute)
    {
        bool result=GuideLocal(from-origin,target-origin,out next,out flight,out stairRoute);
        next+=origin;
        return result;
    }

    bool GuideLocal(Vector3 from,Vector3 target,out Vector3 next,out bool flight,out bool stairRoute)
    {
        int start=Level(from),destination=Level(target);
        bool inside=Contains(from),finishInside=Contains(target);
        stairRoute=inside||finishInside||start!=destination;
        next=target;
        flight=false;
        // The office has one real opening in the lobby wall. Align with it
        // on either side so a breach or retreat never cuts across that wall.
        bool startInOffice=start==1&&from.x< -1.78f&&from.z is >2.1f and <6.58f;
        bool targetInOffice=destination==1&&target.x< -2.23f&&target.z is >2.1f and <6.58f;
        if(startInOffice&&!targetInOffice)
        {
            next=new Vector3(Mathf.Abs(from.z-5.77f)>.19f?-3.02f:-1.43f,0,5.77f);
            stairRoute=false;
            return true;
        }
        if(start==1&&targetInOffice&&!startInOffice&&!inside)
        {
            next=new Vector3(Mathf.Abs(from.z-5.77f)>.19f?-.84f:-2.66f,0,5.77f);
            stairRoute=false;
            return true;
        }
        if(!stairRoute)
        {
            if(from.x< -1.20f&&from.z>8.80f&&target.z<9.10f)next=HallCorner(start);
            return true;
        }
        if(!inside)
        {
            var entry=Portal(start,false);
            if(from.x>-.94f&&Mathf.Abs(from.z-LandingZ)>.19f)next=HallCorner(start);
            else if(FlatDistance(from,entry)>.17f&&from.x>entry.x+.05f)next=entry;
            else
            {
                if(!Passable(start))return false;
                next=Portal(start,true);
            }
            return true;
        }

        // Crossing the shaft boundary is not yet enough clearance to turn onto
        // a flight. First bring the whole body past the door jamb on the landing.
        if((start!=destination||finishInside)&&from.x>Right+.10f&&
           Mathf.Abs(from.y-Height(start))<.35f&&Mathf.Abs(from.z-LandingZ)<.65f)
        {
            next=line[start*5];
            return true;
        }
        float current=Project(from),goal=finishInside?Project(target):destination*5;
        if(!finishInside&&Mathf.Abs(current-goal)<.55f&&Mathf.Abs(from.y-Height(destination))<.32f&&
           from.x> -3.06f&&Mathf.Abs(from.z-LandingZ)<.25f)
        {
            if(!Passable(destination))return false;
            next=Portal(destination,false);
            return true;
        }
        // Enter the landing squarely before taking the diagonal onto a flight.
        // At the edge of the shaft the nearest route segment can already be the flight below.
        if(from.x>Right+.09f&&Mathf.Abs(from.z-LandingZ)<.65f&&Mathf.Abs(from.y-Height(start))<.28f)
        {
            next=line[start*5];
            return true;
        }
        bool ascending=goal>=current;
        int segment=Mathf.Clamp(ascending?Mathf.FloorToInt(current+.035f):Mathf.CeilToInt(current-.035f)-1,0,line.Length-2);
        int end=ascending?segment+1:segment;
        if(ascending?goal<end:goal>end)
        {
            int edge=Mathf.Min(Mathf.FloorToInt(goal),line.Length-2);
            next=Vector3.Lerp(line[edge],line[edge+1],goal-edge);
            if(FlatDistance(from,next)<.14f&&finishInside)next=target;
        }
        else next=line[end];
        flight=Mathf.Abs(line[segment+1].y-line[segment].y)>.5f;
        return true;
    }

    bool Passable(int floor)
    {
        var door=doors[floor];
        if(!CanOpen(door))return false;
        // A previously unlocked leaf swings normally. The physical sweep waits for its clearance.
        if(!door.open)door.open=true;
        return true;
    }

    static bool CanOpen(StairAccessDoor door)=>door!=null&&!door.locked&&
        (door.open||!door.MaintenanceClosure)&&(door.basementAccess==null||door.basementAccess.CanEnter);

    internal bool CanRoamTo(Vector3 from,Vector3 target)
    {
        int start=Level(from),destination=Level(target);
        if(start==destination&&!Contains(from))return true;
        return (Contains(from)||CanOpen(doors[start]))&&CanOpen(doors[destination]);
    }

    internal bool HearStairs(Vector3 from,Vector3 listenerTarget,bool extended=false)
    {
        from-=origin;listenerTarget-=origin;
        if(!Contains(listenerTarget))return false;
        if(Contains(from))
        {
            float a=Project(from),b=Project(listenerTarget);
            // Adjacent route sections can be heard through turns. Opposite flights several levels
            // away cannot refresh the target simply because they overlap in plan.
            return Mathf.Abs(a-b)<(extended?3.25f:2.15f)&&Vector3.Distance(from,listenerTarget)<(extended?6.2f:4.7f);
        }
        int floor=Level(from);
        var door=doors[floor];
        return door!=null&&door.open&&!door.locked&&FlatDistance(from,Portal(floor,false))<(extended?5f:3.2f)&&
            Mathf.Abs(Project(listenerTarget)-floor*5)<(extended?3.85f:1.65f);
    }

    internal Vector3 ExitAlong(Vector3 heardAt,int direction,bool intoCorridor=false)
    {
        heardAt-=origin;
        float level=heardAt.y/Storey+1;
        int next=direction>0?Mathf.CeilToInt(level-.10f):Mathf.FloorToInt(level+.10f);
        next=Mathf.Clamp(next,0,Floors-1);
        return (intoCorridor?HallCorner(next):Portal(next,false))+origin;
    }

    internal Vector3 RetreatLanding(Vector3 from,Vector3 player,bool alternate)
    {
        float at=Project(from);
        float playerAt=Contains(player)?Project(player):Level(player)*5;
        int below=Mathf.Max(1,Mathf.FloorToInt((at-1.1f)*.2f)*5+3);
        int above=Mathf.Min(line.Length-1,Mathf.CeilToInt((at+1.1f)*.2f)*5-2);
        bool goUp=at>=playerAt;
        if(alternate)goUp=!goUp;
        int destination=goUp&&above>at+.8f||below>=at-.8f?above:below;
        return line[destination];
    }

    float Project(Vector3 at)
    {
        float result=0,best=float.PositiveInfinity;
        for(int index=0;index<line.Length-1;index++)
        {
            var segment=line[index+1]-line[index];
            float t=Mathf.Clamp01(Vector3.Dot(at-line[index],segment)/segment.sqrMagnitude);
            var offset=at-(line[index]+segment*t);
            offset.y*=2.5f;
            if(offset.sqrMagnitude>=best)continue;
            best=offset.sqrMagnitude;
            result=index+t;
        }
        return result;
    }

    internal sealed class BackwardRule
    {
        InteractionScanner player;
        int flight=-1;
        string retry;
        float approach,wrongDistance,wrongRise;

        internal void Observe(StoryDirector story,InteractionScanner current,Vector3 from,Vector3 at)
        {
            if(current==null||current.eyes==null||current.gameObject.scene.name!="Apartment")return;
            if(player!=current){player=current;flight=-1;}
            if(GameTransitions.Busy||current.menuOpen||current.cutscenePlaying||story.FatalSequenceActive)
            {flight=-1;return;}
            var movement=at-from;
            if(movement.sqrMagnitude>4f){flight=-1;return;}
            int before=Flight(from,out float previousSupport),after=Flight(at,out float support);
            int next=after>=0?after:before;
            if(next<0){flight=-1;return;}
            var horizontal=Vector3.ProjectOnPlane(movement,Vector3.up);
            if(horizontal.sqrMagnitude<.0000000001f)return;
            if(flight!=next)
            {
                flight=next;
                wrongDistance=wrongRise=approach=0;
                bool ascending=(at.z>from.z)==(next%2==0);
                var landing=EntryLanding(next,ascending);
                retry=story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),"Before using the staircase",
                    landing,landing+horizontal.normalized);
            }
            float travel=horizontal.magnitude;
            approach+=travel;
            var facing=Vector3.ProjectOnPlane(current.transform.forward,Vector3.up).normalized;
            if(Vector3.Dot(horizontal/travel,facing)<=-.45f)
            {
                if(approach>.72f&&story.state.night==2&&!story.Has("n2.stairs.done"))story.Emit("n2.stairs.done");
            }
            else if(approach>.24f)
            {
                wrongDistance+=travel;
                wrongRise+=Mathf.Max(Mathf.Abs(movement.y),Mathf.Abs(support-previousSupport));
                if(wrongDistance>=.70f&&wrongRise>=.19f)
                    story.LethalViolation("S01",retry);
            }
            if(after<0)flight=-1;
        }

        static int Flight(Vector3 at,out float support)
        {
            support=at.y;
            if(!Contains(at)||at.z is <9.80f or >12.90f)return -1;
            if(Physics.Raycast(at+Vector3.up*.08f,Vector3.down,out var tread,1.15f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&tread.normal.y>.67f)support=tread.point.y;
            int level=Mathf.Clamp(Mathf.FloorToInt((support+Storey+.005f)/Storey),0,Floors-1);
            float rise=support-Height(level);
            if(at.x< -3.85f&&rise is >.09f and <1.46f)return level*2;
            if(at.x> -3.60f&&rise is >1.47f and <2.85f)return level*2+1;
            return -1;
        }

        static Vector3 EntryLanding(int flight,bool up)
        {
            float y=Height(flight/2)+.045f;
            bool upper=(flight&1)==1;
            float lane=upper?Right:Left;
            return upper?(up?new(lane,y+Storey*.5f,TurnZ):new(lane,y+Storey,LandingZ)):
                (up?new(lane,y,LandingZ):new(lane,y+Storey*.5f,TurnZ));
        }
    }
}
