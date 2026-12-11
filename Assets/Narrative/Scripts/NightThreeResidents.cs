using System.Collections;
using System.Linq;
using UnityEngine;

internal sealed partial class NightThreeScene
{
    static readonly Vector3 flat404=new Vector3(1.80f,8.74f,5.05f);
    static readonly Vector3 infantSource=new Vector3(2.75f,9.32f,5.05f);
    static readonly Vector3 regularDoor=new Vector3(-1.94f,5.80f,5.05f);
    static readonly Vector3 mailboxes=new Vector3(1.50f,.04f,3.2f);
    NarrativeActor sato,yuri,passenger;
    RoomAccessLock satoEntrance,yuriEntrance,noiseEntrance;
    Transform vacantDoorway;
    bool satoAnswering,yuriAnswering,noiseAnswering;
    bool yuriTrip,passengerTrip,yuriNearDoor,passengerAboard,passengerFastTalk;
    float infantReadyAt,liftEntryReadyAt,passengerEndedAt,passengerBoardedAt;
    bool vacantVoiceActive;
    string vacantVoiceRetry;
    AudioSource cry,breath;
    bool previousMoving;
    float lastLiftArrival=float.NegativeInfinity;
    Transform[] mailboxDoors=System.Array.Empty<Transform>();
    Transform regularLeaf,regularHandle;
    readonly System.Collections.Generic.List<AudioLowPassFilter> cabinFilters=new();

    void BindResidents()
    {
        sato=Resident("Mrs. Sato","Sato",new Vector3(-1.37f,2.94f,1.70f),1.55f);
        yuri=Resident("Yuri","Yuri",new Vector3(-1.39f,11.64f,5.20f),1.61f);
        var doors=SceneObjects<RoomAccessLock>();
        satoEntrance=doors.FirstOrDefault(door=>door.roomNumber=="201");
        yuriEntrance=doors.FirstOrDefault(door=>door.roomNumber=="503");
        noiseEntrance=doors.FirstOrDefault(door=>door.roomNumber=="404");
        var vacantLock=doors.FirstOrDefault(door=>door.roomNumber=="502");
        vacantDoorway=vacantLock!=null?vacantLock.transform:SceneObjects<Transform>()
            .FirstOrDefault(item=>item.name=="502 Doorway - Vacant");
        if(sato!=null)sato.gameObject.SetActive(false);
        if(yuri!=null)yuri.gameObject.SetActive(false);
        var satoKnock=AddTarget("Knock on Room 201",new Vector3(-1.77f,3.95f,2.23f),new Vector3(.25f,1.4f,.73f),
            ()=>AtWork&&!satoAnswering&&!Has("n3.sato.done"),TalkSato);
        var yuriKnock=AddTarget("Speak to Yuri",new Vector3(-1.76f,12.68f,5.33f),new Vector3(.24f,.61f,.65f),
            ()=>AtWork&&!yuriAnswering&&!Has("n3.yuri.done")&&!yuriTrip,TalkAt503);
        var first404=AddTarget("Knock on Room 404",flat404+new Vector3(-.07f,.95f,.04f),new Vector3(.22f,.7f,.60f),
            ()=>AtWork&&!noiseAnswering&&!Has("n3.404.first"),Check404);
        var followUp404=AddTarget("Follow up with Room 404",flat404+new Vector3(-.07f,.95f,.04f),new Vector3(.22f,.7f,.60f),
            ()=>AtWork&&!noiseAnswering&&Has("horror.complete.n3.infant")&&!Has("n3.404.done"),Close404);
        satoEntrance?.BindKnock(satoKnock);
        yuriEntrance?.BindKnock(yuriKnock);
        noiseEntrance?.BindKnock(first404,followUp404);
        if(vacantDoorway!=null)
        {
            var at=vacantDoorway.position;
            var reply=AddTarget("Answer the voice behind 502",at-Vector3.right*Mathf.Sign(at.x)*.20f+Vector3.up*1.18f,
                new Vector3(.25f,.8f,.63f),()=>vacantVoiceActive,AnswerVacantRoom);
            var check=AddTarget("Check the latch at Room 502",reply.transform.position,new Vector3(.25f,.8f,.63f),
                ()=>AtWork&&!vacantVoiceActive&&Has("n3.register.seen")&&!Has("n3.records.reported")&&
                    !Has("n3.records.bypassed"),()=>{
                        EmitEarly502Inspection();
                    });
            vacantLock?.BindKnock(reply,check);
        }
        noiseEntrance?.SetKnockFeedback(()=>
            Has("n3.404.first")&&!Has("horror.complete.n3.infant")?
                "Check farther along the fourth-floor corridor, then come back to 404.":null);
        var salt=RoomMaterial(new Color(.89f,.88f,.83f));
        ProtectiveSalt.Room201(transform,salt);
        var ofuda201=ProtectivePaper.BesideRoom201Note(transform);
        AddTarget("Check the salt line",new Vector3(-1.60f,3.005f,2.26f),new Vector3(.42f,.21f,.65f),
            ()=>AtWork&&!Has("n3.protection.201.salt"),()=>Mark("n3.protection.201.salt"));
        foreach(int room in new[]{201,503})
        {
            bool ground=room==201;
            if(!ground&&yuriEntrance==null)continue;
            var paper=ground?ofuda201:ProtectivePaper.BesideRoom503Door(transform,yuriEntrance.transform.position);
            bool missing=!ground&&!Has("n3.protection."+room);
            if(missing)paper.gameObject.SetActive(false);
            AddTarget((missing?"Replace missing charm · ":"Check protective materials · ")+room,
                paper.position+Vector3.right*.06f,new Vector3(.22f,.48f,.32f),
                ()=>AtWork&&!Has("n3.protection."+room),()=>CheckProtection(room,paper));
        }
    }

