using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(ElevatorController))]
public sealed class ElevatorPassengerService : MonoBehaviour
{
    enum Stage { Waiting, Entering, Riding, Exiting, BackingOut, BackingIn }
    sealed class Trip
    {
        public NarrativeActor actor;
        public int from,to,slot=-1,exit;
        public bool escorted;
        public Stage stage;
        public float elapsed, stalled, retryAfter, originalRadius;
        public Vector3 lastPosition;
        public Action boarded, moving;
        public Action<int> finished;
        public Func<bool> readyToDepart,canContinue;
    }

    public Vector3[] standingPositions={new Vector3(.45f,.04f,1.27f),new Vector3(-.44f,.04f,.88f)};
    [Min(.1f)]public float playerClearance=.55f;
    [Min(1)]public float escortGraceSeconds=24;
    readonly List<Trip> trips=new List<Trip>();
    ElevatorController lift;
    void Awake()=>lift=GetComponent<ElevatorController>();
    internal bool HasTrips=>trips.Count>0;
    public int AboardCount
    {
        get
        {
            int count=0;
            foreach(var trip in trips)if(trip.actor!=null&&lift.HasPassenger(trip.actor.Body))count++;
            return count;
        }
    }
    public Vector3 HallPoint(int floor,float lane=0,float distance=1.34f)=>
        lift.Landing(floor).TransformPoint(new Vector3(lane,.04f,-distance));

    public bool Travel(NarrativeActor actor,int from,int to,bool escorted,Action boarded,Action moving,Action<int> finished,
        Func<bool> readyToDepart=null,Func<bool> canContinue=null)
    {
        if(actor==null||from==to||lift.Landing(from)==null||lift.Landing(to)==null||
            trips.Exists(t=>t.actor==actor))return false;
        trips.Add(new Trip{actor=actor,from=from,to=to,escorted=escorted,boarded=boarded,moving=moving,
            finished=finished,readyToDepart=readyToDepart,canContinue=canContinue});
        return true;
    }

    public void Cancel(NarrativeActor actor)
    {
        var trip=trips.Find(t=>t.actor==actor);
        if(trip!=null)Release(trip);
    }

    void Release(Trip trip)
    {
        if(trip.actor!=null)
        {
            lift.SetCrossing(trip.actor.Body,false);
            lift.SetPassenger(trip.actor.Body,false);
            RestoreRadius(trip);
            trip.actor.StopWalking();
        }
        trips.Remove(trip);
    }

    void OnDisable()
    {
        for(int i=trips.Count-1;i>=0;i--)Release(trips[i]);
        if(lift!=null)lift.ClearPassengerRequests();
    }

    void Update()
    {
        if(GameShell.Paused||lift.EmergencyHold)return;
        lift.ClearPassengerRequests();
        var scan=InteractionScanner.Active;
        var player=scan!=null?scan.transform:null;
        bool available=StoryDirector.Active?.OrdinaryElevatorAvailable!=false&&!lift.StoryInControl;
        for(int i=trips.Count-1;i>=0;i--)
        {
            var trip=trips[i];
            if(trip.actor==null){Release(trip);continue;}
            trip.elapsed+=Time.deltaTime;
            switch(trip.stage)
            {
                case Stage.Waiting:BoardWhenReady(trip,player,available);break;
                case Stage.Entering:
                    if(!trip.actor.Walking){Boarded(trip);break;}
                    if(Stalled(trip))BackAway(trip,true);
                    break;
                case Stage.Riding:Ride(trip,player,available);break;
                case Stage.Exiting:
                    if(!trip.actor.Walking){FinishExit(trip);break;}
                    if(Stalled(trip))BackAway(trip,false);
                    break;
                case Stage.BackingOut:
                    if(trip.actor.Walking)break;
                    lift.SetCrossing(trip.actor.Body,false);
                    RestoreRadius(trip);
                    trip.slot=-1;
                    trip.stage=Stage.Waiting;
                    trip.retryAfter=Time.time+.75f;
                    break;
                case Stage.BackingIn:
                    if(trip.actor.Walking)break;
                    lift.SetCrossing(trip.actor.Body,false);
                    lift.SetPassenger(trip.actor.Body,true);
                    trip.stage=Stage.Riding;
                    trip.retryAfter=Time.time+.75f;
                    break;
            }
        }
    }

