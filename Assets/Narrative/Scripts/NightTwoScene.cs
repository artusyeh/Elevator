using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class NightTwoScene : MonoBehaviour
{
    StoryDirector story;
    InteractionScanner scan;
    ElevatorController lift;
    ElevatorPassengerService passengers;
    NarrativeActor sato, yuri;
    bool alley, yuriTravelling, yuriReachedDoor, yuriTalking, timeQuestion;
    bool feetMoving;
    Vector3 lastPosition, stepsDirection, stepsStart;
    float movementTime, officeTime, quietUntil, stepsRetry, yuriRetry;
    float lastBeatTime;
    string lastBeat;
    Transform note, charm, deliveredNote, latchPlate;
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
        Vector3 p=WorkPosition, delta=Vector3.ProjectOnPlane(p-lastPosition,Vector3.up);
        lastPosition=p;
        feetMoving=delta.sqrMagnitude<.8f&&delta.magnitude>dt*.32f;
        movementTime=feetMoving?movementTime+dt:0;
        if(alley){UpdateCatPhotograph();if(story.CurrentId=="arrival")UpdateAlley();return;}
        RefreshApartmentState();
        if(story.Working)
        {
            UpdateYuri(p);
            UpdateLaundry(p);
            UpdatePatrol(p);
            UpdateDisappearingMessage(p);
        }
        if(story.CurrentId=="closeout")UpdateCloseout(dt);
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
                ()=>story.Working&&!Has("n2.sato.note.offered"),SpeakToSato,true);
            sato.gameObject.SetActive(false);
        }
        Target(transform,"Knock on Room 201",new Vector3(-1.776f,3.98f,2.26f),new Vector3(.16f,.43f,.45f),
            ()=>story.Working&&!Has("n2.sato.met"),SpeakToSato);
        Target(transform,"Inspect the latch",new Vector3(-1.785f,3.81f,2.56f),new Vector3(.19f,.23f,.20f),
            ()=>story.Working&&Has("n2.sato.met")&&!Has("n2.latch.inspect"),()=>Mark("n2.latch.inspect"));
        Target(transform,"Tighten the strike plate",new Vector3(-1.785f,3.81f,2.56f),new Vector3(.19f,.23f,.20f),
            ()=>story.Working&&Has("n2.latch.inspect")&&!Done("n2.latch"),RepairLatch);
        var paper=NightMaterial("Charm paper",new Color(.62f,.55f,.39f),.84f);
        var ink=NightMaterial("Faded ink",new Color(.19f,.063f,.035f),.85f);
        charm=Piece("Paper charm · 201",transform,new Vector3(-1.802f,4.35f,2.75f),new Vector3(.016f,.17f,.072f),paper);
        Piece("Crease",charm,new Vector3(-1.79f,4.32f,2.75f),new Vector3(.004f,.05f,.018f),ink);
        var salt=NightMaterial("Coarse salt",new Color(.76f,.72f,.61f),.90f);
        PlaceRoom201Salt((at,size)=>Piece("Salt grains",transform,at,size,salt));
        latchPlate=Piece("Loose strike plate",transform,new Vector3(-1.827f,3.81f,2.56f),new Vector3(.019f,.12f,.052f),
            NightMaterial("Oxidized latch plate",new Color(.20f,.16f,.10f),.61f,.57f));
        Target(transform,"Check the paper charm",new Vector3(-1.75f,4.35f,2.75f),new Vector3(.16f,.25f,.15f),
            ()=>story.Working&&Done("n2.latch")&&!Has("n2.charm.checked")&&!ScarePlaying&&!story.RuleEncounterActive,CheckCharm);
        Target(transform,"Check the salt line",new Vector3(-1.68f,2.96f,2.26f),new Vector3(.24f,.13f,.55f),
            ()=>story.Working&&Done("n2.latch")&&!Has("n2.salt.checked"),()=>Mark("n2.salt.checked"));
        note=Piece("Mrs. Sato's folded note",transform,new Vector3(-1.70f,3.84f,2.14f),new Vector3(.035f,.098f,.124f),paper);
        deliveredNote=Piece("Folded note · Room 503",transform,new Vector3(-1.76f,12.51f,5.44f),new Vector3(.02f,.10f,.079f),paper);
        deliveredNote.rotation=Quaternion.Euler(7,0,12);
        Target(note,"Take Mrs. Sato's note",Vector3.zero,Vector3.one*1.2f,
            ()=>story.Working&&Has("n2.sato.note.offered")&&!Has("n2.note.taken"),()=>Mark("n2.note.taken"),true);
    }

    internal static void PlaceRoom201Salt(Action<Vector3,Vector3> placeGrain)
    {
        var grain=new System.Random(201);
        for(int i=0;i<45;i++)
        {
            float z=1.976f+i*.013f;
            float x=-1.697f+((float)grain.NextDouble()-.5f)*.042f;
            float size=.006f+(float)grain.NextDouble()*.014f;
            placeGrain(new Vector3(x,2.904f,z),new Vector3(size,.006f,size*1.9f));
        }
    }

    void SpeakToSato()
    {
        if(sato==null)return;
        sato.gameObject.SetActive(true);
        Face(sato,WorkPosition);
        if(!Has("n2.sato.met"))
        {
            if(story.PlayConversation("n2.sato.first",sato.transform,()=>Mark("n2.sato.first.finished")))
                Mark("n2.sato.met");
        }
        else if(Done("n2.protection")&&Has("n2.yuri.met")&&!Has("n2.sato.note.offered"))
        {
            if(story.PlayConversation("n2.sato.note",sato.transform,()=>Mark("n2.sato.note.offered")))
                Mark("n2.note.conversation");
        }
    }

    void RepairLatch()
    {
        if(!BuildingKeys.IsCollected("Screwdriver"))
        {
            story.Presentation.Notify("I need the screwdriver from the utility room.");
            return;
        }
        Cue(NightSound.Latch,new Vector3(-1.88f,3.81f,2.56f),.65f);
        Mark("n2.latch.fixed");
    }

    void CheckCharm()
    {
        Mark("n2.charm.checked");
        StartScare(LooseCharm());
    }

    System.Collections.IEnumerator LooseCharm()
    {
        if(sato==null)yield break;
        sato.gameObject.SetActive(true);
        Face(sato,WorkPosition);
        story.PlayConversation("n2.sato.paper",sato.transform);
        yield return new WaitForSeconds(2.2f);
        Quaternion straight=charm.rotation;
        charm.rotation=straight*Quaternion.Euler(-18,0,-12);
        yield return new WaitForSeconds(3.15f);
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
        if(Near(sato.transform.position,4f))story.PlayConversation("n2.sato.loose",sato.transform);
    }

    void LateUpdate()
    {
        if(charmReach<=0||charmUpperArm==null||charmForearm==null||charmWrist==null||charm==null)return;
        Vector3 shoulder=charmUpperArm.position,elbow=charmForearm.position,wrist=charmWrist.position;
        Vector3 destination=Vector3.Lerp(wrist,charm.position+Vector3.right*.055f,charmReach);
        Vector3 ray=destination-shoulder;
        Vector3 direction=ray.normalized;
        float upper=Vector3.Distance(shoulder,elbow), lower=Vector3.Distance(elbow,wrist);
        float length=Mathf.Clamp(ray.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
        float reach=(upper*upper-lower*lower+length*length)/(2*length);
        Vector3 bend=Vector3.ProjectOnPlane(elbow-shoulder,direction).normalized;
        Vector3 desiredElbow=shoulder+direction*reach+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-reach*reach));
        charmUpperArm.rotation=Quaternion.FromToRotation(elbow-shoulder,desiredElbow-shoulder)*charmUpperArm.rotation;
        charmForearm.rotation=Quaternion.FromToRotation(charmWrist.position-charmForearm.position,
            shoulder+direction*length-charmForearm.position)*charmForearm.rotation;
    }

    void BuildYuri()
    {
        yuri=CreateResident("Yuri","Yuri",new Vector3(-1.32f,11.61f,5.1f),1.61f);
        if(yuri==null)return;
        AttachStudentBag(yuri.model);
        yuri.gameObject.SetActive(false);
        Target(yuri.transform,"Speak to Yuri",new Vector3(0,1.18f,0),new Vector3(.46f,.81f,.43f),
            ()=>story.Working&&!yuriTalking&&(!Has("n2.yuri.met")||Has("n2.note.taken")&&!Has("n2.note.delivered")),
            TalkToYuri,true);
        Target(transform,"Knock on Room 503",new Vector3(-1.77f,12.67f,5.48f),new Vector3(.16f,.43f,.54f),
            ()=>story.Working&&!yuriTalking&&(!Has("n2.yuri.met")||Has("n2.note.taken")&&!Has("n2.note.delivered")),
            TalkAt503);
    }

    void TalkAt503()
    {
        if(yuri==null||yuriTravelling)return;
        yuri.transform.position=new Vector3(-1.32f,11.61f,5.18f);
        yuri.gameObject.SetActive(true);
        yuriReachedDoor=true;
        Face(yuri,WorkPosition);
        TalkToYuri();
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
        if(Has("n2.note.taken")&&!Has("n2.note.delivered")&&yuriReachedDoor)
        {
            if(story.PlayConversation("n2.yuri.note",yuri.transform))Mark("n2.note.delivered");
            return;
        }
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
        timeQuestion=story.PlayConversation("n2.yuri.time",yuri.transform,()=>timeQuestion=false);
    }

    void UpdateYuri(Vector3 p)
    {
        if(timeQuestion&&scan.phoneOpen&&story.Dialogue.CurrentId=="n2.yuri.time"&&
            story.Dialogue.HasChoices&&yuri!=null&&Near(yuri.transform.position,3.4f))
        {
            timeQuestion=false;
            story.Dialogue.ResolvePhysicalResponse("phone");
            story.PlayOfficeDialogue(new DialogueEntry{id="n2.yuri.clock.live",priority=20,
                lines=new[]{new DialogueLine{speaker="Aki",text="It's "+story.ClockText+"."},
                    new DialogueLine{speaker="Yuri",text="Thanks."}}},null,yuri.transform);
        }
        if(yuriTalking&&!story.Dialogue.Has("n2.yuri.lift")&&!story.Dialogue.Has("n2.yuri.noise"))yuriTalking=false;
        if(timeQuestion&&!story.Dialogue.Has("n2.yuri.time"))timeQuestion=false;
        if(yuri==null||passengers==null||Has("n2.yuri.met")&&!yuriTravelling||yuriReachedDoor||
            yuriTravelling||Time.time<yuriRetry||!Free||!story.OrdinaryElevatorAvailable||
            story.RuleEncounterActive||ScarePlaying||lift.Moving||lift.currentFloor==5||
            lift.Landing(lift.currentFloor)==null||Time.time-lastBeatTime<4)return;
        int floor=lift.currentFloor;
        if(!lift.DoorsReady(floor)||!Near(passengers.HallPoint(floor),4.0f)&&!lift.IsInside(scan.transform))return;
        Vector3 waiter=passengers.HallPoint(floor,-.63f,1.62f);
        yuri.transform.position=waiter;
        yuri.gameObject.SetActive(true);
        Face(yuri,lift.cabin.position);
        yuriTravelling=passengers.Travel(yuri,floor,5,false,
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
        Vector3 hall=passengers.HallPoint(5,0,1.34f);
        yuri.Follow(new[]{hall,new Vector3(-.92f,11.61f,5.12f),new Vector3(-1.32f,11.61f,5.12f)});
    }

    void RefreshApartmentState()
    {
        if(note!=null)note.gameObject.SetActive(Has("n2.sato.note.offered")&&!Has("n2.note.taken"));
        if(deliveredNote!=null)deliveredNote.gameObject.SetActive(Has("n2.note.delivered"));
        if(latchPlate!=null)latchPlate.rotation=Quaternion.Euler(Done("n2.latch")?0:12,0,0);
        if(sato!=null&&sato.gameObject.activeSelf&&!Near(sato.transform.position,5.3f)&&!ScarePlaying)
            sato.gameObject.SetActive(false);
        if(sato!=null&&story.Working&&Has("n2.sato.met")&&Near(sato.transform.position,3.5f)&&!Has("n2.note.taken"))
            sato.gameObject.SetActive(true);
        UpdateAnimation(sato);
        UpdateAnimation(yuri);
    }

    void UpdateCloseout(float dt)
    {
        if(!story.IsInArea("office.zone")||!Free||story.RuleEncounterActive)return;
        officeTime+=dt;
        bool receptionOccupied=FindFirstObjectByType<DeskNpcEncounter>()?.Current!=null;
        if(!Has("n2.window.done")&&officeTime>3.7f&&CanScare&&!receptionOccupied){StartScare(WindowHit());return;}
        if(Has("n2.window.done")&&!Has("n2.po.done")&&officeTime>11.5f&&CanScare)
        {StartScare(DistantCall());return;}
        if(!Has("n2.po.done")||ScarePlaying)return;
        bool keys=Objects<KeyPickup>().Any(key=>key.allowReturn&&BuildingKeys.IsCollected(key.keyId));
        bool visitors=story.state.officeDesk.signedIn.Any(visit=>visit.RequiresSignIn&&!visit.left);
        if(!keys&&!visitors)Mark("n2.closeout.ready");
    }

    void OnDisable()
    {
        if(yuri!=null&&passengers!=null)passengers.Cancel(yuri);
        RestoreSceneProps();
    }
}
