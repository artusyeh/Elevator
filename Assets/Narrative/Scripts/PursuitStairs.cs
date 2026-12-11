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
        if(door==null||door.locked||(!door.open&&door.MaintenanceClosure)||
           door.basementAccess!=null&&!door.basementAccess.CanEnter)return false;
        // A previously unlocked leaf swings normally. The physical sweep waits for its clearance.
        if(!door.open)door.open=true;
        return true;
    }

    internal bool HearStairs(Vector3 from,Vector3 listenerTarget)
    {
        from-=origin;listenerTarget-=origin;
        if(!Contains(listenerTarget))return false;
        if(Contains(from))
        {
            float a=Project(from),b=Project(listenerTarget);
            // Adjacent route sections can be heard through turns. Opposite flights several levels
            // away cannot refresh the target simply because they overlap in plan.
            return Mathf.Abs(a-b)<2.15f&&Vector3.Distance(from,listenerTarget)<4.7f;
        }
        int floor=Level(from);
        var door=doors[floor];
        return door!=null&&door.open&&!door.locked&&FlatDistance(from,Portal(floor,false))<3.2f&&
            Mathf.Abs(Project(listenerTarget)-floor*5)<1.65f;
    }

    internal Vector3 ExitAlong(Vector3 heardAt,int direction)
    {
        heardAt-=origin;
        float level=heardAt.y/Storey+1;
        int next=direction>0?Mathf.CeilToInt(level-.10f):Mathf.FloorToInt(level+.10f);
        return Portal(Mathf.Clamp(next,0,Floors-1),false)+origin;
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
}
