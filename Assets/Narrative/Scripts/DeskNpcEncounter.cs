using System;
using UnityEngine;

public sealed class DeskNpcEncounter : MonoBehaviour
{
    const string FalseItoVisit="false-ito";
    internal const string FalseItoArrival="n6.ito.at.landing";
    internal static readonly Vector3 FalseItoLanding=new(.34f,8.74f,8.51f);

    [Serializable]
    public sealed class Scenario
    {
        public OfficeVisit visit;
        public NarrativeActor prefab;
        public DialogueEntry conversation;
        public string observationSignal;
        public DialogueEntry conversationAfterObservation;
        public DialogueEntry escortRequest, rideConversation;
        public int destinationFloor;
        public Transform[] roomRoute;
        public NpcHomeDoor home;
        public Transform inside;
        [Range(1,7)]public int night=1;
        public string workStep="work";
        [Min(0)]public int minimumCompletedJobs;
        public string playerArea;
        [Range(0,3)]public int knocks;
        public bool queueAutomatically;
        [TextArea]public string modelCredit;
    }

    public OfficeDeskDuty desk;
    public NpcEntranceDoor entrance;
    public Scenario[] scenarios;
    public Transform[] entryRoute, elevatorRoute, exitRoute;
    public Transform knockPoint;
    public AudioSource glassSound;
    public CctvSystem cctv;
    public ElevatorPassengerService elevator;
    public NarrativeSignalZone[] areaZones;
    public NarrativeActor Actor {get;private set;}
    public int KnocksPlayed {get;private set;}
    StoryDirector Story=>StoryDirector.Active;
    OfficeDeskState DeskState=>Story?.state?.officeDesk;
    public OfficeNpcProgress Current=>!string.IsNullOrEmpty(DeskState?.encounter?.id)?DeskState.encounter:null;
    public string QueuedId=>DeskState?.queuedEncounter;

    OfficeDeskState appliedState;
    Scenario active;
    Scenario finalIto,falseItoVisit;
    internal NarrativeActor FalseItoAtLanding { get; private set; }
    Transform head, shoulder, elbow, hand;
    DialogueEntry catchUpDialogue;
    NarrativeActor interceptedNakamura,nakamuraBody;
    float attentionTime, nextSpawnCheck, phaseTime;
    bool liftJourneyActive,waitingForEntrance,entranceColliderIgnored;

    int Night=>Story.state.night;
    bool ItoFarewell=>Night==5&&active?.visit.id=="ito";
    bool NakamuraFarewell=>Night==6&&active?.visit.id=="nakamura";
    bool IsFalseIto=>active?.visit.id==FalseItoVisit;
    internal NarrativeActor ModelOf(string id)=>Array.Find(scenarios,item=>item.visit.id==id)?.prefab;
    internal NpcHomeDoor HomeOf(string id)=>Array.Find(scenarios,item=>item.visit.id==id)?.home;

    Scenario FindScenario(string id)
    {
        if(Night==7&&id=="nakamura")return null;
        if(Night==6&&id==FalseItoVisit)
            return falseItoVisit??=new Scenario{night=6,prefab=ModelOf("ito"),destinationFloor=4,
                visit=new OfficeVisit{id=FalseItoVisit,name="False Ito",kind=OfficeVisitorKind.Delivery,
                    destination="000",purpose="Delivery"}};
        if(Night!=5||id!="ito")return Array.Find(scenarios,item=>item.night==Night&&item.visit.id==id);
        if(finalIto!=null)return finalIto;
        var basis=Array.FindLast(scenarios,item=>item.visit.id=="ito"&&item.destinationFloor>1);
        if(basis==null)return null;
        return finalIto=new Scenario{night=5,prefab=basis.prefab,conversation=LateNpcDialogue.ItoArrival,
            destinationFloor=basis.destinationFloor,roomRoute=basis.roomRoute,minimumCompletedJobs=1,
            knocks=basis.knocks,queueAutomatically=true,modelCredit=basis.modelCredit,
            visit=new OfficeVisit{id="ito",name=basis.visit.name,kind=basis.visit.kind,
                destination=basis.visit.destination,purpose="Delivery"}};
    }
    DialogueEntry ActiveConversation=>active.conversationAfterObservation!=null&&
        !string.IsNullOrEmpty(active.observationSignal)&&Story.Has(active.observationSignal)?
        active.conversationAfterObservation:active.conversation;

    void OnEnable()
    {
        desk.BeginConversation=Talk;
        foreach(var scenario in scenarios)
            if(scenario?.home!=null)scenario.home.RoomNumber=scenario.visit?.destination;
    }
    void OnDisable(){desk.BeginConversation=null;if(elevator!=null&&Actor!=null)elevator.Cancel(Actor);}

