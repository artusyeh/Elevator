#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;

internal sealed partial class NightTwoScene
{
    int developmentYuriStage;
    string developmentEvent;

    internal string DevelopmentStage => developmentEvent switch
    {
        "N2-06" => story.Dialogue.CurrentId??(yuriTravelling?"Yuri boarding or riding":"Waiting for the shared elevator"),
        "N2-YURI" => story.Dialogue.CurrentId??"Knock on Room 503",
        "N2-07" or "N2-08" => Has("n2.laundry.finished")?"Washer stopped":Has("n2.washer.restarted")?"Disconnected washer running":
            Has("n2.washer.unplugged")?"Washer disconnected":Has("n2.washer.checked")?"Ready to unplug":"Initial inspection",
        "N2-09" => Has("n2.steps.turned")?"Player turned":stepsRunning?"Following footsteps":"Waiting for a patrol approach",
        "N2-13" => Has("n2.photo.captured")?"Shadow captured":Has("n2.photo.armed")?"Compare the live view and photograph":"Waiting for the cat to hiss",
        "N2-14" => Has("n2.phone.unknown")?"Notification delivered":"Waiting for patrol",
        "N2-END" => story.CurrentId,
        _ => PreviewComplete(developmentEvent)?"Complete":ScarePlaying?"In progress":"Waiting for the player"
    };

    internal bool PreviewComplete(string id)
    {
        string flag=id switch
        {
            "N2-01"=>"n2.cat.done","N2-02"=>"n2.bicycle.done","N2-03"=>"n2.vending.done",
            "N2-SATO"=>"n2.sato.first.finished","N2-04"=>"n2.charm.checked","N2-05"=>"n2.cabinet.done","N2-06" or "N2-YURI"=>"n2.yuri.met",
            "N2-07"=>"n2.washer.checked","N2-08"=>"n2.laundry.finished","N2-09"=>"horror.complete.n2.steps",
            "N2-10"=>"n2.tube.broken","N2-11"=>"n2.window.done","N2-12"=>"n2.po.done",
            "N2-13"=>"n2.photo.captured","N2-14"=>"n2.phone.unknown",
            "N2-BACKWARD"=>"n2.stairs.done",
            "N2-KNOCKS"=>"n2.fourknocks.done",
            "N2-LATCH"=>"n2.latch.fixed","N2-LIGHTS"=>"n2.light2.checked","N2-PROTECTION"=>"n2.salt.checked",
            "N2-NOTE"=>"n2.note.taken","N2-DELIVER"=>"n2.note.delivered",_=>null
        };
        return id=="N2-END"?story.state.completed:!ScarePlaying&&flag!=null&&Has(flag)&&
            (id!="N2-PROTECTION"||Has("n2.charm.checked"));
    }