    void CheckProtection(int room,Transform paper)
    {
        bool replaced=!paper.gameObject.activeSelf;
        paper.gameObject.SetActive(true);
        Mark("n3.protection."+room);
        story.Presentation.Notify(replaced?"I put a fresh charm by the door.":"The paper charm is still in place.");
    }

    NarrativeActor Resident(string name,string resource,Vector3 position,float height)
    {
        var model=resource=="Passenger"?media?.passenger:NightTwoScene.ResidentAsset(resource);
        if(model==null)return null;
        var root=new GameObject(name);
        root.transform.SetParent(transform,false);root.transform.position=position;
        var art=Instantiate(model,root.transform,false);art.name=name+" model";
        foreach(var c in art.GetComponentsInChildren<Collider>())c.enabled=false;
        bool isSato=resource=="Sato";
        if(isSato){height=SatoAppearance.Height;SatoAppearance.Fit(art,root.transform);}
        var bounds=BoundsOf(art);
        if(!isSato)art.transform.localScale*=height/Mathf.Max(.05f,bounds.size.y);
        bounds=BoundsOf(art);
        art.transform.position+=new Vector3(position.x-bounds.center.x,position.y-bounds.min.y,position.z-bounds.center.z);
        var capsule=root.AddComponent<CharacterController>();
        capsule.radius=isSato?.205f:.17f;capsule.height=height;capsule.center=Vector3.up*height*.5f;
        capsule.stepOffset=.22f;capsule.skinWidth=.025f;
        var actor=root.AddComponent<NarrativeActor>();
        actor.model=art;actor.arrivedSignal="";actor.speed=isSato?.84f:1.02f;actor.turnSpeed=210;
        return actor;
    }

    static void Act(NarrativeActor actor)
    {
        if(actor==null||!actor.gameObject.activeInHierarchy)return;
        var player=actor.model.GetComponentInChildren<Animation>();
        if(player==null)return;
        var desired=actor.Walking?"Walk":"Idle";
        foreach(AnimationState clip in player)
            if(clip.name.EndsWith(desired,System.StringComparison.OrdinalIgnoreCase))
            {
                if(!player.IsPlaying(clip.name))player.CrossFade(clip.name,.16f);
                return;
            }
    }

    void UpdateResidentMotion()
    {
        Act(sato);Act(yuri);Act(passenger);
    }

    void TalkSato()
    {
        if(sato==null||satoAnswering)return;
        EventId="N3-16";Stage="Warning outside Room 201";
        StartCoroutine(AnswerSato());
    }

    IEnumerator AnswerSato()
    {
        satoAnswering=true;
        yield return ResidentDoorway.Answer(satoEntrance,sato.transform,SatoDoorConversation);
        satoAnswering=false;
    }

