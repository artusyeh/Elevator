using UnityEngine;

internal sealed class ElevatorRuleTurns
{
    readonly int turns;
    readonly bool stillAlternative;
    bool measuring;
    float lastYaw, signedTurn, referenceYaw, stillTime;
    internal bool Complete => stillAlternative ? stillTime>=6f : Mathf.Abs(signedTurn)>=turns*360f-24f;

    internal ElevatorRuleTurns(int turns,bool stillAlternative)
    {
        this.turns=turns;
        this.stillAlternative=stillAlternative;
    }

    internal void Observe(Vector3 forward,float seconds,bool active)
    {
        var level=Vector3.ProjectOnPlane(forward,Vector3.up);
        if(!active||level.sqrMagnitude<.04f){measuring=false;stillTime=0;return;}
        float yaw=Mathf.Atan2(level.x,level.z)*Mathf.Rad2Deg;
        if(!measuring)
        {
            measuring=true;
            lastYaw=referenceYaw=yaw;
            return;
        }
        float delta=Mathf.DeltaAngle(lastYaw,yaw);
        lastYaw=yaw;
        // A discontinuous camera change cannot complete a turn.
        if(Mathf.Abs(delta)>100){referenceYaw=yaw;stillTime=0;return;}
        signedTurn+=delta;
        if(Mathf.Abs(Mathf.DeltaAngle(referenceYaw,yaw))<=14)stillTime+=seconds;
        else {referenceYaw=yaw;stillTime=0;}
    }
}

internal sealed class EarlyElevatorRules
{
    ElevatorController lift;
    ElevatorRuleTurns turns;
    string retry;
    bool selected;
    float elapsed;

    internal void Tick(StoryDirector story,float dt)
    {
        var player=InteractionScanner.Active;
        if(player==null||player.gameObject.scene.name!="Apartment"||story.Opening||GameTransitions.Busy||
            !story.Running||dt<=0)return;
        string completed=$"n{story.state.night}.rotation.ended";
        if(lift==null)
        {
            if(!story.Working||story.Has(completed)||story.RuleEncounterActive||story.Dialogue.HasMandatory||
                player.phoneOpen||player.documentOpen||player.cutscenePlaying)return;
            var car=story.Binding("lift")?.elevator;
            if(car==null||!car.CanInterruptOccupiedTrip||!car.IsInside(player.transform))return;
            retry=story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),"Before the elevator stopped");
            elapsed=0;
            selected=false;
            turns=new ElevatorRuleTurns(3,GameOptions.Current.avoidRequiredSpins);
            lift=car;
            car.HoldForPowerFailure();
            car.EmergencyFloorPressed=_=>selected=true;
            PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle,PlayerFearAudio.Context.Elevator);
            return;
        }
        bool active=!player.phoneOpen&&!player.documentOpen&&!player.menuOpen;
        if(active)elapsed+=dt;
        turns.Observe(player.eyes.transform.forward,dt,active&&selected);
        if(!lift.IsInside(player.transform)||elapsed>=22f)
        {
            story.LethalViolation("E03",retry);
            return;
        }
        if(!turns.Complete)return;
        lift.ResumeAtNearestLanding();
        lift=null;
        story.Emit(completed);
    }
}
