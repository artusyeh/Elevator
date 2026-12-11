#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

internal sealed partial class NightFourScene
{
    bool previewOwnsLiftTrip;

    internal void PreparePreview(string id,int stage)
    {
        if(string.IsNullOrEmpty(id))return;
        EventId=id;
        StartCoroutine(PreviewSetup(id,stage));
    }

    IEnumerator PreviewSetup(string id,int stage)
    {
        while((scan=InteractionScanner.Active)==null||scan.eyes==null||GameTransitions.Busy)yield return null;
        quietUntil=0;
        phone=scan.GetComponentInChildren<PhoneControls>(true);
        Stage="Ready for player";
        if(alley)
        {
            switch(id)
            {
                case "N4-01": Aim(new Vector3(0,.04f,6.8f),new Vector3(.16f,1.21f,15));Stage="Storm active";break;
                case "N4-02": Aim(PassageView+Vector3.back*.42f,LightningFigure+Vector3.up*1.2f);StartEvent(id,LightningSilhouette());break;
                case "N4-03":
                    Aim(new Vector3(-.18f,.038f,17.58f),PuddlePoint);
                    ArmPuddle();
                    OpenCameraPreview();
                    Stage="Frame the puddle in the phone camera";
                    break;
                case "N4-04": Aim(new Vector3(-1.57f,.045f,4.7f),AwningPosition);StartEvent(id,AwningSteps());break;
                case "N4-05":
                    Aim(new Vector3(.46f,.04f,11.33f),machinePosition+Vector3.up*.9f);
                    if(stage>=2){TipMachine(1);KillMachineLight();SettleMachineCollision();Mark("vending.damaged");Stage="Collapsed";}
                    else if(stage==1)StartEvent(id,VendingCollapse());
                    break;
            }
            if(stage==3&&id=="N4-05"){wetDeparture=true;Stage="Departure rain";}
            yield break;
        }
        Mark("leak.done");
        if(id=="N4-SUPPLY")
        {
            if(supply!=null)Aim(supply.position+new Vector3(.65f,-.90f,-.91f),supply.position);
            Stage="Inspect the supply cabinet with E";
            yield break;
        }
        Mark("supply.done");
        if(id is "N4-07") { yield return PreviewLift(stage);yield break; }
        if(id is "N4-06" or "N4-09" or "N4-08" or "N4-C01" or "N4-MAIN" or "N4-P03")
        {
            if(id=="N4-06")
            {
                if(supply!=null)Aim(supply.position+new Vector3(.65f,-.90f,-.91f),supply.position+Vector3.up*.4f);
                StartEvent(id,Instability());
                yield break;
            }
            Mark("outage");
            ReleaseEmergencyStairs();
            AssignPowerRestoration();
            BuildingPower.SetMain(false);
            if(id is "N4-08" or "N4-MAIN")
            {
                var panel=breaker.transform.position;
                Aim(new Vector3(panel.x,-2.85f,panel.z-.92f),panel);
                if(id=="N4-08")StartEvent(id,CabinetImpact());
            }
            if(id=="N4-09")
            {
                BuildingKeys.Collect("Stairwell");
                BuildingKeys.Collect("Maintenance");
                var at=stage==3?new Vector3(-2.99f,-.88f,11.22f):StairLanding+new Vector3(-.03f,-.44f,1.45f);
                Aim(stage==0?StairLanding:Surface(at,.48f)+Vector3.up*.04f,StairTurn);
                if(stage>0)StartEvent(id,UpwardFootprints());
            }
            if(id=="N4-C01")
            {
                Aim(StairLanding,new Vector3(-4.03f,.11f,9.70f));
                ArmStairCamera();
                OpenCameraPreview();
                Stage="Frame the landing in the phone camera";
            }
            if(id=="N4-P03")
            {
                Aim(StairLanding,StairTurn);
                phone?.SetFlashlight(true);
                StartEvent(id,InterfereFlashlight());
            }
            yield break;
        }
        Mark("outage");
        AssignPowerRestoration();
        Mark("power.restored");
        Mark("power.return.presentation");
        if(id=="WORK-PATROL")
        {
            Aim(new Vector3(0,2.94f,5.75f),new Vector3(0,4.40f,8.65f));
            Stage="Patrol the residential floors after power is restored";
            yield break;
        }
        if(id=="N4-402")
        {
            BuildingKeys.Collect("Room 402");
            Aim(new Vector3(.91f,8.75f,1.91f),new Vector3(1.94f,9.80f,1.91f));
            Stage="Unlock and check Room 402";
            yield break;
        }
        Mark("402.done");
        Mark("patrol.done");
        if(id=="N4-10")
        {
            Aim(corridorStart,new Vector3(0,7.29f,8.4f));
            StartEvent(id,CorridorBlackout());
            yield break;
        }
        Mark("dark.done");
        if(id=="N4-11")
        {
            Aim(poStart,new Vector3(0,12.2f,5.04f));
            StartEvent(id,Vocalization(stage>=2?.15f:1.4f));
            yield break;
        }
        Mark("po.done");
        if(id=="N4-12")
        {
            var door=System.Array.Find(SceneComponents<StairAccessDoor>(),item=>item.name=="Stairwell Door"&&
                Mathf.Abs(item.transform.position.y-2.90f)<.2f);
            if(door!=null)
            {
                door.SetLocked(false);door.open=true;door.Tick(5);
                Aim(door.transform.position+new Vector3(-.8f,.03f,0),door.transform.position+Vector3.up);
                StartEvent(id,SlamStairDoor(door));
            }
            yield break;
        }
        if(id=="N4-13")
        {
            story.state.signals.Remove("n4.leak.done");
            story.state.tasks.RemoveAll(task=>task.id=="n4.leak");
            story.state.workChecks.RemoveAll(check=>check.StartsWith("n4.leak/"));
            Aim(OfficeLeak+new Vector3(.67f,0,.38f),OfficeLeak);
            Stage="Inspect the pooled water";
            yield break;
        }
        if(id=="N4-SATO"){Aim(Room201+Vector3.right*.73f,Room201+Vector3.up*1.1f);yield break;}
        Mark("sato.done");
        if(id=="N4-14"||id=="N4-18"&&stage==0)
        {
            Aim(Room503+Vector3.right*.73f,Room503+Vector3.up*1.1f);
            yield break;
        }
        Mark("yuri.done");
        story.Send("Supervisor",OriginalProtection,messageId:ProtectionMessage);
        Mark("protection.sent");
        Mark("board.altered");
        if(id=="N4-15"||id=="N4-18"&&stage==1)
        {
            var board=FindFirstObjectByType<ShiftWhiteboard>();
            if(board!=null)Aim(board.transform.position+new Vector3(-1.32f,-1.50f,0),board.transform.position);
            Stage="Compare the physical board to Regulations";
            yield break;
        }
        Mark("board.noticed");
        if(id=="N4-16"||id=="N4-18"&&stage==2)
        {
            AimAtTelephone();
            StartEvent("N4-16",RingMaintenanceCall());
            yield break;
        }
        ReceiveCleaningRequest(answered:true);
        if(id=="N4-P01"||id=="N4-P02")
        {
            phone?.applications.Open(PhoneApplications.Page.WhatsApp);
            phone?.SetOpen(true);
            EventId=id;
            Stage="Open the conversation in WhatsApp";
            yield break;
        }
        if(id=="N4-17")
        {
            Aim(CandlePoint+Vector3.left*.75f,CandlePoint+Vector3.up*.55f);
            StartEvent(id,InfantCry());
            yield break;
        }
        if(id=="N4-CLEAN"||id=="N4-REFUSE"||id=="N4-18"&&stage==3)
        {
            Aim(Room503+Vector3.right*.70f,Room503+Vector3.up*.99f);
            OfferProtectionDecision();
            Stage="Choose whether to touch the protective materials";
            yield break;
        }
        if(id=="N4-18"&&stage<7)
        {
            Aim(Room503+Vector3.right*.70f,Room503+Vector3.up*.99f);
            OfferProtectionDecision();
            if(stage==5){Stage="Report suspicious request in the phone task";yield break;}
            else
            {
                Mark("protection.0");Mark("protection.1");ApplyProtection();
                if(stage==4){StartEvent("N4-CLEAN",FinishCleaning());yield break;}
                Mark("protection.2");Mark("cleaned");ApplyProtection();
                StartEvent(id,Disappear());
            }
            yield break;
        }
        Mark("cleaned");
        Mark("protection.destroyed");
        ApplyProtection();
        Mark("yuri.missing");
        if(id=="N4-18"&&stage==7)
        {
            Aim(Room503+Vector3.right*.70f,Room503+Vector3.up*.99f);
            Stage="Inspect the empty room";
            yield break;
        }
        var officeSpawn=story.Binding("spawn.office");
        var office=officeSpawn!=null?officeSpawn.transform.position:new Vector3(-4.3f,.05f,4.6f);
        Aim(office,telephone!=null?telephone.transform.position:office+Vector3.forward+Vector3.up*1.65f);
        StartEvent("N4-DENIAL",SupervisorDenial());
    }