    public bool Queue(string id)
    {
        if(Story?.WorkInteractionsAvailable!=true||DeskState==null||Current!=null||!string.IsNullOrEmpty(QueuedId)||
            DeskState.handled.Contains(id)||FindScenario(id)==null)return false;
        DeskState.queuedEncounter=id;
        Story.SaveCheckpoint();
        return true;
    }

    void Update()
    {
        if(GameShell.Paused||Story?.FatalSequenceActive==true)return;
        if(DeskState!=appliedState)
        {
            appliedState=DeskState;
            interceptedNakamura=null;
            if(nakamuraBody!=null)Destroy(nakamuraBody.gameObject);
            nakamuraBody=null;
            if(Actor!=null){if(elevator!=null)elevator.Cancel(Actor);Destroy(Actor.gameObject);}
            Actor=null;
            if(Current!=null)RestoreActor();
        }
        if(DeskState==null)return;
        if(Current==null)
        {
            if(Story.OfficeEncounterAvailable&&Time.unscaledTime>=nextSpawnCheck)
            {
                nextSpawnCheck=Time.unscaledTime+.2f;
                LookForArrival();
            }
            return;
        }
        if(Actor==null||Actor==interceptedNakamura)return;
        phaseTime+=Time.deltaTime;
        UpdateEntrance();
        CaptureProgress();
        if(UpdateCatchUpConversation())return;
        if(Current.phase==OfficeNpcPhase.ExitingHome&&active.home.IsOpen&&!Actor.Walking)
            FollowOutOfHome();
        if(!Story.WorkInteractionsAvailable&&(Current.phase==OfficeNpcPhase.Entering||Current.phase==OfficeNpcPhase.Attention||
            Current.phase==OfficeNpcPhase.Waiting||Current.phase==OfficeNpcPhase.ToElevator||
            Current.phase==OfficeNpcPhase.WaitingForPower))
        {
            Leave();
            return;
        }
        if(HandleOutageWait())return;
        if(Current.phase==OfficeNpcPhase.Attention||Current.phase==OfficeNpcPhase.Waiting)
        {
            var forward=desk.visitorWindowMark.forward;
            Actor.transform.rotation=Quaternion.RotateTowards(Actor.transform.rotation,Quaternion.LookRotation(forward),220*Time.deltaTime);
        }
        if(Current.phase==OfficeNpcPhase.Attention)
        {
            if(desk.Waiting?.id==Current.id)ChangePhase(OfficeNpcPhase.Waiting);
            else if(desk.CanAcceptArrival)AttendWindow();
        }
        if(Current.phase==OfficeNpcPhase.Waiting&&desk.Waiting?.id!=Current.id)
        {
            if(active.visit.RequiresSignIn&&!DeskState.signedIn.Exists(row=>row.id==Current.id&&!row.left))return;
            ChangePhase(OfficeNpcPhase.ToElevator);
            if(active.escortRequest!=null)
                Story.PlayOfficeDialogue(active.escortRequest,null);
            Follow(elevatorRoute);
        }
        else if(Current.phase==OfficeNpcPhase.Waiting&&!active.visit.RequiresSignIn&&phaseTime>10&&
            !Story.Dialogue.Has(ActiveConversation.id))
            desk.Depart(Current.id);

        if(Current.phase==OfficeNpcPhase.AtRoom)VisitRoom();
        if(Current.phase==OfficeNpcPhase.AtDesk)
        {
            if(ItoFarewell||NakamuraFarewell)
            {
                UpdateFarewell();
                return;
            }
            var visit=DeskState.signedIn.Find(row=>row.id==Current.id);
            if(visit?.left==true)Leave();
            else if(!Story.WorkInteractionsAvailable&&(!Story.AcceptsVisitorHandover||Story.CurrentId=="leave"))
            {desk.Depart(Current.id);Leave();}
        }
    }

    void UpdateEntrance()
    {
        if(entrance==null)return;
        bool inbound=Current.phase==OfficeNpcPhase.Entering;
        bool outbound=Current.phase==OfficeNpcPhase.Leaving;
        var p=Actor.transform.position;
        bool inApproach=(outbound||inbound&&(Actor.Waypoint>0||p.z>=0))&&
            p.z>=-1.54f&&p.z<=1.50f&&Mathf.Abs(p.x)<2.2f;
        entrance.SetPassing(inApproach,inbound);
        bool open=inApproach&&entrance.IsOpen;
        if(open!=entranceColliderIgnored&&entrance.playerTravelCollider!=null)
        {
            Physics.IgnoreCollision(Actor.Body,entrance.playerTravelCollider,open);
            entranceColliderIgnored=open;
        }
        if(inApproach&&!open)
        {
            Actor.StopWalking();
            waitingForEntrance=true;
        }
        else if(waitingForEntrance)
        {
            waitingForEntrance=false;
            if(inbound||outbound)Follow(inbound?entryRoute:exitRoute,Actor.Waypoint);
        }
    }

