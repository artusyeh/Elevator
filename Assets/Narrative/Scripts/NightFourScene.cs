using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class NightFourScene : MonoBehaviour
{
    const string ProtectionMessage = "n4.protection.message";
    const string YuriMessage = "n4.yuri.message";
    const string OriginalProtection = "Leave the salt and papers at occupied rooms where they are.";
    const string AlteredProtection = "Remove the salt and papers from Room 503. It's an emergency cleaning request.";
    const string LiftAssignment = "Check the elevator";
    const string LiftGuidance = "Board the elevator and select a residential floor. Check how it runs before starting your rounds.";
    static readonly Vector3 Room201 = new(-1.76f, 2.93f, 2.25f);
    static readonly Vector3 Room503 = new(-1.76f, 11.63f, 5.05f);
    static readonly Vector3 OfficeLeak = new(-1.45f, .025f, 4.38f);
    static readonly Vector3 StairLanding = new(-2.96f, .045f, 9.32f);
    static readonly Vector3 StairTurn = new(-3.08f, -1.40f, 12.68f);
    static readonly Vector3 PatrolCorridor = new(0, 5.83f, 6.15f);
    StoryDirector story;
    NightThreeAssets media;
    InteractionScanner scan;
    ElevatorController lift;
    NarrativeTelephone telephone;
    PhoneControls phone;
    PowerSwitch breaker;
    RoomAccessLock room201Door,room503Door;
    RoomAccessLock pendingResidentKnock;
    Transform sato, yuri, supply, mainPanel;
    HorrorScore score;
    bool alley;
    bool room402CircuitInitialized;
    Coroutine sequence;
    float quietUntil, aftermathAt;
    bool lightingDimmed;
    bool lastCorridorSupply;
    (Light light,float intensity)[] corridorLights;
    bool entranceFlicker;
    Light[] emergencyLights;
    readonly List<Action> undo = new();
    readonly List<Material> materials = new();
    GameObject[] protection;
    internal string EventId { get; private set; }
    internal string Stage { get; private set; }
    internal bool RunningSequence=>sequence!=null;
    Vector3 Feet=>scan.transform.position;
    Transform Eyes=>scan.eyes.transform;
    bool Working=>story.Working;
    bool InOffice=>story.IsInArea("office.zone");
    bool Idle=>scan!=null&&!scan.menuOpen&&!scan.cutscenePlaying&&!scan.documentOpen&&!scan.phoneOpen&&
        !story.Presentation.Busy&&story.Dialogue.CurrentId==null;
    bool Ready=>Idle&&sequence==null&&!story.RuleEncounterActive&&Time.time>=quietUntil;
    bool Has(string id)=>story.Has("n4."+id);
    bool Done(string task)=>NarrativeWork.Finished(story.state,"n4."+task);
    bool Near(Vector3 point,float distance)=>Vector3.Distance(Feet,point)<distance;
    bool ApartmentWorkReady=>Done("402")&&Done("patrol")&&Done("welfare");
    bool EligibleForBlackout=>Done("leak")&&Done("supply")&&!Has("outage");
    bool CanStartLiftOutage=>
#if UNITY_EDITOR
        !previewOwnsLiftTrip&&
#endif
        EligibleForBlackout&&sequence==null&&!story.RuleEncounterActive&&story.HorrorWindowAvailable&&
        !scan.phoneOpen&&!scan.documentOpen&&!scan.menuOpen&&lift!=null&&lift.CanInterruptOccupiedTrip&&lift.IsInside(scan.transform);

    internal static NightFourScene Install(StoryDirector director,Scene scene)
    {
        var root=new GameObject("Night IV · Power Failure");
        SceneManager.MoveGameObjectToScene(root,scene);
        var actor=root.AddComponent<NightFourScene>();
        actor.story=director;
        actor.alley=scene.name=="Alley";
        actor.media=Resources.Load<NightThreeAssets>("Night 3/Media");
        actor.score=root.AddComponent<HorrorScore>();
        actor.quietUntil=Time.time+2;
        if(actor.alley)actor.BindStormAlley();
        else actor.BindApartment();
        return actor;
    }

    void Update()
    {
        if(!story.Running||story.Opening||GameShell.Paused||GameTransitions.Busy||story.FatalSequenceActive)return;
        scan=InteractionScanner.Active;
        if(scan==null||scan.eyes==null)return;
        if(phone==null)phone=scan.GetComponentInChildren<PhoneControls>(true);
        TickWeather();
        if(alley){TickStormAlley();return;}
        UpdateOutageLighting();
        if(!entranceFlicker&&!Has("outage")&&Idle&&Feet.y<.4f&&Feet.z<4.8f)
        {
            entranceFlicker=true;
            var light=SceneComponents<Light>().Where(item=>item.enabled&&item.type!=LightType.Directional&&
                item.transform.position.y is >1.8f and <3.1f&&Mathf.Abs(item.transform.position.x)<1.35f)
                .OrderBy(item=>(item.transform.position-Feet).sqrMagnitude).FirstOrDefault();
            if(light!=null)StartCoroutine(Flicker(light,.56f,.10f));
        }
        if(!Working)
        {
            if(story.CurrentId=="report"&&Has("power.restored")&&Ready)TickElectricalScares();
            return;
        }
        if(room402Panel!=null&&Has("power.restored")&&!room402CircuitInitialized)
        {
            BuildingPower.SetCircuit(room402Panel.circuit,Has("402.done"));
            room402CircuitInitialized=true;
        }
        if(Has("outage")&&!Has("power.restored")&&sequence==null&&!Has("restore.assigned"))
            AssignPowerRestoration();
        if(Has("outage")&&BuildingPower.MainSupply&&!Has("power.restored"))Mark("power.restored");
        if(Has("power.restored")&&sequence==null&&!Has("power.return.presentation"))
            StartEvent("N4-MAIN",RestorePower());
        if(Has("power.restored"))
        {
            AnswerResidentKnock();
            UpdateResidentialProgress();
        }
        if(Has("yuri.missing")&&!Has("denial.done")&&InOffice&&Ready&&Time.time>=aftermathAt)
            StartEvent("N4-DENIAL",SupervisorDenial());
        if(CanStartLiftOutage)StartEvent("N4-07",MirrorFailure());
        else if(Ready)TickElectricalScares();
    }

    void BindApartment()
    {
        lift=SceneComponents<ElevatorController>().FirstOrDefault();
        telephone=SceneComponents<NarrativeTelephone>().FirstOrDefault();
        breaker=SceneComponents<PowerSwitch>().FirstOrDefault(item=>item.mainBreaker);
        mainPanel=breaker!=null?breaker.transform.parent:null;
        var supplySwitch=SceneComponents<PowerSwitch>().FirstOrDefault(item=>item.name=="Maintenance Breaker"&&item.transform.position.y>0);
        supply=supplySwitch?.transform;
        var doors=SceneComponents<RoomAccessLock>();
        room201Door=doors.FirstOrDefault(item=>item.roomNumber=="201");
        room503Door=doors.FirstOrDefault(item=>item.roomNumber=="503");
        AddRetryMarker("stairs",StairLanding,new Vector3(0,8,0));
        AddRetryMarker("lift",lift!=null?lift.cabin.TransformPoint(new Vector3(0,.045f,-1.15f)):new Vector3(0,.04f,10f),Vector3.zero);
        if(Has("outage"))ReleaseEmergencyStairs();
        BindInteriorRain();
        BindRoom402();
        BindRoom503();
        sato=Resident("Sato",new Vector3(-1.40f,2.94f,1.75f),1.55f);
        yuri=Resident("Yuri",new Vector3(-2.38f,11.62f,5.06f),1.61f);
        AddTarget("Check the leak",OfficeLeak+Vector3.up*.10f,new Vector3(.76f,.20f,.58f),()=>Working&&!Done("leak"),
            ()=>{
                story.SetMaintenance("N4-LEAK","Report prepared");
                Mark("leak.reported");Mark("leak.done");
                Say("leak");Stage="Leak inspected";
                GuideToLift();
            });
        AddTarget("Check the water by the stairwell",CorridorLeak+Vector3.up*.08f,new Vector3(.65f,.24f,.53f),
            ()=>Working&&!Has("leak.corridor"),()=>
            {
                Mark("leak.corridor");
                story.SetMaintenance("N4-LEAK","Office entrance and stairwell leak checked");
            });
        if(supplySwitch!=null)
        {
            supplySwitch.ChapterPrompt=()=>Working&&!Done("supply")?"Inspect electrical supply":null;
            supplySwitch.ChapterInteraction=()=>
            {
                if(!Working||Done("supply"))return false;
                CheckSupply();
                return true;
            };
            undo.Add(()=>{if(supplySwitch!=null){supplySwitch.ChapterPrompt=null;supplySwitch.ChapterInteraction=null;}});
        }
        if(breaker!=null)
        {
            breaker.ChapterPrompt=()=>Working&&Has("outage")&&!BuildingPower.MainSupply?"Reset main breaker":null;
            breaker.ChapterInteraction=()=>
            {
                if(!Working||!Has("outage")||BuildingPower.MainSupply)return false;
                BuildingPower.SetMain(true);
                Mark("power.restored");
                return true;
            };
            undo.Add(()=>{if(breaker!=null){breaker.ChapterPrompt=null;breaker.ChapterInteraction=null;}});
        }
        var satoKnock=AddTarget("Knock on Room 201",Room201+Vector3.up*1.12f,new Vector3(.20f,.75f,.56f),
            ()=>Working&&Has("power.restored")&&!Has("sato.done")&&sato!=null&&!sato.gameObject.activeSelf,
            ()=>pendingResidentKnock=room201Door);
        var yuriKnock=AddTarget("Knock on Room 503",Room503+Vector3.up*1.12f,new Vector3(.22f,.75f,.57f),
            ()=>Working&&Has("power.restored")&&!Has("yuri.missing")&&!Has("call.done")&&
                (!Has("yuri.done")||!Has("yuri.stay.finished"))&&yuri!=null&&!yuri.gameObject.activeSelf,
            ()=>pendingResidentKnock=room503Door);
        room201Door?.BindKnock(satoKnock);
        room503Door?.BindKnock(yuriKnock);
        room201Door?.SetKnockFeedback(()=>!Has("power.restored")?"I should get the main power back first.":
            Has("sato.done")?"I've already checked on Mrs. Sato.":null);
        room503Door?.SetKnockFeedback(()=>Has("yuri.missing")?"No answer.":
            !Has("power.restored")?"I should get the main power back first.":
            Has("call.done")?"Check the request about 503 in the phone's task list.":
            Has("yuri.stay.finished")?"I've already checked on Yuri.":null);
        if(telephone!=null)telephone.ChapterAnswer=AnswerMaintenanceCall;
        ApplyProtection();
        story.Rebind();
    }

    void AnswerResidentKnock()
    {
        if(pendingResidentKnock==null)return;
        bool isSato=pendingResidentKnock==room201Door;
        if(!Near(pendingResidentKnock.transform.position,3.2f)||
            (isSato?Has("sato.done"):Has("call.done")||Has("yuri.missing")))
        {
            pendingResidentKnock=null;
            return;
        }
        if(!Ready)return;
        pendingResidentKnock=null;
        if(isSato)TalkSato();
        else TalkYuri();
    }

    void UpdateResidentialProgress()
    {
        if(ApartmentWorkReady&&!Has("board.altered")&&Ready)
        {
            Mark("board.altered");
            if(!Has("protection.sent"))
            {
                story.Send("Supervisor",OriginalProtection,messageId:ProtectionMessage);
                Mark("protection.sent");
            }
            story.Presentation.Objective("Return to the security office","Check the handover board on your way back.");
            story.SetManagementNotice("Residential rounds complete","Return to the security office and check the handover board.");
        }
        if(Has("board.altered")&&!Has("call.done")&&Ready)
        {
            if(Has("call.started")&&!story.Dialogue.Has("n4.call"))
                ReceiveCleaningRequest(answered:true);
            else if(InOffice&&!Has("call.started")&&(!Has("call.ringing")||telephone?.Ringing!=true))
            {
                if(!Has("board.noticed")){Mark("board.noticed");Say("board");quietUntil=Time.time+2;}
                else StartEvent("N4-16",RingMaintenanceCall());
            }
        }
        if(Has("call.done")&&!Has("yuri.missing")&&Ready&&Feet.y>11.2f&&Near(Room503,2.3f))
            OfferProtectionDecision();
        if((Has("cleaned")||Has("refused"))&&!Has("yuri.missing")&&Ready&&NearYurisRoom&&Time.time>=aftermathAt)
            StartEvent("N4-18",Disappear());
    }

    void CheckSupply()
    {
        OfficeInteractionAudio.Play(this,"Electrical Equipment Check",.6f,
            supply!=null?supply.position:Feet,maxDistance:8);
        Mark("supply.done");
        story.SetMaintenance("N4-SUPPLY","Incoming supply unstable");
        story.SetManagementNotice("Residential rounds","The stairwell, B1 maintenance and Room 402 keys are on the office key board.");
        GuideToLift();
        if(Ready)StartEvent("N4-06",Instability());
    }

    internal bool ShowLiftObjective()
    {
        if(alley||!Working||!EligibleForBlackout)return false;
        story.Presentation.Objective(LiftAssignment,LiftGuidance);
        return true;
    }

    void GuideToLift()
    {
        if(ShowLiftObjective())story.SetManagementNotice(LiftAssignment,LiftGuidance);
    }

    void TalkSato()
    {
        if(Ready&&sato!=null)StartEvent("N4-SATO",ResidentDoorway.Answer(room201Door,sato,SatoDoorConversation));
    }

    IEnumerator SatoDoorConversation()
    {
        Face(sato,Feet);
        yield return ResidentDoorway.Talk(story,"n4.sato",sato,()=>Mark("sato.talking"),()=>FinishWelfareCheck("sato.done"));
    }

    void TalkYuri()
    {
        if(Ready&&yuri!=null)StartEvent("N4-14",ResidentDoorway.Answer(room503Door,yuri,YuriDoorConversation));
    }

    IEnumerator YuriDoorConversation()
    {
        Stage="Talking to Yuri";
        Face(yuri,Feet);
        if(!Has("yuri.done"))
        {
            yield return ResidentDoorway.Talk(story,"n4.yuri",yuri,finished:()=>FinishWelfareCheck("yuri.done"));
            if(!Has("yuri.done"))yield break;
        }
        if(!Has("yuri.stay.finished"))
            yield return ResidentDoorway.Talk(story,"n4.stay",yuri,finished:()=>Mark("yuri.stay.finished"));
    }

    void FinishWelfareCheck(string id)
    {
        Mark(id);
        if(Done("welfare")&&!Has("protection.sent"))
        {
            story.Send("Supervisor",OriginalProtection,messageId:ProtectionMessage);
            Mark("protection.sent");
        }
    }

    IEnumerator RingMaintenanceCall()
    {
        Stage="02:13 · Incoming maintenance call";
        story.state.seconds=26*3600+13*60;
        Mark("call.ringing");
        telephone?.Ring();
        // Ignoring the call is a valid way to follow the handover rules.
        for(float seconds=0;seconds<14&&!Has("call.started");seconds+=Time.deltaTime)yield return null;
        if(Has("call.started"))yield break;
        telephone?.StopRinging();
        ReceiveCleaningRequest(answered:false);
    }

    void AnswerMaintenanceCall()
    {
        if(Has("call.started")||Has("call.done"))return;
        Stage="Instructions for 503";
        Mark("call.started");
        if(!story.PlayConversation("n4.call",null,()=>ReceiveCleaningRequest(answered:true)))
            ReceiveCleaningRequest(answered:true);
    }

    void ReceiveCleaningRequest(bool answered)
    {
        if(Has("call.done"))return;
        if(answered)Mark("call.answered");
        if(!Has("protection.sent"))
        {
            story.Send("Supervisor",OriginalProtection,messageId:ProtectionMessage);
            Mark("protection.sent");
        }
        story.EditMessage(ProtectionMessage,AlteredProtection);
        Mark("phone.changed");
        Mark("call.done");
        story.SetManagementNotice("Unconfirmed request · 503","Check on Yuri or report the suspicious request from the task on your phone.");
        story.Presentation.Notify("Apartment Management · Emergency cleaning request for Room 503");
        story.Presentation.Objective("Check on Yuri","Room 503 · 5F");
        StartCoroutine(VanishingYuriText());
    }

    IEnumerator VanishingYuriText()
    {
        yield return new WaitForSeconds(3);
        Mark("yuri.typing");
        yield return new WaitForSeconds(4);
        Mark("yuri.texted");
        story.Send("Yuri","Please don't let them in.",messageId:YuriMessage);
        yield return new WaitForSeconds(16);
        story.EditMessage(YuriMessage,null);
        Mark("yuri.text.gone");
    }

    IEnumerator SupervisorDenial()
    {
        Stage="Calling the supervisor";
        story.EditMessage(ProtectionMessage,OriginalProtection);
        if(Has("call.answered"))yield return Conversation("denial");
        else
        {
            yield return Spoken("Aki","Something happened in 503. Yuri's gone.",2.6f);
            yield return Spoken("Aki","I got a message about removing the salt and papers.",2.4f);
            yield return Spoken("Supervisor","What message? I only asked you to check the electrical equipment and the leak.",3.5f);
            yield return Spoken("Supervisor","Write down what happened. Don't go into that room again tonight.",3f);
        }
        story.AddRecord("Room 503 · Missing resident",Has("cleaned")?
            "Yuri could not be located after the unauthorized removal of the protective materials.":
            "Yuri could not be located. The guard declined the request before discovering the damaged materials.");
        Mark("denial.done");
        story.Presentation.Objective("File the incident report","Use the security office desk or the Apartment Management app.");
        story.SetManagementNotice("Incident report","File the incident at the desk or in Apartment Management.");
    }

    internal bool IncidentReportAvailable=>Working&&Has("denial.done")&&!Has("incident.filed");

    internal bool FileDisappearanceIncident()
    {
        if(!IncidentReportAvailable)return false;
        story.AddRecord("Incident report",Has("refused")?
            "Main power failed. I reported the request about 503 and left the protections alone. Yuri is missing.":
            "Main power failed. I acted on the request about 503. Yuri is missing.");
        Mark("incident.filed");
        story.Presentation.Notify("Incident recorded.");
        story.Presentation.Objective("Finish the shift","Return borrowed keys, record any visitor departures, and submit the shift report.");
        story.SetManagementNotice("Finish the shift","Return borrowed keys and record any remaining visitor departures before submitting your shift report.");
        return true;
    }

    void ShowResident(Transform resident)
    {
        if(resident==null)return;
        resident.gameObject.SetActive(true);
        Face(resident,Feet);
        NightTwoScene.PlayClip(resident.gameObject,"Idle");
    }

    Transform Resident(string resource,Vector3 point,float height)
    {
        var asset=NightTwoScene.ResidentAsset(resource);
        if(asset==null)return null;
        var instance=Instantiate(asset,transform);
        instance.name=resource+" · Night IV";
        instance.transform.position=point;
        if(resource=="Sato")SatoAppearance.Fit(instance,instance.transform);
        var bounds=VisualBounds(instance);
        if(resource!="Sato")instance.transform.localScale*=height/Mathf.Max(.1f,bounds.size.y);
        bounds=VisualBounds(instance);
        instance.transform.position+=point-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        DisableCollisions(instance);
        instance.SetActive(false);
        return instance.transform;
    }

    void AddRetryMarker(string id,Vector3 position,Vector3 angles)
    {
        var marker=Child("Retry · "+id,position);
        marker.transform.eulerAngles=angles;
        marker.AddComponent<NarrativeBinding>().id="n4.retry."+id;
    }

    NightTwoInteraction AddTarget(string prompt,Vector3 at,Vector3 size,Func<bool> available,Action action)
    {
        var target=Child(prompt,at);
        var box=target.AddComponent<BoxCollider>();
        box.size=size;
        var interaction=target.AddComponent<NightTwoInteraction>();
        interaction.Hitbox=box;
        interaction.Prompt=prompt;
        interaction.Available=available;
        interaction.Action=action;
        return interaction;
    }

    bool StartEvent(string id,IEnumerator routine)
    {
        if(sequence!=null)return false;
        EventId=id;
        Stage="Starting";
        sequence=StartCoroutine(RunEvent(routine));
        return true;
    }

    IEnumerator RunEvent(IEnumerator routine)
    {
        yield return null;
        yield return routine;
        sequence=null;
        Stage="Complete";
        quietUntil=Time.time+3.2f;
    }

    bool Arm(string rule)
    {
        Mark(rule+".arm");
        return story.ActiveRuleId=="n4."+rule;
    }

    void Breach(string rule)=>story.Publish(StoryEventKind.Interaction,"n4."+rule+".breach");
    void EndRule(string rule){Mark(rule+".end");Mark(rule+".done");}
    void Mark(string signal)=>story.Emit("n4."+signal);
    void Say(string id)=>story.PlayDialogue("n4."+id);
    void Talk(string id,Transform source,Action finished)=>story.PlayConversation("n4."+id,source,finished);
    IEnumerator Conversation(string id)
    {
        string dialogueId="n4."+id;
        if(!story.PlayDialogue(dialogueId))yield break;
        while(story.Dialogue.Has(dialogueId)&&!story.FatalSequenceActive)yield return null;
    }

    IEnumerator Spoken(string person,string line,float seconds)
    {
        story.Presentation.Say(person,line,seconds);
        yield return new WaitForSeconds(seconds+.15f);
    }

    static void Face(Transform item,Vector3 point)
    {
        Vector3 direction=Vector3.ProjectOnPlane(point-item.position,Vector3.up);
        if(direction.sqrMagnitude>.001f)item.rotation=Quaternion.LookRotation(direction);
    }

    T[] SceneComponents<T>() where T:Component=>FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None)
        .Where(item=>item.gameObject.scene==gameObject.scene).ToArray();
    GameObject Child(string label,Vector3 point)
    {
        var child=new GameObject(label);
        child.transform.SetParent(transform,false);
        child.transform.position=point;
        return child;
    }
    static Bounds VisualBounds(GameObject root)
    {
        var result=new Bounds(root.transform.position,Vector3.zero);
        bool first=true;
        foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if(first){result=renderer.bounds;first=false;}
            else result.Encapsulate(renderer.bounds);
        }
        return result;
    }
    static void DisableCollisions(GameObject root)
    {
        foreach(var collider in root.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        foreach(var body in root.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.detectCollisions=false;}
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if(telephone!=null){telephone.ChapterAnswer=null;telephone.StopRinging();}
        if(lift!=null&&lift.EmergencyHold)lift.ResumeAtNearestLanding();
        for(int i=undo.Count-1;i>=0;i--)undo[i]();
        undo.Clear();
    }
    void OnDestroy()
    {
        foreach(var material in materials)if(material!=null)Destroy(material);
    }
}