    internal void PreparePreview(string eventId,int stage)
    {
        developmentEvent=eventId;
        quietUntil=Time.time-.1f;
        scan=InteractionScanner.Active;
        if(scan==null)return;
        story.Dialogue.Clear();
        if(alley)
        {
            var p=eventId switch{"N2-01"=>new Vector3(.32f,.04f,18.18f),"N2-02"=>new Vector3(1.0f,.04f,16.98f),
                "N2-13"=>new Vector3(.18f,.045f,19.2f),_=>new Vector3(1.07f,.04f,9.2f)};
            if(eventId!="N2-01"&&eventId!="N2-13")Mark("n2.cat.done");
            if(eventId!="N2-02")Mark("n2.bicycle.done");
            if(eventId!="N2-03")Mark("n2.vending.done");
            PreviewAim(p,p+Vector3.forward);
            return;
        }
        lastBeatTime=Time.time-8;
        if(eventId!="N2-06")yuriRetry=Time.time+3600;
        if(eventId!="N2-05")Mark("n2.cabinet.done");
        if(eventId!="N2-09")Mark("horror.complete.n2.steps");
        switch(eventId)
        {
            case "N2-KNOCKS":
                PreviewAim(new Vector3(-3.96f,.05f,3.24f),new Vector3(-2.15f,1.60f,3.25f));
                StartScare(FourKnocks());
                break;
            case "N2-BACKWARD":
                PreviewAim(new Vector3(-2.92f,.047f,9.52f),new Vector3(-2.92f,2.55f,12.4f));
                break;
            case "N2-SATO":
                PreviewAim(new Vector3(-.59f,2.94f,2.27f),new Vector3(-1.776f,3.98f,2.26f));
                break;
            case "N2-04":
            case "N2-PROTECTION":
                BuildingKeys.Collect("Screwdriver");
                Mark("n2.sato.met");Mark("n2.latch.inspect");Mark("n2.latch.fixed");
                PreviewAim(new Vector3(-.63f,2.94f,2.72f),charm.position);
                break;
            case "N2-05":
                PreviewAim(new Vector3(.59f,5.84f,7.52f),new Vector3(1.36f,6.66f,9.03f));
                break;
            case "N2-06":
                developmentYuriStage=stage;
                lift.RestoreAtFloor(1);
                if(stage==0)PreviewAim(new Vector3(.75f,.05f,3.40f),new Vector3(0,1.2f,-.25f));
                else PreviewAim(lift.cabin.TransformPoint(new Vector3(.20f,.04f,1.29f)),
                    lift.cabin.TransformPoint(new Vector3(-.2f,1.05f,.25f)));
                break;
            case "N2-YURI":
                PreviewAim(new Vector3(-.54f,11.64f,5.48f),new Vector3(-1.77f,12.67f,5.48f));
                break;
            case "N2-07":
            case "N2-08":
                if(laundryDoor?.entrance==null||washer==null)break;
                BuildingKeys.Collect(laundryDoor.requiredKeyId);
                laundryDoor.locked=false;
                laundryDoor.entrance.SetLocked(false);
                laundryDoor.entrance.open=true;
                laundryDoor.entrance.Tick(3);
                if(laundryDoor.gate!=null)
                {
                    laundryDoor.gate.locked=false;
                    laundryDoor.gate.open=true;
                    laundryDoor.gate.Tick(3);
                }
                if(eventId=="N2-08"&&stage>0)
                {
                    Mark("n2.washer.checked");
                    Mark("n2.washer.unplugged");
                    var p=stage==1?new Vector3(2.80f,5.84f,8.06f):new Vector3(1.53f,5.84f,8.23f);
                    PreviewAim(p,stage==1?new Vector3(1.41f,6.80f,8.22f):washerFront);
                }
                else PreviewAim(new Vector3(3.42f,5.84f,washerFront.z),washerFront+Vector3.up*.19f);
                break;
            case "N2-09":
                Mark("n2.latch.inspect");Mark("n2.latch.fixed");Mark("n2.light2.checked");
                PreviewAim(new Vector3(.2f,8.74f,6.64f),new Vector3(.2f,10.27f,10.3f));
                if(stage>0)StartCoroutine(PreviewFollowing());
                break;
            case "N2-10":
                Mark("n2.yuri.met");Mark("n2.washer.checked");Mark("n2.washer.unplugged");Mark("n2.laundry.finished");
                PreviewAim(new Vector3(.1f,11.64f,8.28f),new Vector3(.1f,13.3f,6.41f));
                break;
            case "N2-14":
                PreviewAim(new Vector3(.25f,8.74f,5.48f),new Vector3(.25f,10.39f,9.5f));
                break;
            case "N2-11":
            case "N2-12":
            case "N2-END":
                if(eventId=="N2-12"){Mark("n2.window.done");officeTime=10.1f;}
                if(eventId=="N2-11")Mark("n2.po.done");
                PreviewAim(new Vector3(-4.08f,.04f,4.52f),reception);
                break;
            case "N2-LATCH":
                BuildingKeys.Collect("Screwdriver");
                Mark("n2.sato.met");
                PreviewAim(new Vector3(-.67f,2.94f,2.46f),satoLatch);
                break;
            case "N2-LIGHTS":
                PreviewAim(new Vector3(.15f,2.94f,5.48f),new Vector3(0,4.67f,6.5f));
                break;
            case "N2-NOTE":
                Mark("n2.sato.met");Mark("n2.latch.inspect");Mark("n2.latch.fixed");Mark("n2.salt.checked");Mark("n2.charm.checked");Mark("n2.yuri.met");
                PreviewAim(new Vector3(-.53f,2.94f,1.72f),new Vector3(-1.34f,4.06f,1.69f));
                break;
            case "N2-DELIVER":
                Mark("n2.yuri.met");Mark("n2.sato.note.offered");Mark("n2.note.taken");
                PreviewAim(new Vector3(-.6f,11.64f,5.48f),new Vector3(-1.77f,12.67f,5.48f));
                break;
        }
    }