    void LookForArrival()
    {
        if(!desk.CanAcceptArrival)return;
        var scenario=string.IsNullOrEmpty(QueuedId)?FindScheduled():
            FindScenario(QueuedId);
        if(scenario==null||!Eligible(scenario,string.IsNullOrEmpty(QueuedId)))return;
        bool departsHome=Night==6&&scenario.visit.id=="nakamura"&&scenario.home!=null&&scenario.inside!=null;
        if(!departsHome&&SpawnVisible())return;
        DeskState.queuedEncounter=null;
        DeskState.encounter=new OfficeNpcProgress{id=scenario.visit.id,
            phase=departsHome?OfficeNpcPhase.ExitingHome:OfficeNpcPhase.Entering,
            position=departsHome?scenario.inside.position:desk.futureEntranceBuffer.position,
            floor=departsHome?scenario.destinationFloor:1,yaw=90};
        RestoreActor();
        Story.SaveCheckpoint();
    }

    Scenario FindScheduled()
    {
        if(Night==6&&Story.Has("n6.window.seen")&&!Story.Has(FalseItoArrival)&&!Story.Has("n6.ito.false")&&
           !Story.LateCallbackActive&&FindScenario(FalseItoVisit) is { } falseIto&&falseIto.prefab!=null&&Eligible(falseIto))
            return falseIto;
        if(Night==5)
        {
            var ito=FindScenario("ito");
            if(ito!=null&&Eligible(ito))return ito;
        }
        return Array.Find(scenarios,item=>item.queueAutomatically&&Eligible(item));
    }

    bool Eligible(Scenario scenario,bool scheduled=true)
    {
        if(Night==7&&scenario.visit.id=="nakamura"||Night is 5 or 6&&Story.LateEncounterBusy||
            Night==6&&scenario.visit.id=="nakamura"&&!Story.NakamuraWindowClear||
            Night!=scenario.night||(!string.IsNullOrEmpty(scenario.workStep)&&Story.CurrentId!=scenario.workStep&&
                !(Night>=5&&scenario.workStep=="work"&&Story.WorkInteractionsAvailable))||
            scheduled&&Story.FinishedWorkCount<scenario.minimumCompletedJobs||
            DeskState.handled.Contains(scenario.visit.id)||elevator==null||!elevator.GetComponent<ElevatorController>().HasPower)return false;
        var player=InteractionScanner.Active;
        return !scheduled||string.IsNullOrEmpty(scenario.playerArea)||player!=null&&
            Array.Exists(areaZones,zone=>zone.signal==scenario.playerArea&&zone.Contains(player.transform));
    }

    bool SpawnVisible()
    {
        var at=desk.futureEntranceBuffer.position;
        if(CanSee(Camera.main,at))return true;
        return cctv!=null&&Array.Exists(cctv.channels,channel=>channel.Powered&&CanSee(channel.cameraSource,at));
    }

    public static bool CanSee(Camera camera,Vector3 at,Transform subject=null)
    {
        if(camera==null)return false;
        return Visible(at+Vector3.up*.85f)||Visible(at+Vector3.up*1.56f);
        bool Visible(Vector3 point)
        {
            var viewport=camera.WorldToViewportPoint(point);
            if(viewport.z<=0||viewport.x<=-.03f||viewport.x>=1.03f||viewport.y<=-.04f||viewport.y>=1.04f)return false;
            var ray=point-camera.transform.position;
            foreach(var hit in Physics.RaycastAll(camera.transform.position,ray.normalized,ray.magnitude,~0,QueryTriggerInteraction.Ignore))
                if(hit.collider.GetComponent<SceneEntrance>()==null&&
                    (subject==null||!hit.transform.IsChildOf(subject)))return false;
            return true;
        }
    }