    IEnumerator PreviewLift(int stage)
    {
        if(lift==null)yield break;
        BuildingKeys.Collect("Stairwell");
        lift.RestoreAtFloor(1);
        var mirror=lift.cabin.GetComponentInChildren<ApartmentMirror>(true);
        var inCabin=lift.cabin.TransformPoint(new Vector3(0,.055f,.73f));
        var aim=mirror!=null?mirror.transform.position:inCabin+Vector3.forward;
        if(stage==0)
        {
            Aim(lift.cabin.TransformPoint(new Vector3(0,.05f,-1.10f)),aim);
            Stage="Board the lift and select a residential floor";
            yield break;
        }
        Aim(inCabin,aim);
        previewOwnsLiftTrip=true;
        quietUntil=Time.time+600;
        lift.RequestFloor(4);
        while(!lift.CanInterruptTrip)yield return null;
        if(stage==1){Stage="Ordinary elevator travel";yield return new WaitForSeconds(.75f);}
        if(stage==2)yield return new WaitForSeconds(.21f);
        StartEvent("N4-07",MirrorFailure(stage));
    }

    void AimAtTelephone()=>NightTwoScene.PreviewTelephone(telephone);

    void OpenCameraPreview()
    {
        if(phone==null)return;
        phone.applications.Open(PhoneApplications.Page.Camera);
        phone.SetOpen(true);
    }