    IEnumerator SatoDoorConversation()
    {
        Face(sato.transform,Position);
        yield return ResidentDoorway.Talk(story,Has("n3.alley.witnessed")?"n3.sato.saw":"n3.sato.missed",
            sato.transform,finished:()=>Mark("n3.sato.done"));
    }

    void TalkAt503()
    {
        if(yuri==null||yuriTrip||yuriAnswering||story.Dialogue.Has("n3.yuri"))return;
        StartCoroutine(AnswerYuri());
    }

    IEnumerator AnswerYuri()
    {
        yuriAnswering=true;
        yield return ResidentDoorway.Answer(yuriEntrance,yuri.transform,YuriDoorConversation);
        yuriAnswering=false;
    }

    IEnumerator YuriDoorConversation()
    {
        yuriNearDoor=true;
        TalkYuri();
        while(story.Dialogue.Has("n3.yuri"))yield return null;
    }

    void TalkYuri()
    {
        if(Has("n3.yuri.done")||yuri==null||story.Dialogue.Has("n3.yuri"))return;
        EventId="N3-05";Stage="Yuri's conversation";
        Face(yuri.transform,Position);
        story.PlayConversation("n3.yuri",yuri.transform,()=>{
            Mark("n3.yuri.done");
            story.SetMaintenance("N3-502","Reported");
            story.AddRecord("Yuri's report about 502","Yuri heard a voice she recognized from the vacant flat. She asked that the door be left alone.");
        });
    }

    void Check404()
    {
        if(noiseAnswering)return;
        StartCoroutine(AnswerNoiseComplaint("n3.404.first",()=>
        {
            Mark("n3.404.first");
            infantReadyAt=Time.time+1.0f;
            story.Presentation.Notify("Check farther along the fourth-floor corridor, then come back to 404.");
        }));
    }
    void Close404()
    {
        if(noiseAnswering)return;
        StartCoroutine(AnswerNoiseComplaint("n3.404.followup",()=>
        {
            Mark("n3.404.done");
            story.SetMaintenance("N3-404","Inspected");
            story.AddRecord("Fourth-floor noise complaint","Spoke with the residents of 404 twice. Their television had been off since dinner. No infant was present.");
        }));
    }

    IEnumerator AnswerNoiseComplaint(string id,System.Action finished)
    {
        noiseAnswering=true;
        var door=noiseEntrance?.entrance;
        bool wasOpen=door!=null&&door.open,wasLocked=door!=null&&door.locked;
        float angle=door!=null?door.openingAngle:0;
        try
        {
            if(door!=null&&!wasOpen)
            {
                door.openingAngle=Mathf.Sign(angle)*24;
                door.SetLocked(false);
                door.open=true;
                yield return new WaitForSeconds(.34f);
            }
            yield return ResidentDoorway.Talk(story,id,noiseEntrance!=null?noiseEntrance.transform:null,finished:finished);
        }
        finally
        {
            if(door!=null&&!wasOpen)
            {
                door.open=false;
                door.SetLocked(wasLocked);
                door.openingAngle=angle;
            }
            noiseAnswering=false;
        }
    }