    void RestoreActor()
    {
        active=FindScenario(Current.id);
        if(active==null||active.prefab==null){DeskState.encounter=null;return;}
        Actor=Instantiate(active.prefab,Current.position,Quaternion.Euler(0,Current.yaw,0),transform);
        Actor.gameObject.name=active.visit.name;
        Actor.gameObject.SetActive(true);
        if(IsFalseIto)Actor.arrivedSignal="";
        waitingForEntrance=false;
        entranceColliderIgnored=false;
        Actor.RouteFinished+=RouteFinished;
        var bones=Actor.GetComponentsInChildren<Transform>(true);
        head=Array.Find(bones,bone=>bone.name=="Head");
        shoulder=Array.Find(bones,bone=>bone.name=="UpperArm_R");
        elbow=Array.Find(bones,bone=>bone.name=="LowerArm_R");
        hand=Array.Find(bones,bone=>bone.name=="Hand_R");
        attentionTime=phaseTime=0;
        catchUpDialogue=null;
        liftJourneyActive=false;
        KnocksPlayed=0;
        if(Current.id=="nakamura")
        {
            var talk=new GameObject("Speak to Nakamura");
            talk.transform.SetParent(Actor.transform,false);
            talk.transform.localPosition=Vector3.up*1.25f;
            var hit=talk.AddComponent<BoxCollider>();
            hit.size=new Vector3(.64f,.83f,.58f);
            var target=talk.AddComponent<NightTwoInteraction>();
            target.Prompt="Speak to Nakamura";
            target.Available=CanCatchUp;
            target.Action=TalkInPerson;
        }
        switch(Current.phase)
        {
            case OfficeNpcPhase.ExitingHome:active.home.Open=true;break;
            case OfficeNpcPhase.Entering:Follow(entryRoute,Current.waypoint);break;
            case OfficeNpcPhase.ToElevator:Follow(elevatorRoute,Current.waypoint);break;
            case OfficeNpcPhase.Leaving:Follow(exitRoute,Current.waypoint);break;
            case OfficeNpcPhase.AtElevator:RestoreLiftTrip(false);break;
            case OfficeNpcPhase.ReturningToLift:RestoreLiftTrip(true);break;
            case OfficeNpcPhase.ToRoom:
                if(IsFalseIto)WalkToFalseItoLanding();
                else Follow(active.roomRoute,Current.waypoint);
                break;
            case OfficeNpcPhase.GoingInside:if(active.home!=null){active.home.Open=true;WalkInside();}break;
            case OfficeNpcPhase.ReturningToDesk:FollowToDesk(Current.waypoint);break;
            case OfficeNpcPhase.WaitingForPower:FollowToPowerWait();break;
        }
    }

    void Follow(Transform[] route,int waypoint=0)
    {
        waypoint=Mathf.Clamp(waypoint,0,route.Length-1);
        Actor.Follow(route,waypoint);
        Current.waypoint=waypoint;
    }

    void RouteFinished()
    {
        switch(Current.phase)
        {
            case OfficeNpcPhase.Entering:
                if(IsFalseIto)
                {
                    ChangePhase(OfficeNpcPhase.ToElevator);
                    Follow(elevatorRoute);
                }
                else ChangePhase(OfficeNpcPhase.Attention);
                break;
            case OfficeNpcPhase.ToElevator:
                ChangePhase(OfficeNpcPhase.AtElevator);
                StartLiftTrip(1,false);
                break;
            case OfficeNpcPhase.ToRoom:
                if(IsFalseIto)FinishFalseItoArrival();
                else ChangePhase(OfficeNpcPhase.AtRoom);
                break;
            case OfficeNpcPhase.GoingInside:active.home.Open=false;break;
            case OfficeNpcPhase.ExitingHome:
                active.home.Open=false;
                ChangePhase(OfficeNpcPhase.ReturningToLift);
                StartLiftTrip(Current.floor,true);
                break;
            case OfficeNpcPhase.ReturningToLift:
                if(!liftJourneyActive)StartLiftTrip(Current.floor,true);
                break;
            case OfficeNpcPhase.ReturningToDesk:
                ChangePhase(OfficeNpcPhase.AtDesk);
                if(NakamuraFarewell)
                    Story.Presentation.NotifyTransientPhone("Nakamura at reception","He’s waiting at the office window.",PhoneIcon.Symbol.Building);
                if(ItoFarewell||NakamuraFarewell)break;
                if(!desk.OfferSignOut(Current.id))Leave();
                break;
            case OfficeNpcPhase.Leaving:
                FinishVisit();
                break;
        }
    }

    void StartLiftTrip(int from,bool returning)
    {
        if(liftJourneyActive)return;
        int to=returning?1:active.destinationFloor;
        Story.Publish(StoryEventKind.Signal,"npc.elevator.request",active.visit.destination);
        if(from==to){FinishLiftTrip(to,returning);return;}
        bool escort=!returning&&active.visit.RequiresSignIn&&from==1&&!ItoFarewell&&!IsFalseIto;
        liftJourneyActive=elevator.Travel(Actor,from,to,escort,
            ()=>Story.Publish(StoryEventKind.Signal,"npc.elevator.boarded",Current.id),
            escort?()=>PlayRideDialogue():null,
            floor=>FinishLiftTrip(floor,returning),
            canContinue:()=>catchUpDialogue==null);
        if(!liftJourneyActive)
            Debug.LogError("Could not schedule the elevator trip for "+active.visit.name,this);
    }