    IEnumerator PreviewFollowing()
    {
        float deadline=Time.time+18;
        while(Time.time<deadline&&!stepsRunning&&!Has("horror.complete.n2.steps"))
        {
            if(CanScare&&TryStartFollowing(WorkPosition))yield break;
            yield return null;
        }
    }

    internal static void PreviewTelephone(NarrativeTelephone telephone)
    {
        if(telephone==null)return;
        var phone=telephone.GetComponent<Collider>();
        var target=phone!=null?phone.bounds.center:telephone.transform.position;
        var approach=new Vector3(target.x-1.2f,target.y-.8f,target.z);
        PreviewAim(approach,target,telephone);
    }

    internal static void PreviewAim(Vector3 feet,Vector3 target,IInteractionTarget focus=null)
    {
        var scan=InteractionScanner.Active;
        var body=scan!=null?scan.GetComponent<CharacterController>():null;
        if(body==null)return;

        Physics.SyncTransforms();
        float eyeHeight=scan.eyes.transform.position.y-body.transform.position.y;
        Vector3 eye=Vector3.up*eyeHeight;
        Vector3? clear=null;
        bool TrySpot(Vector3 sample)
        {
            if(!Physics.Raycast(sample+Vector3.up*.24f,Vector3.down,out var floor,.52f,
                ~PhoneCameraSubject.Mask,QueryTriggerInteraction.Ignore)||floor.normal.y<.65f)return false;

            var point=floor.point+Vector3.up*.045f;
            var center=point+body.center;
            var axis=Vector3.up*Mathf.Max(0,body.height*.5f-body.radius);
            foreach(var hit in Physics.OverlapCapsule(center-axis,center+axis,body.radius,
                ~PhoneCameraSubject.Mask,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(body.transform))return false;

            clear??=point;
            if(focus!=null&&!ReferenceEquals(scan.Probe(new Ray(point+eye,target-point-eye)),focus))return false;
            clear=point;
            return true;
        }

        if(!TrySpot(feet))
        {
            var away=Vector3.ProjectOnPlane(feet-target,Vector3.up).normalized;
            if(away.sqrMagnitude<.01f)away=Vector3.forward;
            bool found=false;
            for(int ring=1;ring<=3&&!found;ring++)
                for(int angle=0;angle<8&&!found;angle++)
                    found=TrySpot(feet+Quaternion.AngleAxis(angle*45,Vector3.up)*away*(ring*.42f));
        }

        // The chapter spawn is already active if there's no clear place near the encounter.
        feet=clear??body.transform.position;
        var view=target-(feet+eye);
        if(view.sqrMagnitude<.001f)view=Vector3.forward;
        var aim=Quaternion.LookRotation(view).eulerAngles;
        StoryDirector.Warp(feet,new Vector3(0,aim.y,0),new Vector3(aim.x,0,0));
    }
}

internal sealed partial class NightThreeScene
{
    bool phoneCameraPreview;
    internal bool PreviewComplete(string id)
    {
        string flag=id switch
        {
            "N3-01"=>"n3.shutter.done","N3-02"=>"n3.alley.crossed","N3-03"=>"n3.alley.empty","N3-04"=>"n3.vending.done",
            "N3-05"=>"n3.yuri.done","N3-06"=>"horror.complete.n3.infant","N3-07"=>"n3.door.done","N3-08"=>"n3.time.finished",
            "N3-09"=>"horror.complete.n3.banging","N3-10"=>"n3.mail.done","N3-11"=>"n3.cctv.burst",
            "N3-12"=>"n3.cctv.white.done","N3-13"=>"n3.cctv.office.done","N3-14"=>"n3.records.reported",
            "N3-15"=>"n3.storage.done","N3-16"=>"n3.sato.done","N3-17"=>"n3.window.done",
            "N3-18"=>"n3.phone.figure.shifted","N3-19"=>"n3.phone.502.vanished",
            "N3-502-VOICE"=>"n3.502.voice.done",_=>null
        };
        return id=="N3-END"?story.state.completed:!RunningSequence&&flag!=null&&Has(flag);
    }