    static void Aim(Vector3 at,Vector3 target)=>NightTwoScene.PreviewAim(at,target);

    internal bool PreviewComplete(string id)
    {
        if(string.IsNullOrEmpty(id))return false;
        return id switch
        {
            "N4-01"=>rain!=null,"N4-02"=>Has("lightning.done")&&sequence==null,"N4-03"=>Has("puddle.captured"),
            "N4-04"=>Has("awning.done")&&sequence==null,"N4-05"=>Has("vending.damaged")&&sequence==null,
            "N4-06"=>Has("instability.done"),"N4-07"=>Has("mirror.done")&&sequence==null,"N4-08"=>Has("cabinet.done")&&!cabinetScare,
            "N4-09"=>Has("prints.done"),"N4-10"=>Has("dark.done"),"N4-11"=>Has("po.done"),
            "N4-12"=>Has("firedoor.done")&&sequence==null,"N4-13"=>Has("leak.done"),"N4-14"=>Has("yuri.done"),
            "N4-15"=>Has("board.altered"),"N4-16"=>Has("call.done"),"N4-17"=>Has("candle.done"),
            "N4-18"=>Has("yuri.missing")&&sequence==null,"N4-P01"=>Has("phone.changed"),"N4-P02"=>Has("yuri.text.gone"),
            "N4-P03"=>Has("flashlight.done"),"N4-C01"=>Has("stair.camera.captured"),"N4-MAIN"=>Has("power.restored"),
            "N4-402"=>Has("402.done"),"N4-SATO"=>Has("sato.done"),"N4-CLEAN"=>Has("cleaned"),"N4-REFUSE"=>Has("refused"),
            "N4-DENIAL"=>Has("incident.filed"),"N4-END"=>story.state.completed,
            "N4-SUPPLY"=>Has("supply.done"),_=>false
        };
    }
}
#endif