    void PlayRideDialogue()
    {
        var entry=active.rideConversation;
        if(entry!=null)Story.PlayOfficeDialogue(entry,null,Actor.transform);
    }

    void RestoreLiftTrip(bool returning)
    {
        // A checkpoint restores the lift at a landing. Resume from that landing if saved aboard.
        var lift=elevator.GetComponent<ElevatorController>();
        int floor=Mathf.Max(1,Current.floor);
        var local=lift.cabin.InverseTransformPoint(Current.position);
        bool savedInShaft=Mathf.Abs(local.x)<.78f&&local.z>-.15f&&local.z<1.6f;
        if(savedInShaft)floor=lift.currentFloor;
        Actor.Restore(elevator.HallPoint(floor,.32f),0,false);
        Current.floor=floor;
        StartLiftTrip(floor,returning);
    }

    void FinishLiftTrip(int floor,bool returning)
    {
        liftJourneyActive=false;
        if(Current==null||Actor==null)return;
        Current.floor=floor;
        int intended=returning?1:active.destinationFloor;
        Story.Publish(StoryEventKind.Signal,"npc.elevator.exited",Current.id+"."+floor);
        if(floor!=intended)
        {
            StartLiftTrip(floor,returning);
            return;
        }
        if(returning){ChangePhase(OfficeNpcPhase.ReturningToDesk);FollowToDesk();}
        else
        {
            ChangePhase(OfficeNpcPhase.ToRoom);
            if(IsFalseIto)WalkToFalseItoLanding();
            else Follow(active.roomRoute);
        }
    }

    void WalkToFalseItoLanding()=>Actor.Follow(new[]{FalseItoLanding});

    void FinishFalseItoArrival()
    {
        FalseItoAtLanding=Actor;
        FalseItoAtLanding.RouteFinished-=RouteFinished;
        FalseItoAtLanding.transform.rotation=Quaternion.LookRotation(Vector3.forward);
        Actor=null;
        DeskState.encounter=null;
        Story.Emit(FalseItoArrival);
        Story.SaveCheckpoint();
    }

    void FollowToDesk(int start=0)
    {
        var route=new[]{elevatorRoute[2].position,elevatorRoute[1].position,
            elevatorRoute[0].position,desk.visitorWindowMark.position};
        Actor.Follow(route,start);
    }

    bool HandleOutageWait()
    {
        if(Story.state.night!=4||!active.visit.RequiresSignIn||elevator==null)return false;
        var lift=elevator.GetComponent<ElevatorController>();
        if(Current.phase==OfficeNpcPhase.WaitingForPower)
        {
            if(lift.HasPower&&!Actor.Walking)
            {
                ChangePhase(OfficeNpcPhase.ToElevator);
                Follow(elevatorRoute);
            }
            return true;
        }
        if(lift.HasPower||Current.floor!=1||
            Current.phase is not (OfficeNpcPhase.ToElevator or OfficeNpcPhase.AtElevator)||
            lift.HasPassenger(Actor.Body)||lift.IsCrossing(Actor.Body))return false;
        elevator.Cancel(Actor);
        liftJourneyActive=false;
        ChangePhase(OfficeNpcPhase.WaitingForPower);
        FollowToPowerWait();
        return true;
    }

    void FollowToPowerWait()
    {
        var route=new System.Collections.Generic.List<Vector3>();
        for(int i=elevatorRoute.Length-2;i>=0;i--)
            if(elevatorRoute[i].position.z<Actor.transform.position.z-.10f)route.Add(elevatorRoute[i].position);
        route.Add(desk.visitorWindowMark.position);
        Actor.Follow(route.ToArray());
    }

    void VisitRoom()
    {
        var player=InteractionScanner.Active;
        var toward=active.roomRoute[active.roomRoute.Length-1].forward;
        Actor.transform.rotation=Quaternion.RotateTowards(Actor.transform.rotation,Quaternion.LookRotation(toward),180*Time.deltaTime);
        if(active.home!=null)
        {
            active.home.Open=true;
            if(!active.home.IsOpen)return;
            ChangePhase(OfficeNpcPhase.GoingInside);
            WalkInside();
            return;
        }
        if(phaseTime<2.4f)return;
        if(player!=null&&Vector3.Distance(player.transform.position,Actor.transform.position)<2.8f&&Story.OrdinaryElevatorAvailable)
            Story.PlayLegacyDialogue("Ito","That's it. Thanks for coming up.",2.1f);
        Story.Publish(StoryEventKind.Signal,"npc.delivery.completed",Current.id);
        ChangePhase(OfficeNpcPhase.ReturningToLift);
        Actor.Follow(new[]{active.roomRoute[active.roomRoute.Length-2].position,active.roomRoute[0].position,
            elevator.HallPoint(Current.floor,.32f)});
    }