    void BindPatrol()
    {
        var parts=SceneObjects<Transform>();
        var door=parts.Where(t=>t.name=="Apartment Door").OrderBy(t=>Vector3.Distance(t.position,regularDoor)).FirstOrDefault();
        if(door!=null&&Vector3.Distance(door.position,regularDoor)<.15f)
        {
            var children=door.GetComponentsInChildren<Transform>(true);
            regularLeaf=children.FirstOrDefault(t=>t.name=="Door Leaf");
            regularHandle=children.FirstOrDefault(t=>t.name.Contains("Lever")||t.name=="Door Handle");
        }
        mailboxDoors=parts.Where(t=>t.name=="Mailbox 302"||t.name=="Mailbox 401"||t.name=="Mailbox 403")
            .Select(r=>r.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.Contains("Door")||t.name.Contains("Front"))??r).ToArray();
    }

    void UpdatePatrol()
    {
        int floor=Floor;
        if(!Ready||noiseAnswering)return;
        if(floor==5&&vacantDoorway!=null&&Has("n3.yuri.done")&&!Has("n3.502.voice.done")&&Near(vacantDoorway.position,2.9f))
        {
            StartEvent("N3-502-VOICE",VacantRoomVoice());
            return;
        }
        bool on404Corridor=Mathf.Abs(Position.y-flat404.y)<.43f&&Mathf.Abs(Position.x)<1.58f&&
            Position.z is >1.65f and <9.75f&&Mathf.Abs(Position.z-flat404.z)>.68f;
        if(on404Corridor&&Has("n3.404.first")&&!Has("horror.complete.n3.infant")&&Time.time>=infantReadyAt&&
            StartRule("n3.infant"))
        {
            StartEvent("N3-06",InfantCry());return;
        }
        if(walking&&regularLeaf!=null&&floor==3&&Near(AtFloor(regularDoor,3),2.05f)&&!Has("n3.door.done"))
        {
            StartEvent("N3-07",DoorImpact());return;
        }
        if(floor==1&&walking&&Near(mailboxes,2.3f)&&story.FinishedWorkCount>=2&&!Has("n3.mail.done"))
            StartEvent("N3-10",MailboxImpact());
    }

    IEnumerator VacantRoomVoice()
    {
        vacantVoiceRetry=story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),"Before the voice behind the vacant door");
        Stage="A voice behind Room 502";
        var door=vacantDoorway.position;
        var at=door+Vector3.up*1.25f+Vector3.right*Mathf.Sign(door.x)*.17f;
        Sound("Breath behind the vacant door",at,media?.breathing,.47f,5);
        story.Presentation.Say("Behind Room 502","Aki? Wait. It's me.",3.2f);
        vacantVoiceActive=true;
        for(float time=0;time<17f&&Near(door,4.2f)&&!story.FatalSequenceActive;time+=Time.deltaTime)
        {
            if(Mathf.Sign(door.x)*(Position.x-door.x)>.36f&&Mathf.Abs(Position.z-door.z)<.61f)
            {AnswerVacantRoom();break;}
            yield return null;
        }
        vacantVoiceActive=false;
        if(!story.FatalSequenceActive)Mark("n3.502.voice.done");
    }

    void AnswerVacantRoom()
    {
        if(!vacantVoiceActive)return;
        vacantVoiceActive=false;
        story.LethalViolation("G01",vacantVoiceRetry);
    }

    void EmitEarly502Inspection()
    {
        Mark("n3.records.bypassed");
        story.ModerateViolation("O03");
    }

    IEnumerator InfantCry()
    {
        Stage="Crying in corridor";
        cry=Sound("Crying beyond residential door",infantSource,media?.infant,.10f,11,true);
        if(cry!=null)
        {
            var filter=cry.gameObject.AddComponent<AudioLowPassFilter>();filter.cutoffFrequency=2200;
        }
        story.PlayDialogue("n3.infant");
        var door=noiseEntrance?.entrance;
        var gate=noiseEntrance?.gate;
        bool accessLocked=noiseEntrance!=null&&noiseEntrance.locked;
        bool wasLocked=door!=null&&door.locked,gateLocked=gate!=null&&gate.locked;
        if(noiseEntrance!=null)noiseEntrance.locked=false;
        if(door!=null)door.locked=false;
        if(gate!=null)gate.locked=false;
        for(float t=0;t<32&&story.ActiveRuleId=="n3.infant"&&!story.FatalSequenceActive;t+=Time.deltaTime)
        {
            float distance=Vector3.Distance(Position,AtFloor(infantSource,4));
            if(cry!=null)cry.volume=NarrativeSfx.Level(Mathf.Lerp(.10f,.46f,Mathf.Clamp01(t/5.5f)));
            if(Floor==4&&Position.x>2.18f&&Mathf.Abs(Position.z-flat404.z)<.83f)
                story.Publish(StoryEventKind.Interaction,"n3.infant.approach");
            if(t>1.7f&&(Floor!=4||distance>4.65f||Near(flat404,1.48f)))break;
            yield return null;
        }
        if(door!=null&&wasLocked)door.SetLocked(true);
        if(gate!=null&&gateLocked){gate.open=false;gate.locked=true;}
        if(noiseEntrance!=null)noiseEntrance.locked=accessLocked;
        if(cry!=null)
        {
            float initial=cry.volume;
            for(float t=0;t<.62f;t+=Time.deltaTime){cry.volume=initial*(1-t/.62f);yield return null;}
        }
        StopSource(ref cry);
        Mark("n3.infant.end");
    }

    static void StopSource(ref AudioSource source)
    {
        if(source!=null){source.Stop();Destroy(source.gameObject);}
        source=null;
    }

    IEnumerator DoorImpact()
    {
        Mark("n3.door.done");
        Stage="Handle rattles";
        Quaternion h=regularHandle!=null?regularHandle.localRotation:Quaternion.identity;
        Vector3 d=regularLeaf.localPosition;
        for(float t=0;t<.72f;t+=Time.deltaTime)
        {
            if(regularHandle!=null)regularHandle.localRotation=h*Quaternion.Euler(Mathf.Sin(t*38)*27,0,0);
            regularLeaf.localPosition=d+Vector3.forward*Mathf.Sin(t*34)*.0035f;
            if(t<.025f)Sound("Handle rattle",regularDoor+Vector3.up*.99f,media?.knock,.60f,9);
            yield return null;
        }
        Stage="Door impact";
        Sound("Impact behind door",regularDoor+new Vector3(-.28f,1.16f,0),media?.impact,.91f,13);
        for(float t=0;t<.4f;t+=Time.deltaTime)
        {
            regularLeaf.localPosition=d+Vector3.forward*Mathf.Sin(t*86)*.025f*Mathf.Exp(-t*9);
            yield return null;
        }
        regularLeaf.localPosition=d;
        if(regularHandle!=null)regularHandle.localRotation=h;
        story.PlayDialogue("n3.door");
    }

    IEnumerator MailboxImpact()
    {
        Mark("n3.mail.done");
        Stage="Mailbox doors";
        var paper=RoomMaterial(new Color(.60f,.56f,.47f));
        var empty=RoomMaterial(new Color(.055f,.042f,.029f));
        foreach(var flap in mailboxDoors)
        {
            Vector3 p=flap.position;
            Vector3 zEdge=p+Vector3.forward*.13f;
            Prop("Dark interior of open mailbox",p+Vector3.right*.028f,new Vector3(.012f,.15f,.24f),empty);
            var letter=Prop("Dropped letter",p-Vector3.right*.08f,new Vector3(.16f,.006f,.105f),paper);
            Sound("Mailbox latch",p,media?.knock,.76f,10);
            story.CloseScare(CloseRangeScares.Shot.Hand,p-Vector3.right*.12f,impactAlreadyPlaying:true);
            for(float t=0;t<.36f;t+=Time.deltaTime)
            {
                flap.RotateAround(zEdge,Vector3.up,Time.deltaTime*210);
                letter.position=p+new Vector3(-.22f-t*.62f,-p.y*t*t/.1296f,t*.42f);
                letter.rotation=Quaternion.Euler(t*240,17,t*317);
                yield return null;
            }
            letter.position=new Vector3(letter.position.x,.017f,letter.position.z);
            letter.rotation=Quaternion.Euler(0,flap.position.z*53,0);
        }
        yield return new WaitForSeconds(.4f);
    }

    void UpdateLiftEvents()
    {
        if(lift==null||transport==null)return;
        if(story.ActiveRuleId=="n3.banging")
        {
            // Retry restores the already-arrived cabin, so there is no new arrival callback.
            if(!RunningSequence)StartEvent("N3-09",BangingLift());
            return;
        }
        if(lift.Moving)lastLiftArrival=float.NegativeInfinity;
        else if(previousMoving)lastLiftArrival=Time.time;
        previousMoving=lift.Moving;
        UpdatePassenger();
        if(!Ready||!ClearNpc||yuriTrip||passengerTrip)return;
        if(lift.IsInside(scan.transform)&&!lift.Moving&&lift.currentFloor!=5&&lift.DoorsReady(lift.currentFloor))
        {
            if(!Has("n3.yuri.done")&&!yuriNearDoor&&!yuriAnswering&&yuri!=null&&!Has("n3.preview.passenger"))
            {
                QueueYuri(lift.currentFloor);return;
            }
            if((story.FinishedWorkCount>=2||Has("n3.preview.passenger"))&&!Has("n3.time.finished")&&
                !Has("n3.preview.banging")&&Time.time>liftEntryReadyAt)
                QueuePassenger(lift.currentFloor);
        }
        else if(Time.time-lastLiftArrival<3&&!lift.IsInside(scan.transform)&&Near(transport.HallPoint(lift.currentFloor),3)&&
            Time.time>passengerEndedAt+15&&(story.FinishedWorkCount>=3||Has("n3.preview.banging"))&&
            !Has("horror.complete.n3.banging")&&StartRule("n3.banging"))
        {
            lastLiftArrival=float.NegativeInfinity;
            StartEvent("N3-09",BangingLift());
        }
    }

    void QueueYuri(int floor)
    {
        if(yuri==null||floor==5||yuriTrip)return;
        yuri.transform.position=transport.HallPoint(floor,-.60f,1.66f);
        yuri.gameObject.SetActive(true);Face(yuri.transform,lift.cabin.position);
        yuriTrip=transport.Travel(yuri,floor,5,false,()=>{if(lift.IsInside(scan.transform))TalkYuri();},null,
            YuriArrived,
            ()=>!lift.IsInside(scan.transform)||!story.Dialogue.Has("n3.yuri"));
    }

    void YuriArrived(int floor)
    {
        yuriTrip=false;
        if(floor!=5){yuri.gameObject.SetActive(false);return;}
        yuriNearDoor=true;
        StartCoroutine(YuriReturnHome());
    }

    IEnumerator YuriReturnHome()
    {
        yuriAnswering=true;
        yield return ResidentDoorway.ReturnHome(yuriEntrance,yuri,
            new[]{transport.HallPoint(5),new Vector3(-.91f,11.64f,5.24f)});
        yuriAnswering=false;
    }

    void QueuePassenger(int floor)
    {
        if(passengerTrip||floor==5)return;
        if(passenger!=null)Destroy(passenger.gameObject);
        passenger=Resident("Unknown passenger","Passenger",transport.HallPoint(floor,-.60f,1.64f),1.75f);
        if(passenger==null)return;
        Face(passenger.transform,lift.cabin.position);
        EventId="N3-08";Stage="Passenger boarding";
        int destination=floor>=4?2:4;
        passengerTrip=transport.Travel(passenger,floor,destination,false,()=>{
            passengerAboard=true;passengerBoardedAt=Time.time;lift.CloseDoors();
        },null,landed=>{
            passengerTrip=false;passengerAboard=false;passengerEndedAt=Time.time;ClearMuffle();
            if(story.ActiveRuleId=="n3.time")Mark("n3.time.end");
            if(passenger!=null){passenger.Follow(new[]{transport.HallPoint(landed,0,1.4f),AtFloor(new Vector3(-.9f,0,6.8f),landed)});Destroy(passenger.gameObject,8);}
        },()=>!lift.IsInside(scan.transform)||Has("n3.time.finished")||Time.time-passengerBoardedAt>34);
    }

    void UpdatePassenger()
    {
        if(!passengerAboard||passenger==null)return;
        bool shared=lift.IsInside(scan.transform);
        if(!Has("n3.time.finished")&&shared&&!RunningSequence&&Time.time-passengerBoardedAt>.33f&&
            (lift.DoorAmount<.085f||passengerFastTalk)&&Idle&&StartRule("n3.time"))
        {
            StartEvent("N3-08",PassengerQuestion());
        }
    }

    IEnumerator PassengerQuestion()
    {
        Stage="Time question";
        Face(passenger.transform,Position);
        story.PlayConversation("n3.passenger",passenger.transform);
        bool shifted=false,muffled=false;
        for(float t=0;t<27&&story.ActiveRuleId=="n3.time";t+=Time.deltaTime)
        {
            if(!lift.IsInside(scan.transform))break;
            if(Has("n3.time.violation")&&!muffled)
            {
                muffled=true;Stage="Phone anomaly";
                foreach(var audio in lift.cabin.GetComponentsInChildren<AudioSource>())
                {
                    if(audio.GetComponent<AudioLowPassFilter>()!=null)continue;
                    var filter=audio.gameObject.AddComponent<AudioLowPassFilter>();filter.cutoffFrequency=410;cabinFilters.Add(filter);
                }
                breath=Sound("Breathing beside Aki",passenger.transform.position+Vector3.up*1.47f,media?.breathing,.69f,6,true);
            }
            if(Has("n3.time.lowered")&&!shifted)
            {
                shifted=true;Stage="Passenger has moved";
                var snapshot=lift.cabin.InverseTransformPoint(passenger.transform.position);
                var eyePoint=lift.cabin.InverseTransformPoint(Position);
                Vector3 towards=new Vector3(eyePoint.x,snapshot.y,eyePoint.z);
                Vector3 step=Vector3.MoveTowards(snapshot,towards,.29f);
                var body=passenger.Body;body.enabled=false;
                passenger.transform.position=lift.cabin.TransformPoint(step);body.enabled=true;
                if(breath!=null)breath.transform.position=passenger.transform.position+Vector3.up*1.46f;
                for(float hold=0;hold<4.3f&&lift.IsInside(scan.transform)&&story.ActiveRuleId=="n3.time";hold+=Time.deltaTime)
                    yield return null;
                break;
            }
            if(t>2&&!story.Dialogue.Has("n3.passenger")&&(!muffled||!scan.phoneOpen))break;
            yield return null;
        }
        ClearMuffle();
        Mark("n3.time.end");
        Mark("n3.time.finished");
        passengerEndedAt=Time.time;
    }

    void ClearMuffle()
    {
        foreach(var filter in cabinFilters)if(filter!=null)Destroy(filter);
        cabinFilters.Clear();
        StopSource(ref breath);
    }

    IEnumerator BangingLift()
    {
        Stage="Banging at the landing";
        int floor=lift.currentFloor;
        bool punished=false;
        bool warnedOutside=false;
        var lights=lift.cabin.GetComponentsInChildren<Light>();
        var previous=lights.Select(l=>l.intensity).ToArray();
        var panels=new[]{lift.cabinLeft,lift.cabinRight}.Where(t=>t!=null).ToArray();
        var impactAt=lift.cabin.position+Vector3.up*1.17f+lift.cabin.forward*.9f;
        var mounts=panels.Select(t=>t.localRotation).ToArray();
        var banging=Sound("Impact inside the elevator",impactAt,
            Resources.Load<AudioClip>("Audio/Elevator Banging"),.55f,12,true);
        restore.Add(()=>{if(banging!=null){banging.Stop();Destroy(banging.gameObject);}});
        for(float t=0;t<9&&story.ActiveRuleId=="n3.banging";t+=Time.deltaTime)
        {
            if(banging!=null)banging.volume=NarrativeSfx.Level(t<3?.55f:.42f);
            for(int i=0;i<panels.Length;i++)panels[i].localRotation=mounts[i]*Quaternion.Euler(0,Mathf.Sin(t*84)*.8f,0);
            if(t>1.1f&&t-Time.deltaTime<=1.1f)story.PlayDialogue("n3.banging");
            bool inside=lift.IsInside(scan.transform);
            if(t>.70f&&!inside)warnedOutside=true;
            if(inside&&warnedOutside&&!punished)
            {
                story.Publish(StoryEventKind.AreaEntered,"n3.banging.cabin");
                if(story.FatalSequenceActive)
                {
                    StopSource(ref banging);
                    for(int i=0;i<panels.Length;i++)panels[i].localRotation=mounts[i];
                    yield break;
                }
                punished=Has("n3.banging.violation");
                if(punished)
                {
                    Stage="Inside the banging cabin";
                    lift.CloseDoors();
                    foreach(var light in lights)light.intensity=0;
                    if(banging!=null)
                    {
                        banging.transform.position=lift.cabin.position+Vector3.up*2.07f;
                        banging.volume=NarrativeSfx.Level(.60f);
                    }
                    yield return new WaitForSeconds(2.3f);
                    break;
                }
            }
            if(t>5&&!punished){lift.CloseDoors();if(lift.DoorAmount<.04f)break;}
            yield return null;
        }
        if(banging!=null)
        {
            float gain=banging.volume;
            for(float t=0;t<.25f;t+=Time.deltaTime){banging.volume=gain*(1-t/.25f);yield return null;}
            StopSource(ref banging);
        }
        for(int i=0;i<lights.Length;i++)lights[i].intensity=previous[i];
        for(int i=0;i<panels.Length;i++)panels[i].localRotation=mounts[i];
        if(punished&&!lift.Moving&&lift.currentFloor==floor)lift.OpenDoors();
        Mark("n3.banging.end");
    }
}