    void BoardWhenReady(Trip trip,Transform player,bool available)
    {
        if(!available||!lift.HasPower||Time.time<trip.retryAfter||trip.canContinue?.Invoke()==false)return;
        bool waitForPlayer=trip.escorted&&trip.elapsed<escortGraceSeconds;
        if(waitForPlayer&&(player==null||Vector3.Distance(player.position,HallPoint(trip.from))>3&&!lift.IsInside(player)))return;
        if(!lift.DoorsReady(trip.from))
        {
            lift.RequestPassengerFloor(trip.from);
            return;
        }
        int slot=FindSpace(player);
        if(slot<0)return;
        // Finish passengers' exits before admitting someone at the same stop.
        if(trips.Exists(t=>Crossing(t)||t.stage==Stage.Riding&&t.to==trip.from))return;
        trip.slot=slot;
        trip.stage=Stage.Entering;
        trip.originalRadius=trip.actor.Body.radius;
        // The cabin rails narrow the available walking lane.
        trip.actor.Body.radius=Mathf.Min(trip.originalRadius,.18f);
        float lane=standingPositions[slot].x*.71f;
        float side=Mathf.Sign(lane)*.47f;
        float seatDepth=standingPositions[slot].z;
        var standing=lift.cabin.TransformPoint(standingPositions[slot]);
        BeginCrossing(trip);
        trip.actor.Follow(new[]{HallPoint(trip.from,lane,.43f),
            lift.cabin.TransformPoint(new Vector3(lane,.04f,.46f)),
            lift.cabin.TransformPoint(new Vector3(side,.04f,.60f)),
            lift.cabin.TransformPoint(new Vector3(side,.04f,seatDepth)),standing},tolerance:.073f);
    }

    static bool Crossing(Trip trip)=>trip.stage==Stage.Entering||trip.stage==Stage.Exiting||
        trip.stage==Stage.BackingOut||trip.stage==Stage.BackingIn;

    void BeginCrossing(Trip trip)
    {
        lift.SetCrossing(trip.actor.Body,true);
        trip.stalled=0;
        trip.lastPosition=trip.actor.transform.position;
    }

    bool Stalled(Trip trip)
    {
        var here=trip.actor.transform.position;
        if((here-trip.lastPosition).sqrMagnitude>.025f*.025f)
        {
            trip.stalled=0;
            trip.lastPosition=here;
        }
        trip.stalled+=Time.deltaTime;
        return trip.stalled>3.5f;
    }

    void Boarded(Trip trip)
    {
        trip.actor.StopWalking();
        lift.SetCrossing(trip.actor.Body,false);
        lift.SetPassenger(trip.actor.Body,true);
        trip.stage=Stage.Riding;
        trip.elapsed=0;
        trip.boarded?.Invoke();
    }

    void FinishExit(Trip trip)
    {
        Release(trip);
        trip.finished?.Invoke(trip.exit);
    }

    static void RestoreRadius(Trip trip)
    {
        if(trip.originalRadius<=0)return;
        trip.actor.Body.radius=trip.originalRadius;
        trip.originalRadius=0;
    }

    void BackAway(Trip trip,bool entering)
    {
        var local=lift.cabin.InverseTransformPoint(trip.actor.transform.position);
        float lane=standingPositions[trip.slot].x*.65f;
        if(entering&&local.z>.52f){Boarded(trip);return;}
        if(!entering&&local.z<-.45f){FinishExit(trip);return;}
        if(entering)
        {
            trip.stage=Stage.BackingOut;
            trip.actor.Follow(new[]{HallPoint(trip.from,lane,.42f),HallPoint(trip.from,lane)},tolerance:.10f);
        }
        else
        {
            trip.stage=Stage.BackingIn;
            var inside=lift.cabin.TransformPoint(standingPositions[trip.slot]);
            trip.actor.Follow(new[]{inside},tolerance:.10f);
        }
    }

    int FindSpace(Transform player)
    {
        bool playerInside=player!=null&&lift.IsInside(player);
        int best=-1;
        float clearance=playerClearance*playerClearance;
        for(int i=0;i<standingPositions.Length;i++)
        {
            if(trips.Exists(t=>t.slot==i))continue;
            if(!playerInside)return i;
            float distance=Vector3.ProjectOnPlane(lift.cabin.TransformPoint(standingPositions[i])-player.position,Vector3.up).sqrMagnitude;
            if(distance>=clearance){clearance=distance;best=i;}
        }
        return best;
    }

    void Ride(Trip trip,Transform player,bool available)
    {
        if(lift.Moving)
        {
            if(player!=null&&lift.IsInside(player)&&lift.TargetFloor==trip.to)
            {
                trip.moving?.Invoke();
                trip.moving=null;
            }
            return;
        }
        if(trip.canContinue?.Invoke()==false)return;
        if(lift.DoorsReady(trip.to)||(!available||!lift.HasPower)&&lift.DoorsReady(lift.currentFloor))
        {
            if(Time.time<trip.retryAfter||trips.Exists(Crossing))return;
            trip.exit=lift.currentFloor;
            trip.stage=Stage.Exiting;
            float lane=standingPositions[trip.slot].x*.65f;
            float side=Mathf.Sign(lane)*.47f;
            BeginCrossing(trip);
            lift.SetPassenger(trip.actor.Body,false);
            trip.actor.Follow(new[]{lift.cabin.TransformPoint(new Vector3(side,.04f,standingPositions[trip.slot].z)),
                lift.cabin.TransformPoint(new Vector3(side,.04f,.60f)),lift.cabin.TransformPoint(new Vector3(lane,.04f,.46f)),
                HallPoint(trip.exit,lane,.46f),HallPoint(trip.exit,lane)},tolerance:.073f);
            return;
        }
        if(available&&(trip.readyToDepart?.Invoke()??true)&&(!trip.escorted||trip.elapsed>=escortGraceSeconds))
            lift.RequestPassengerFloor(trip.to);
    }
}