    void WalkInside()=>Actor.Follow(new[]{active.inside.position},tolerance:.09f);

    void FollowOutOfHome()
    {
        var route=active.roomRoute;
        var positions=new Vector3[route.Length+1];
        for(int i=0;i<route.Length;i++)positions[i]=route[route.Length-1-i].position;
        positions[^1]=elevator.HallPoint(Current.floor,.32f);
        Actor.Follow(positions,Current.waypoint);
    }

    void UpdateFarewell()
    {
        var entry=ItoFarewell?LateNpcDialogue.ItoFarewell:LateNpcDialogue.NakamuraFarewell;
        var player=InteractionScanner.Active;
        if(Story.Dialogue.Has(entry.id))
        {
            if(ItoFarewell&&head!=null&&phaseTime is >20f and <23f)
            {
                var toward=Vector3.ProjectOnPlane(elevatorRoute[0].position-head.position,Vector3.up);
                if(toward.sqrMagnitude>.01f)
                    head.rotation=Quaternion.RotateTowards(head.rotation,Quaternion.LookRotation(toward),80*Time.deltaTime);
            }
            return;
        }
        if(!Current.finalConversationFinished&&player!=null&&Story.OfficeEncounterAvailable&&
           !Story.LateEncounterBusy&&Vector3.Distance(player.transform.position,Actor.transform.position)<3.7f)
        {
            if(Story.PlayOfficeDialogue(entry,()=>{if(Current!=null)Current.finalConversationFinished=true;},Actor.transform))
                return;
        }
        if(!Current.finalConversationFinished&&Story.WorkInteractionsAvailable)return;
        if(NakamuraFarewell){Leave();return;}
        var row=DeskState.signedIn.Find(visit=>visit.id==Current.id);
        if(row?.left==true||!Story.WorkInteractionsAvailable){Leave();return;}
        if(DeskState.returningVisit!=Current.id&&!desk.OfferSignOut(Current.id))Leave();
    }

#if UNITY_EDITOR
    internal void PreviewFarewellAtDesk(string id)
    {
        var item=FindScenario(id);
        if(item==null||Current!=null)return;
        var mark=desk.visitorWindowMark;
        DeskState.encounter=new OfficeNpcProgress{id=id,phase=OfficeNpcPhase.AtDesk,position=mark.position,
            yaw=mark.eulerAngles.y};
        if(item.visit.RequiresSignIn)DeskState.signedIn.Add(new OfficeVisit{id=id,name=item.visit.name,
            kind=item.visit.kind,destination=item.visit.destination,purpose=item.visit.purpose,arrivalTime=Story.ClockText,answered=true});
        RestoreActor();
        var office=Story.Binding("spawn.office")?.transform;
        if(office!=null)NightTwoScene.PreviewAim(office.position,mark.position+Vector3.up*1.4f);
    }

    internal void PreviewNakamuraLeaving(Vector3 at)
    {
        if(FindScenario("nakamura")==null||Current!=null)return;
        DeskState.encounter=new OfficeNpcProgress{id="nakamura",phase=OfficeNpcPhase.Leaving,
            floor=6,position=at,yaw=180,conversationFinished=true,finalConversationFinished=true};
        RestoreActor();
    }
#endif

    void Leave()
    {
        int start=Array.FindIndex(exitRoute,mark=>mark.position.z<Actor.transform.position.z-.15f);
        start=start<0?exitRoute.Length-1:start;
        ChangePhase(OfficeNpcPhase.Leaving,start);
        Follow(exitRoute,start);
    }

    internal bool ReserveNakamuraForAttack(NarrativeActor resident)
    {
        if(!NakamuraFarewell||resident==null||resident!=Actor||interceptedNakamura!=null||
           elevator.GetComponent<ElevatorController>().IsInside(resident.transform)||
           Current.phase is not (OfficeNpcPhase.ExitingHome or OfficeNpcPhase.AtElevator or OfficeNpcPhase.ReturningToLift or
               OfficeNpcPhase.ReturningToDesk or OfficeNpcPhase.AtDesk or OfficeNpcPhase.Leaving))
            return false;
        interceptedNakamura=resident;
        resident.StopWalking();
        elevator.Cancel(resident);
        liftJourneyActive=false;
        resident.Body.enabled=false;
        return true;
    }

