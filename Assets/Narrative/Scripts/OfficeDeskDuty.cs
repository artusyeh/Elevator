using System;
using System.Globalization;
using UnityEngine;

public sealed class OfficeDeskDuty : MonoBehaviour
{
    public VisitorRegisterBook register;
    public AudioSource bell;
    public Transform futureEntranceBuffer, visitorWindowMark;
    public OfficeVisit demoDelivery, demoResident;
    OfficeDeskState boundState;
    public Func<OfficeVisit,bool> BeginConversation;
    bool talking;

    StoryDirector Story => StoryDirector.Active;
    OfficeDeskState State => Story?.state?.officeDesk;
    public OfficeVisit Waiting => !string.IsNullOrEmpty(State?.waiting?.id)?State.waiting:null;
    public bool CanAnswer => WorkingHere && Story.OfficeEncounterAvailable && Waiting!=null&&!Waiting.answered&&!talking;
    public bool CanSignIn => WorkingHere && Story.OfficeEncounterAvailable && Waiting!=null&&Waiting.answered&&Waiting.RequiresSignIn;
    public bool CanSignOut => !string.IsNullOrEmpty(State?.returningVisit)&&
        (WorkingHere&&Story.OfficeEncounterAvailable||Story!=null&&Story.AcceptsVisitorHandover&&
            (Story.CurrentId is "return" or "closeout" or "report")&&AtOfficeDesk);
    bool WorkingHere => Story!=null&&Story.WorkInteractionsAvailable&&AtOfficeDesk;
    bool AtOfficeDesk
    {
        get
        {
            if(Story.IsInArea("office.zone"))return true;
            var player=InteractionScanner.Active;
            var zone=Story.Binding("office.zone")?.GetComponent<BoxCollider>();
            // A seated controller's origin is below the floor. Report submission
            // already uses the body centre; reception must recognize it too.
            return player!=null&&zone!=null&&zone.bounds.Contains(player.transform.position+Vector3.up*.5f);
        }
    }
    public bool CanAcceptArrival => Story?.OfficeEncounterAvailable==true&&Waiting==null;

    void Update()
    {
        if(State!=boundState)
        {
            boundState=State;
            talking=false;
            register.Refresh(boundState?.signedIn);
        }
        if(Story?.FatalSequenceActive==true)return;
        if(talking&&Story?.Dialogue.HasAny==false)talking=false;
        var returning=string.IsNullOrEmpty(State?.returningVisit)?null:State.signedIn.Find(row=>row.id==State.returningVisit);
        var receptionText=returning!=null&&!returning.left?returning.name+" is back at reception to sign out.":
            Waiting!=null?"Someone's waiting at the security office window.":null;
        Story?.Presentation.SetReceptionAlert(Story.OfficeEncounterAvailable&&!Story.IsInArea("office.zone")?receptionText:null);
    }

    void OnDisable(){if(Story!=null&&Story.Presentation!=null)Story.Presentation.SetReceptionAlert(null);}

    // Authored events and a future actor can use the same entry point.
    public bool Arrive(OfficeVisit scenario,bool ring=true)
    {
        if(Story?.WorkInteractionsAvailable!=true||State==null||scenario==null||string.IsNullOrWhiteSpace(scenario.id)||
            Waiting!=null||State.handled.Contains(scenario.id))return false;
        State.waiting=new OfficeVisit
        {
            id=scenario.id,kind=scenario.kind,name=scenario.name,destination=scenario.destination,purpose=scenario.purpose,
            arrivalTime=VisitTime(scenario.arrivalTime),
            departureTime=scenario.departureTime
        };
        if(ring)
        {
            Ring();
            if(WorkingHere&&scenario.RequiresSignIn)Story.PlayDialogue("reception.bell");
        }
        Commit("reception.arrived",scenario.id);
        return true;
    }

    public void Ring()
    {
        if(bell!=null&&bell.clip!=null){NarrativeSfx.RouteIfSpatial(bell);bell.PlayOneShot(bell.clip);}
    }

    public void Answer()
    {
        if(!CanAnswer)return;
        var visit=Waiting;
        if(BeginConversation?.Invoke(visit)==true){talking=true;return;}
        if(visit.RequiresSignIn)
            Story.PlayLegacyDialogue(visit.name,visit.purpose+" for "+visit.destination+".",3);
        else Story.PlayLegacyDialogue(visit.name,visit.purpose,3);
        FinishAnswer(visit);
    }

    public void FinishAnswer(OfficeVisit visit)
    {
        talking=false;
        if(visit!=Waiting)return;
        visit.answered=true;
        if(!visit.RequiresSignIn)
        {
            State.handled.Add(visit.id);
            State.waiting=null;
        }
        else Story.PlayDialogue("reception.register");
        Commit("reception.answered",visit.id);
    }

    public void SignIn()
    {
        if(!CanSignIn)return;
        var visit=Waiting;
        State.signedIn.Add(visit);
        State.handled.Add(visit.id);
        State.waiting=null;
        register.Refresh(State.signedIn,true);
        Commit("reception.signed-in",visit.id);
    }
    public bool OfferSignOut(string id)
    {
        if(State?.signedIn.Exists(visit=>visit.id==id&&!visit.left)!=true)return false;
        State.returningVisit=id;
        Commit("reception.back-at-desk",id);
        return true;
    }
    public void SignOut(){if(CanSignOut)Depart(State.returningVisit);}

    public bool Depart(string id)
    {
        if(Story?.Running!=true||string.IsNullOrEmpty(id)||State==null)return false;
        if(Waiting?.id==id)
        {
            State.handled.Add(id);
            State.waiting=null;
        }
        else
        {
            var visit=State.signedIn.Find(entry=>entry.id==id);
            if(visit==null||visit.left)return false;
            visit.left=true;
            visit.departureTime=VisitTime(visit.departureTime);
            register.Refresh(State.signedIn,WorkingHere);
        }
        if(State.returningVisit==id)State.returningVisit=null;
        Commit("reception.departed",id);
        return true;
    }

    void Commit(string signal,string id)
    {
        Story.Publish(StoryEventKind.Signal,signal,id);
        Story.SaveCheckpoint();
    }

    string VisitTime(string authored)
    {
        int current=Mathf.FloorToInt(Story.state.seconds/60);
        if(TimeSpan.TryParseExact(authored,@"hh\:mm",CultureInfo.InvariantCulture,out var hour))
        {
            int minute=current/1440*1440+(int)hour.TotalMinutes;
            if(hour.Hours<6&&current%1440>=18*60)minute+=1440;
            current=Mathf.Max(current,minute);
        }
        State.lastVisitMinute=Mathf.Max(current,State.lastVisitMinute+1);
        Story.state.seconds=Mathf.Max(Story.state.seconds,State.lastVisitMinute*60);
        return Story.ClockText;
    }
}
