using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class NightTwoScene : MonoBehaviour
{
    StoryDirector story;
    InteractionScanner scan;
    ElevatorController lift;
    ElevatorPassengerService passengers;
    DeskNpcEncounter lobbyDesk;
    NpcEntranceDoor yuriEntrance;
    NarrativeActor sato, yuri;
    bool alley, yuriTravelling, yuriReachedDoor, yuriTalking, timeQuestion,timeQuestionPhoneOpen;
    bool feetMoving,satoAnswering,yuriAnswering;
    Vector3 lastPosition, stepsDirection, stepsStart;
    float movementTime, officeTime, quietUntil, stepsRetry, yuriRetry;
    float lastBeatTime;
    string lastBeat;
    Transform note, charm, deliveredNote;
    NarrativeActor paperHolder;
    Transform yuriUpperArm,yuriForearm,yuriWrist;
    float paperReach;
    bool mountingPaper;
    bool unknownTimeActive;
    float timeQuestionEnds;
    string timeQuestionRetry;
    Vector3 satoLatch;
    Transform charmUpperArm,charmForearm,charmWrist;
    float charmReach;
    RoomAccessLock door201, door503;
    Vector3 WorkPosition => scan.transform.position;
    Transform Eyes => scan.eyes.transform;
    bool Free => !scan.phoneOpen && !scan.documentOpen && !scan.menuOpen &&
        !scan.cutscenePlaying && !story.Presentation.Busy && story.Dialogue.CurrentId==null;
    public bool ScarePlaying => movie!=null;

    internal static NightTwoScene Install(StoryDirector director, Scene scene)
    {
        var root=new GameObject(director.state.night==1?"Night I · Alley events":"Night II · Scene events");
        SceneManager.MoveGameObjectToScene(root,scene);
        var runtime=root.AddComponent<NightTwoScene>();
        runtime.story=director;
        runtime.alley=scene.name=="Alley";
        runtime.quietUntil=Time.time+4;
        if(runtime.alley)runtime.BuildAlley();
        else runtime.BuildApartment();
        return runtime;
    }

    void Update()
    {
        if(!story.Running||story.Opening||GameShell.Paused||story.FatalSequenceActive)return;
        scan=InteractionScanner.Active;
        if(scan==null||scan.eyes==null)return;
        if(lastBeat!=story.CurrentId){lastBeat=story.CurrentId;lastBeatTime=Time.time;}
        float dt=Time.deltaTime;
        Vector3 p=WorkPosition, displacement=p-lastPosition, delta=Vector3.ProjectOnPlane(displacement,Vector3.up);
        lastPosition=p;
        feetMoving=delta.sqrMagnitude<.8f&&delta.magnitude>dt*.32f;
        movementTime=feetMoving?movementTime+dt:0;
        if(alley){UpdateCatPhotograph();if(story.CurrentId=="arrival")UpdateAlley();return;}
        RefreshApartmentState();
        if(story.Working)
        {
            UpdateTimePassenger();
            UpdateYuri();
            UpdateLaundry(p);
            UpdatePatrol(p);
            UpdateDisappearingMessage(p);
            if(story.FinishedWorkCount>=2&&CanScare&&!Has("n2.fourknocks.done")&&story.IsInArea("office.zone")&&
                story.state.officeDesk is { waiting:null, encounter:null } desk&&
                string.IsNullOrEmpty(desk.returningVisit)&&string.IsNullOrEmpty(desk.queuedEncounter))StartScare(FourKnocks());
        }
        if(story.CurrentId is "closeout" or "report" or "leave")UpdateCloseout(dt);
    }

    void UpdateTimePassenger()
    {
        if(lift==null||Has("n2.time.done"))return;
        bool inside=lift.IsInside(scan.transform);
        if(!unknownTimeActive)
        {
            if(!inside||!lift.Moving||lift.EmergencyHold||!Has("n2.rotation.ended")||story.FinishedWorkCount==0||
                passengers?.HasTrips==true||!CanScare||!Free)return;
            timeQuestionRetry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before the elevator passenger asked for the time");
            unknownTimeActive=true;
            timeQuestionEnds=Time.time+4.4f;
            story.PlayLegacyDialogue("Passenger","Excuse me. Do you know what time it is?",3.4f);
        }
        else if(inside&&scan.phoneOpen)
        {
            unknownTimeActive=false;
            story.LethalViolation("E01",timeQuestionRetry);
        }
        else if(!inside||Time.time>=timeQuestionEnds)
        {
            unknownTimeActive=false;
            Mark("n2.time.done");
        }
    }

    T[] Objects<T>() where T : Component =>
        FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(item=>item.gameObject.scene==gameObject.scene).ToArray();

    bool Has(string id)=>story.Has(id);
    void Mark(string id)=>story.Emit(id);
    bool Near(Vector3 start,float radius)=>Vector3.Distance(start,WorkPosition)<radius;
    bool Seen(Vector3 position,float radius=5)
    {
        Vector3 direction=position-Eyes.position;
        if(direction.sqrMagnitude>radius*radius||Vector3.Angle(Eyes.forward,direction)>52)return false;
        return !Physics.Raycast(Eyes.position,direction.normalized,Mathf.Max(0,direction.magnitude-.12f),~0,QueryTriggerInteraction.Ignore);
    }
    bool CanScare => Free&&Time.time>=quietUntil&&!ScarePlaying&&!story.RuleEncounterActive&&!yuriTalking;
    bool Done(string task)=>NarrativeWork.Finished(story.state,task);
    void Face(NarrativeActor actor,Vector3 at)
    {
        Vector3 forward=Vector3.ProjectOnPlane(at-actor.transform.position,Vector3.up);
        if(forward.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.LookRotation(forward);
    }

    void BuildApartment()
    {
        lift=Objects<ElevatorController>().FirstOrDefault();
        passengers=lift?.GetComponent<ElevatorPassengerService>();
        lobbyDesk=Objects<DeskNpcEncounter>().FirstOrDefault();
        var locks=Objects<RoomAccessLock>();
        door201=locks.FirstOrDefault(item=>item.roomNumber=="201");
        door503=locks.FirstOrDefault(item=>item.roomNumber=="503");
        if(door201!=null)BuildSato();
        if(door503!=null)BuildYuri();
        BuildLaundry();
        BuildPatrolEffects();
    }

    void BuildSato()
    {
        sato=CreateResident("Mrs. Sato","Sato",new Vector3(-1.34f,2.91f,1.69f),1.55f);
        if(sato!=null)
        {
            Face(sato,new Vector3(0,2.91f,2.1f));
            foreach(var joint in sato.model.GetComponentsInChildren<Transform>())
            {
                if(joint.name=="UpperArm_R")charmUpperArm=joint;
                else if(joint.name=="LowerArm_R")charmForearm=joint;
                else if(joint.name=="Hand_R")charmWrist=joint;
            }
            Target(sato.transform,"Speak to Mrs. Sato",new Vector3(0,1.15f,0),new Vector3(.48f,.85f,.44f),
                ()=>story.Working&&!satoAnswering&&(!Has("n2.sato.met")||CanOfferNote),SpeakToSato,true);
            sato.gameObject.SetActive(false);
        }
        door201.BindKnock(Target(transform,"Knock on Room 201",new Vector3(-1.776f,3.98f,2.26f),new Vector3(.16f,.43f,.45f),
            ()=>story.Working&&!satoAnswering&&!ScarePlaying&&(!Has("n2.sato.met")||CanOfferNote),SpeakToSato));
        var gateLock=door201.GateLockRenderer();
        satoLatch=gateLock!=null?gateLock.bounds.center:door201.transform.position+new Vector3(.155f,1.04f,.42f);
        var latchFocus=satoLatch+Vector3.right*.06f;
        var latchReach=new Vector3(.16f,.28f,.26f);
        var inspectLatch=Target(transform,"Inspect the latch",latchFocus,latchReach,
            ()=>CanWorkOnSatoLatch&&!Has("n2.latch.inspect"),()=>Mark("n2.latch.inspect"));
        var repairLatch=Target(transform,"Tighten the strike plate",latchFocus,latchReach,
            ()=>CanWorkOnSatoLatch&&Has("n2.latch.inspect")&&!Done("n2.latch"),RepairLatch);
        if(gateLock!=null)
        {
            inspectLatch.transform.SetParent(gateLock.transform,true);
            repairLatch.transform.SetParent(gateLock.transform,true);
            restore.Add(()=>
            {
                if(inspectLatch!=null)Destroy(inspectLatch.gameObject);
                if(repairLatch!=null)Destroy(repairLatch.gameObject);
            });
        }
        charm=ProtectivePaper.BesideRoom201Note(transform);
        var salt=NightMaterial("Coarse salt",new Color(.89f,.88f,.83f),.77f);
        ProtectiveSalt.Room201(transform,salt);
        Target(transform,"Check the paper charm",charm.position+Vector3.right*.075f,new Vector3(.13f,.24f,.16f),
            ()=>story.Working&&!Has("n2.charm.checked")&&!satoAnswering&&!ScarePlaying&&!story.RuleEncounterActive,CheckCharm);
        Target(transform,"Check the salt line",new Vector3(-1.60f,3.005f,2.26f),new Vector3(.42f,.21f,.65f),
            ()=>story.Working&&!Has("n2.salt.checked"),()=>Mark("n2.salt.checked"));
        Target(transform,"Remove the paper charm",charm.position+Vector3.right*.075f,new Vector3(.13f,.24f,.16f),
            ()=>story.Working&&Has("n2.charm.checked")&&!satoAnswering&&!story.RuleEncounterActive,()=>{
                var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before disturbing the protection at Room 201");
                story.LethalViolation("G05",retry);
            });
        Target(transform,"Brush away the salt",new Vector3(-1.60f,3.005f,2.26f),new Vector3(.42f,.21f,.65f),
            ()=>story.Working&&Has("n2.salt.checked")&&!satoAnswering&&!story.RuleEncounterActive,()=>{
                var retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before disturbing the protection at Room 201");
                story.LethalViolation("G05",retry);
            });
        note=ProtectivePaper.Mount(transform,Vector3.zero);
        note.name="Mrs. Sato's ofuda";
        note.gameObject.SetActive(false);
        Target(note,"Take Mrs. Sato's note",Vector3.zero,new Vector3(.24f,.26f,.24f),
            ()=>story.Working&&paperHolder==sato&&Has("n2.sato.note.offered")&&!Has("n2.note.taken"),()=>
            {
                OfficeInteractionAudio.Play(note,"Office Paper Shuffle",.45f,maxDistance:5);
                Mark("n2.note.taken");
                HideHandheldPaper();
            },true);
    }

    void SpeakToSato()
    {
        if(sato==null||satoAnswering||ScarePlaying)return;
        StartCoroutine(AnswerSato());
    }

    System.Collections.IEnumerator AnswerSato()
    {
        satoAnswering=true;
        bool first=!Has("n2.sato.met");
        yield return ResidentDoorway.Answer(door201,sato.transform,()=>SatoConversation(first));
        satoAnswering=false;
    }

    System.Collections.IEnumerator SatoConversation(bool first)
    {
        Face(sato,WorkPosition);
        if(first)yield return ResidentDoorway.Talk(story,"n2.sato.first",sato.transform,finished:()=>
        {
            Mark("n2.sato.met");
            Mark("n2.sato.first.finished");
        });
        if(!CanOfferNote)yield break;
        if(!Has("n2.sato.note.offered"))yield return ResidentDoorway.Talk(story,"n2.sato.note",sato.transform,
            ()=>Mark("n2.note.conversation"),()=>Mark("n2.sato.note.offered"));
        if(!Has("n2.sato.note.offered"))yield break;
        HoldPaper(sato);
        while(!Has("n2.note.taken")&&Near(sato.transform.position,3.4f))yield return null;
        HideHandheldPaper();
    }

    bool CanOfferNote=>note!=null&&Has("n2.sato.met")&&Has("n2.yuri.met")&&!Has("n2.note.taken");
    bool CanWorkOnSatoLatch=>story.Working&&!satoAnswering&&Has("n2.sato.met");

    void RepairLatch()
    {
        if(!BuildingKeys.IsCollected("Screwdriver"))
        {
            story.Presentation.Notify("I need the screwdriver from the utility room.");
            return;
        }
        OfficeInteractionAudio.Play(this,"Gate Screw Tightening",.5f,satoLatch,allowOverlap:true,maxDistance:5);
        Mark("n2.latch.fixed");
    }

    void CheckCharm()
    {
        Mark("n2.charm.checked");
        if(sato!=null)StartScare(ResidentDoorway.Answer(door201,sato.transform,LooseCharm));
    }

    System.Collections.IEnumerator LooseCharm()
    {
        if(sato==null)yield break;
        sato.gameObject.SetActive(true);
        Face(sato,WorkPosition);
        story.PlayConversation("n2.sato.paper",sato.transform);
        yield return new WaitForSeconds(2.2f);
        Quaternion straight=charm.rotation;
        charm.rotation=straight*Quaternion.AngleAxis(-21,Vector3.right);
        yield return new WaitForSeconds(3.15f);
        while(story.Dialogue.Has("n2.sato.paper"))yield return null;
        var appearance=sato.GetComponentInChildren<SatoAppearance>();
        if(appearance!=null)appearance.LookingAtPlayer=false;
        sato.Follow(new[]{new Vector3(-1.43f,2.91f,2.36f)});
        for(float t=0;sato.Walking&&t<1.3f;t+=Time.deltaTime)yield return null;
        sato.StopWalking();
        Face(sato,charm.position);
        for(float t=0;t<.38f;t+=Time.deltaTime)
        {
            charmReach=Mathf.SmoothStep(0,1,t/.38f);
            yield return null;
        }
        Cue(NightSound.Rustle,charm.position,.65f);
        charm.rotation=straight;
        for(float t=0;t<.42f;t+=Time.deltaTime)
        {
            charmReach=Mathf.SmoothStep(1,0,t/.42f);
            yield return null;
        }
        charmReach=0;
        Face(sato,WorkPosition);
        if(appearance!=null)appearance.LookingAtPlayer=true;
        if(Near(sato.transform.position,4f))yield return ResidentDoorway.Talk(story,"n2.sato.loose",sato.transform);
    }

    void LateUpdate()
    {
        if(charmReach>0&&charm!=null&&charmWrist!=null)
            ReachForPaper(charmUpperArm,charmForearm,charmWrist,
                Vector3.Lerp(charmWrist.position,charm.position+Vector3.right*.055f,charmReach));
        if(paperHolder==null||note==null||!note.gameObject.activeSelf)return;
        bool offering=paperHolder==sato;
        var wrist=offering?charmWrist:yuriWrist;
        var forearm=offering?charmForearm:yuriForearm;
        var upperArm=offering?charmUpperArm:yuriUpperArm;
        if(wrist==null||forearm==null)return;
        var facing=paperHolder.transform.forward;
        var grip=paperHolder.transform.position+Vector3.up*(offering?1.12f:1.14f)+
            facing*(offering?.39f:.29f)+paperHolder.transform.right*.16f;
        if(mountingPaper)grip=deliveredNote.position+Vector3.right*.045f+Vector3.up*.035f;
        paperReach=Mathf.MoveTowards(paperReach,1,Time.deltaTime*4);
        ReachForPaper(upperArm,forearm,wrist,Vector3.Lerp(wrist.position,grip,Mathf.SmoothStep(0,1,paperReach)));
        var handDirection=(wrist.position-forearm.position).normalized;
        note.position=wrist.position+handDirection*.055f+Vector3.up*.025f;
        var front=mountingPaper?Vector3.right:facing;
        note.rotation=Quaternion.LookRotation(Vector3.Cross(front,Vector3.up),Vector3.up);
    }

    static void ReachForPaper(Transform upperArm,Transform forearm,Transform hand,Vector3 destination)
    {
        if(upperArm==null||forearm==null||hand==null)return;
        Vector3 shoulder=upperArm.position,elbow=forearm.position,wrist=hand.position;
        Vector3 ray=destination-shoulder;
        Vector3 direction=ray.normalized;
        float upper=Vector3.Distance(shoulder,elbow), lower=Vector3.Distance(elbow,wrist);
        if(upper<.025f||lower<.025f||direction.sqrMagnitude<.01f)return;
        float length=Mathf.Clamp(ray.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
        float reach=(upper*upper-lower*lower+length*length)/(2*length);
        Vector3 bend=Vector3.ProjectOnPlane(elbow-shoulder,direction).normalized;
        Vector3 desiredElbow=shoulder+direction*reach+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-reach*reach));
        upperArm.rotation=Quaternion.FromToRotation(elbow-shoulder,desiredElbow-shoulder)*upperArm.rotation;
        forearm.rotation=Quaternion.FromToRotation(hand.position-forearm.position,
            shoulder+direction*length-forearm.position)*forearm.rotation;
    }

    void HoldPaper(NarrativeActor resident)
    {
        if(note==null)return;
        paperHolder=resident;
        paperReach=0;
        var hand=resident==sato?charmWrist:yuriWrist;
        note.SetParent(hand!=null?hand:resident.transform,true);
        note.position=hand!=null?hand.position:resident.transform.position+Vector3.up;
        note.gameObject.SetActive(true);
    }

    void HideHandheldPaper()
    {
        if(note!=null)
        {
            note.gameObject.SetActive(false);
            note.SetParent(transform,true);
        }
        paperHolder=null;
    }

    void BuildYuri()
    {
        yuri=CreateResident("Yuri","Yuri",new Vector3(-1.32f,11.61f,5.1f),1.61f);
        if(yuri==null)return;
        AttachStudentBag(yuri.model);
        var joints=yuri.model.GetComponentsInChildren<Transform>();
        yuriUpperArm=joints.FirstOrDefault(joint=>joint.name=="UpperArm_R");
        yuriForearm=joints.FirstOrDefault(joint=>joint.name=="LowerArm_R");
        yuriWrist=joints.FirstOrDefault(joint=>joint.name=="Hand_R");
        deliveredNote=ProtectivePaper.BesideRoom503Door(transform,door503.transform.position);
        deliveredNote.name="Mrs. Sato's ofuda · Room 503";
        deliveredNote.gameObject.SetActive(Has("n2.note.delivered"));
        yuri.gameObject.SetActive(false);
        Target(yuri.transform,"Speak to Yuri",new Vector3(0,1.18f,0),new Vector3(.46f,.81f,.43f),
            ()=>story.Working&&!yuriTalking&&!yuriAnswering&&(!yuriTravelling||lift.IsInside(yuri.transform))&&
                (!Has("n2.yuri.met")||Has("n2.note.taken")&&!Has("n2.note.delivered")),
            TalkToYuri,true);
        door503.BindKnock(Target(transform,"Knock on Room 503",new Vector3(-1.77f,12.67f,5.48f),new Vector3(.16f,.43f,.54f),
            ()=>story.Working&&!yuriTalking&&!yuriAnswering&&!yuriTravelling&&(!Has("n2.yuri.met")||Has("n2.note.taken")&&!Has("n2.note.delivered")),
            TalkAt503));
    }

    void TalkAt503()
    {
        if(yuri==null||yuriTravelling||yuriAnswering)return;
        StartCoroutine(AnswerYuri());
    }

    System.Collections.IEnumerator AnswerYuri()
    {
        yuriAnswering=true;
        yield return ResidentDoorway.Answer(door503,yuri.transform,YuriDoorConversation);
        yuriAnswering=false;
    }

    System.Collections.IEnumerator YuriDoorConversation()
    {
        yuriReachedDoor=true;
        if(Has("n2.note.taken")&&!Has("n2.note.delivered"))
        {
            yield return DeliverPaper();
            yield break;
        }
        TalkToYuri();
        while(yuriTalking)yield return null;
    }

    System.Collections.IEnumerator DeliverPaper()
    {
        Face(yuri,WorkPosition);
        bool finished=false;
        if(!story.PlayConversation("n2.yuri.note",yuri.transform,()=>finished=true))yield break;
        HoldPaper(yuri);
        while(story.Dialogue.Has("n2.yuri.note"))yield return null;
        if(finished)
        {
            var atWall=deliveredNote.position+Vector3.right*.49f;
            atWall.y=yuri.transform.position.y;
            yuri.Follow(new[]{atWall});
            for(float t=0;yuri.Walking&&t<2.4f;t+=Time.deltaTime)yield return null;
            yuri.StopWalking();
            Face(yuri,deliveredNote.position);
            mountingPaper=true;
            paperReach=0;
            yield return new WaitForSeconds(.4f);
            OfficeInteractionAudio.Play(deliveredNote,"Office Paper Shuffle",.45f,maxDistance:5);
            deliveredNote.gameObject.SetActive(true);
            Mark("n2.note.delivered");
            mountingPaper=false;
        }
        HideHandheldPaper();
    }

    void TalkToYuri()
    {
        if(yuri==null||yuriTalking)return;
#if UNITY_EDITOR
        if(developmentYuriStage==2&&yuriTravelling)
        {
            developmentYuriStage=0;
            StartYuriTime();
            return;
        }
#endif
        if(Has("n2.yuri.met"))return;
        Face(yuri,WorkPosition);
        yuriTalking=true;
        if(!story.PlayConversation("n2.yuri.lift",yuri.transform,StartYuriNoise))yuriTalking=false;
    }

    void StartYuriNoise()
    {
        if(yuri==null||!Near(yuri.transform.position,3.4f)){yuriTalking=false;return;}
        if(!story.PlayConversation("n2.yuri.noise",yuri.transform,StartYuriTime))yuriTalking=false;
    }

    void StartYuriTime()
    {
        yuriTalking=false;
        if(yuri==null||!Near(yuri.transform.position,3.4f))return;
        Mark("n2.yuri.met");
        story.SetMaintenance("N2-502","Open");
        story.AddRecord("Noise near Room 502","Yuri from 503 hears voices from the direction of 502 late at night. The occupancy list shows 502 is vacant.");
        if(!yuriTravelling||lift==null||!lift.IsInside(scan.transform))return;
        timeQuestionPhoneOpen=scan.phoneOpen;
        timeQuestion=story.PlayConversation("n2.yuri.time",yuri.transform,()=>timeQuestion=false);
    }

    void UpdateYuri()
    {
        if(timeQuestion&&scan.phoneOpen&&!timeQuestionPhoneOpen&&story.Dialogue.CurrentId=="n2.yuri.time"&&
            story.Dialogue.HasChoices&&yuri!=null&&Near(yuri.transform.position,3.4f))
        {
            timeQuestion=false;
            story.Dialogue.ResolvePhysicalResponse("phone");
            story.PlayOfficeDialogue(new DialogueEntry{id="n2.yuri.clock.live",priority=20,
                lines=new[]{new DialogueLine{speaker="Aki",text="It's "+story.ClockText+"."},
                    new DialogueLine{speaker="Yuri",text="Thanks."}}},null,yuri.transform);
        }
        if(timeQuestion)timeQuestionPhoneOpen=scan.phoneOpen;
        if(yuriTalking&&!story.Dialogue.Has("n2.yuri.lift")&&!story.Dialogue.Has("n2.yuri.noise"))yuriTalking=false;
        if(timeQuestion&&!story.Dialogue.Has("n2.yuri.time"))timeQuestion=false;
        if(yuri==null||passengers==null||Has("n2.yuri.met")||yuriReachedDoor||yuriAnswering||
            yuriTravelling||Time.time<yuriRetry||!Free||!story.OrdinaryElevatorAvailable||
            story.RuleEncounterActive||ScarePlaying||lift.Landing(1)==null||Time.time-lastBeatTime<4)return;
        var waiter=passengers.HallPoint(1,-.63f,1.62f);
#if UNITY_EDITOR
        if(developmentEvent=="N2-06"&&developmentYuriStage>0)
        {
            yuri.transform.position=waiter;
            yuri.gameObject.SetActive(true);
            BoardYuri();
            return;
        }
#endif
        if(WorkPosition.y is < -.25f or > .45f||Mathf.Abs(WorkPosition.x)>1.8f||
            lobbyDesk==null||lobbyDesk.entrance==null||lobbyDesk.entryRoute is not {Length:>=3}||
            lobbyDesk.elevatorRoute is not {Length:>=3})return;
        var outside=lobbyDesk.desk?.futureEntranceBuffer;
        if(outside==null||DeskNpcEncounter.CanSee(scan.eyes,outside.position))return;
        yuriTravelling=true;
        StartCoroutine(YuriFromEntrance(outside.position,waiter));
    }

    IEnumerator YuriFromEntrance(Vector3 outside,Vector3 waiter)
    {
        var entry=lobbyDesk.entryRoute;
        var hallway=lobbyDesk.elevatorRoute;
        yuri.transform.position=outside;
        yuri.gameObject.SetActive(true);
        Face(yuri,entry[0].position);
        yuri.Follow(new[]{entry[0].position});
        while(yuri.Walking)yield return null;

        yuriEntrance=lobbyDesk.entrance;
        yuriEntrance.SetArrivingResident(yuri);
        while(!yuriEntrance.IsOpen)yield return null;
        var travelSurface=yuriEntrance.playerTravelCollider;
        if(travelSurface!=null)Physics.IgnoreCollision(yuri.Body,travelSurface,true);
        yuri.Follow(new[]{entry[1].position,entry[2].position});
        while(yuri.Walking)yield return null;
        if(travelSurface!=null)Physics.IgnoreCollision(yuri.Body,travelSurface,false);
        yuriEntrance.SetArrivingResident(null);
        yuriEntrance=null;

        yuri.Follow(new[]{hallway[0].position,hallway[1].position,hallway[2].position,waiter});
        while(yuri.Walking)yield return null;
        BoardYuri();
    }

    void BoardYuri()
    {
        Face(yuri,lift.cabin.position);
        yuriTravelling=passengers.Travel(yuri,1,5,false,
            ()=>{if(lift.IsInside(scan.transform))TalkToYuri();},
            ()=>{if(!yuriTalking&&!Has("n2.yuri.met"))TalkToYuri();},
            YuriArrived,()=>!lift.IsInside(scan.transform)||(!yuriTalking&&!timeQuestion));
        yuriRetry=Time.time+3;
    }

    void YuriArrived(int floor)
    {
        yuriTravelling=false;
        if(floor!=5){yuri.gameObject.SetActive(false);yuriRetry=Time.time+3;return;}
        yuriReachedDoor=true;
        StartCoroutine(YuriReturnHome());
    }

    System.Collections.IEnumerator YuriReturnHome()
    {
        yuriAnswering=true;
        yield return ResidentDoorway.ReturnHome(door503,yuri,
            new[]{passengers.HallPoint(5),new Vector3(-.92f,11.61f,5.12f)});
        yuriAnswering=false;
    }

    void RefreshApartmentState()
    {
        if(deliveredNote!=null)deliveredNote.gameObject.SetActive(Has("n2.note.delivered"));
        UpdateAnimation(sato);
        UpdateAnimation(yuri);
    }

    void UpdateCloseout(float dt)
    {
        if(!story.IsInArea("office.zone")||scan.menuOpen||scan.cutscenePlaying||story.RuleEncounterActive)return;
        if(story.CurrentId=="closeout"&&story.BorrowedKeys().Length==0)Mark("n2.closeout.ready");

        if(Has("n2.po.done")||scan.documentOpen||story.Presentation.Busy)return;
        officeTime+=dt;
        if(ScarePlaying||Time.time<quietUntil||story.Dialogue.CurrentId!=null)return;
        if(!Has("n2.window.done")&&officeTime>3.7f)StartScare(WindowHit());
        else if(Has("n2.window.done")&&officeTime>11.5f)StartScare(DistantCall());
    }

    void OnDisable()
    {
        if(yuriEntrance!=null)yuriEntrance.SetArrivingResident(null);
        if(yuri!=null&&passengers!=null)passengers.Cancel(yuri);
        RestoreSceneProps();
    }
}