    internal void FinishNakamuraAttack(NarrativeActor resident)
    {
        if(resident!=interceptedNakamura||resident!=Actor||!NakamuraFarewell)return;
        interceptedNakamura=null;
        FinishVisit(nakamuraKilled:true);
    }

    void FinishVisit(bool nakamuraKilled=false)
    {
        if(ItoFarewell)Story.Emit("n5.ito.departed");
        if(NakamuraFarewell)
        {
            if(nakamuraKilled)
            {
                Story.AddRecord("Nakamura · Incident","The tall woman attacked Nakamura while he was leaving. He didn't get up.");
                Story.Emit("n6.nakamura.killed");
            }
            else Story.AddRecord("Room 601 · Vacant","Nakamura moved out and left through the lobby.");
            Story.Emit("n6.nakamura.departed");
        }
        if(active.visit.RequiresSignIn||desk.Waiting?.id==active.visit.id)desk.Depart(active.visit.id);
        if(!DeskState.handled.Contains(active.visit.id))DeskState.handled.Add(active.visit.id);
        if(active.home!=null)active.home.Open=false;
        DeskState.encounter=null;
        entrance.SetPassing(false);
        if(nakamuraKilled)
        {
            Actor.RouteFinished-=RouteFinished;
            Actor.enabled=false;
            nakamuraBody=Actor;
        }
        else Destroy(Actor.gameObject);
        Actor=null;
        Story.SaveCheckpoint();
    }

    void AttendWindow()
    {
        attentionTime+=Time.deltaTime;
        float first=.57f;
        int expected=active.visit.kind==OfficeVisitorKind.Resident&&active.knocks>0?3:active.knocks;
        if(KnocksPlayed<expected&&attentionTime>=first+KnocksPlayed*.22f)
        {
            NarrativeSfx.RouteIfSpatial(glassSound);
            glassSound.PlayOneShot(glassSound.clip);
            KnocksPlayed++;
        }
        if(attentionTime<first+Mathf.Max(1,expected)*.22f+.15f)return;
        if(desk.Arrive(active.visit,expected==0))ChangePhase(OfficeNpcPhase.Waiting);
    }

    bool Talk(OfficeVisit visit)
    {
        var progress=Current;
        return progress?.phase==OfficeNpcPhase.Waiting&&visit.id==progress.id&&
            Story.PlayOfficeDialogue(ActiveConversation,()=>
            {
                progress.conversationFinished=true;
                desk.FinishAnswer(visit);
            });
    }

    bool CanCatchUp()
    {
        var progress=Current;
        return progress?.id=="nakamura"&&!progress.conversationFinished&&catchUpDialogue==null&&
            Story.OfficeEncounterAvailable&&!Story.Dialogue.Has(ActiveConversation.id)&&
            (progress.phase is OfficeNpcPhase.ToElevator or OfficeNpcPhase.ToRoom or OfficeNpcPhase.AtRoom||
                progress.phase==OfficeNpcPhase.AtElevator&&!Actor.Walking&&!elevator.GetComponent<ElevatorController>().Moving);
    }

    void TalkInPerson()
    {
        var progress=Current;
        var entry=ActiveConversation;
        if(!Story.PlayOfficeDialogue(entry,()=>
        {
            progress.conversationFinished=true;
            Story.SaveCheckpoint();
        },Actor.transform))return;
        catchUpDialogue=entry;
        Actor.StopWalking();
    }

    bool UpdateCatchUpConversation()
    {
        if(catchUpDialogue==null)return false;
        if(Story.Dialogue.Has(catchUpDialogue.id))
        {
            var player=InteractionScanner.Active;
            if(player!=null)
            {
                var toward=Vector3.ProjectOnPlane(player.transform.position-Actor.transform.position,Vector3.up);
                if(toward.sqrMagnitude>.01f)
                    Actor.transform.rotation=Quaternion.RotateTowards(Actor.transform.rotation,
                        Quaternion.LookRotation(toward),220*Time.deltaTime);
            }
            return true;
        }
        catchUpDialogue=null;
        if(Current.phase==OfficeNpcPhase.ToElevator)Follow(elevatorRoute,Actor.Waypoint);
        else if(Current.phase==OfficeNpcPhase.ToRoom)Follow(active.roomRoute,Actor.Waypoint);
        return false;
    }

    void ChangePhase(OfficeNpcPhase phase,int waypoint=0)
    {
        Current.phase=phase;
        Current.waypoint=waypoint;
        phaseTime=0;
        CaptureProgress(false);
        Story.SaveCheckpoint();
    }

    void CaptureProgress(bool captureWaypoint=true)
    {
        Current.position=Actor.transform.position;
        Current.yaw=Actor.transform.eulerAngles.y;
        if(captureWaypoint)Current.waypoint=Actor.Waypoint;
    }