    internal void PreparePreview(string id,int stage)
    {
        EventId=id;Stage="Waiting for the player";
        scan=InteractionScanner.Active;
        if(scan==null)return;
        quietUntil=Time.time-.2f;
        story.Dialogue.Clear();
        void Aim(Vector3 feet,Vector3 direction)=>NightTwoScene.PreviewAim(feet,direction);
        if(alley)
        {
            if(id!="N3-01")Mark("n3.shutter.done");
            if(id!="N3-04")Mark("n3.vending.done");
            if(id!="N3-02")Mark("n3.alley.crossed");
            if(id!="N3-03")Mark("n3.alley.empty");
            if(id=="N3-03")Mark("n3.alley.witnessed");
            Vector3 point=id switch{
                "N3-01"=>new Vector3(-.12f,.04f,4.1f),
                "N3-02"=>new Vector3(.15f,.04f,crossingTriggerZ+(stage==0?-.95f:.65f)),
                "N3-03"=>new Vector3(.1f,.04f,Junction.z-2.7f),
                _=>new Vector3(1.14f,.04f,9.28f)};
            Aim(point,id switch
            {
                "N3-01"=>new Vector3(-1.15f,1.57f,7.0f),
                "N3-02"=>Junction+Vector3.up*2.25f,
                _=>point+Vector3.forward*5+Vector3.up*1.65f
            });
            return;
        }
        if(id!="N3-07")Mark("n3.door.done");
        if(id!="N3-10")Mark("n3.mail.done");
        if(id!="N3-08")Mark("n3.time.finished");
        if(id!="N3-09")Mark("horror.complete.n3.banging");
        if(id!="N3-05")yuriNearDoor=true;
        switch(id)
        {
            case "N3-502-VOICE" when vacantDoorway!=null:
                Mark("n3.yuri.done");
                var door=vacantDoorway.position;
                Aim(new Vector3(0,11.64f,door.z),door+Vector3.up*1.25f);
                StartEvent(id,VacantRoomVoice());
                break;
            case "N3-05":
                if(stage==0)
                {
                    lift.RestoreAtFloor(1);
                    Aim(passengerPoint(1,2.2f),lift.cabin.position+Vector3.up);
                }
                else Aim(new Vector3(-.68f,11.64f,5.31f),new Vector3(-1.76f,12.68f,5.33f));
                break;
            case "N3-06":
                if(stage>0)Mark("n3.404.first");
                infantReadyAt=Time.time-.1f;
                Aim(new Vector3(.02f,8.74f,stage==0?5.06f:7.15f),stage==0?flat404+Vector3.up:.94f*infantSource+Vector3.up*.75f);
                break;
            case "N3-07":
                Aim(new Vector3(-.72f,5.84f,2.85f),regularDoor+Vector3.up*1.16f);
                break;
            case "N3-08":
                Mark("n3.preview.passenger");
                lift.RestoreAtFloor(1);
                passengerFastTalk=stage==2;
                var position=stage==0?passengerPoint(1,1.9f):lift.cabin.TransformPoint(new Vector3(.20f,.04f,1.29f));
                Aim(position,lift.cabin.position+Vector3.up*1.25f);
                break;
            case "N3-09":
                Mark("n3.preview.banging");
                passengerEndedAt=Time.time-30;
                lift.RestoreAtFloor(2);
                lift.RequestStoryFloor(1);
                Aim(passengerPoint(1,1.9f),lift.Landing(1).position+Vector3.up);
                StartCoroutine(PreviewBangingLift());
                break;
            case "N3-10":
                story.SetTask("n3.yuri",PhoneManagementData.TaskStatus.Completed);
                story.SetTask("n3.protection",PhoneManagementData.TaskStatus.Completed);
                Aim(new Vector3(.68f,.04f,5.53f),new Vector3(1.5f,1.20f,3.2f));
                break;
            case "N3-11":
            case "N3-12":
            case "N3-13":
                if(id!="N3-11")Mark("n3.cctv.burst");
                if(id=="N3-13")Mark("n3.cctv.white.done");
                var monitor=monitors?.monitors.FirstOrDefault(m=>m!=null&&m.screen!=null);
                var look=monitor==null?new Vector3(-2.99f,1.13f,3.49f):monitor.screen.bounds.center;
                Aim(new Vector3(-4.10f,.04f,3.52f),look);
                break;
            case "N3-14":
                Mark("n3.register.open");
                Aim(new Vector3(-4.04f,.04f,2.89f),register.transform.position+Vector3.up*.04f);
                break;
            case "N3-15":
                if(stage>0)
                {
                    Mark("n3.storage.packed");
                    Mark("n3.storage.carried");
                    BuildingKeys.Collect("Room 602");
                    Aim(new Vector3(.59f,14.54f,1.90f),StoreEntry+Vector3.up*1.03f);
                }
                else
                {
                    var book=guardItems.LastOrDefault();
                    Aim(new Vector3(-4.05f,.04f,3.42f),book!=null?BoundsOf(book.gameObject).center+Vector3.up*.12f:new Vector3(-3.1f,.86f,3.1f));
                }
                break;
            case "N3-16":
                if(stage>0)Mark("n3.alley.witnessed");
                Aim(new Vector3(-.61f,2.94f,2.22f),new Vector3(-1.77f,3.95f,2.22f));
                break;
            case "N3-17":
            case "N3-END":
                lift.RestoreAtFloor(stage>0?2:1);
                Aim(new Vector3(-4.18f,.04f,4.06f),new Vector3(-.9f,1.62f,5.1f));
                break;
            case "N3-18":
                Mark("n3.alley.crossed");
                phoneCameraPreview=true;
                Aim(CameraApproach,CameraWomanStart+Vector3.up*1.31f);
                ArmPhoneFigure();
                break;
            case "N3-19":
                Aim(new Vector3(.19f,11.64f,4.43f),new Vector3(.19f,13.09f,8.65f));
                break;
        }

        Vector3 passengerPoint(int floor,float distance)=>transport.HallPoint(floor,0,distance);
    }

    IEnumerator PreviewBangingLift()
    {
        float deadline=Time.time+27;
        while(Time.time<deadline&&!Has("horror.complete.n3.banging"))
        {
            if(story.ActiveRuleId=="n3.banging")yield break;
            if(lift.DoorsReady(1)&&Ready&&!lift.IsInside(scan.transform)&&
                Near(transport.HallPoint(1),3)&&StartRule("n3.banging"))
            {
                StartEvent("N3-09",BangingLift());
                yield break;
            }
            yield return null;
        }
    }
}
#endif