    void LateUpdate()
    {
        if(GameShell.Paused)return;
        if(Actor==null||Current==null)return;
        if(catchUpDialogue!=null)return;
        if(Current.phase==OfficeNpcPhase.AtElevator)
        {
            if(!Actor.Walking)
            {
                var source=InteractionScanner.Active;
                var lift=elevator.GetComponent<ElevatorController>();
                bool aboard=lift.HasPassenger(Actor.Body);
                var gaze=aboard?-lift.cabin.forward:lift.cabin.forward;
                if(aboard&&source!=null&&active.rideConversation!=null&&Story.Dialogue.CurrentId==active.rideConversation.id&&lift.IsInside(source.transform))
                {
                    var toward=Vector3.ProjectOnPlane(source.transform.position-Actor.transform.position,Vector3.up);
                    float yaw=Mathf.Clamp(Vector3.SignedAngle(gaze,toward,Vector3.up),-36f,36f);
                    gaze=Quaternion.AngleAxis(yaw,Vector3.up)*gaze;
                }
                Actor.transform.rotation=Quaternion.RotateTowards(Actor.transform.rotation,Quaternion.LookRotation(gaze),100*Time.deltaTime);
            }
            return;
        }
        if(Current.phase==OfficeNpcPhase.GoingInside&&!Actor.Walking&&active.home.IsShut&&
            !CanSee(Camera.main,Actor.transform.position,Actor.transform)&&
            (cctv==null||!Array.Exists(cctv.channels,c=>c.Powered&&CanSee(c.cameraSource,Actor.transform.position,Actor.transform))))
        {
            Story.Publish(StoryEventKind.Signal,"npc.resident.home",Current.id);
            FinishVisit();
            return;
        }
        if(Current.phase==OfficeNpcPhase.AtRoom&&active.visit.RequiresSignIn&&shoulder!=null&&elbow!=null&&hand!=null)
        {
            var mark=active.roomRoute[active.roomRoute.Length-1];
            float reach=Mathf.Clamp01((phaseTime-.2f)*4)*Mathf.Clamp01((1.38f-phaseTime)*4);
            Reach(mark.position+mark.forward*.67f+Vector3.up*1.22f+mark.right*.23f,reach*.85f);
            return;
        }
        if(Current.phase!=OfficeNpcPhase.Attention&&Current.phase!=OfficeNpcPhase.Waiting)return;
        var player=InteractionScanner.Active;
        if(head!=null&&player!=null&&Story.IsInArea("office.zone"))
        {
            var look=Vector3.ProjectOnPlane(player.eyes.transform.position-head.position,Vector3.up);
            float yaw=Mathf.Clamp(Vector3.SignedAngle(Actor.transform.forward,look,Vector3.up),-27f,27f);
            if(Story.Dialogue.CurrentId==active.conversation.id)
                yaw+=Mathf.Sin(Time.time*2.4f)*2.5f;
            head.rotation=Quaternion.AngleAxis(yaw*.75f,Vector3.up)*head.rotation;
        }
        if(Current.phase!=OfficeNpcPhase.Attention||shoulder==null||elbow==null||hand==null)return;
        float blend=Mathf.Clamp01((attentionTime-.16f)*5)*Mathf.Clamp01((1.04f-attentionTime)*5);
        var point=active.knocks>0?knockPoint.position:desk.bell.transform.position+Vector3.up*.045f;
        if(active.knocks>0)point.x+=Mathf.Abs(Mathf.Sin((attentionTime-.57f)*14.28f))*.048f;
        Reach(point,blend*.92f);
    }

    void Reach(Vector3 target,float strength)
    {
        var a=shoulder.position;
        var reach=target-a;
        float upper=Vector3.Distance(a,elbow.position), lower=Vector3.Distance(elbow.position,hand.position);
        if(reach.sqrMagnitude<.001f||upper<.001f||lower<.001f)return;
        var direction=reach.normalized;
        float d=Mathf.Clamp(reach.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.002f);
        float x=(upper*upper-lower*lower+d*d)/(2*d);
        var pole=Vector3.ProjectOnPlane(Vector3.down+Actor.transform.right*.28f,direction).normalized;
        var bend=a+direction*x+pole*Mathf.Sqrt(Mathf.Max(0,upper*upper-x*x));
        var turn=Quaternion.FromToRotation(elbow.position-a,bend-a);
        shoulder.rotation=Quaternion.Slerp(Quaternion.identity,turn,strength)*shoulder.rotation;
        turn=Quaternion.FromToRotation(hand.position-elbow.position,target-elbow.position);
        elbow.rotation=Quaternion.Slerp(Quaternion.identity,turn,strength)*elbow.rotation;
    }
}
