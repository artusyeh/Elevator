using UnityEngine;

internal sealed class OfficeLiftEncounter
{
    internal const string StartedSignal = "office.lift.started";
    enum Phase { Waiting, SendingUp, Returning, Showing, Finished }

    readonly StoryDirector story;
    NightState night;
    Phase phase;
    float elapsed;
    bool reacted;
    string retryPoint;
    internal bool InProgress => phase==Phase.SendingUp||phase==Phase.Returning||phase==Phase.Showing;
    internal bool Finished => phase==Phase.Finished;
    internal string Stage => phase switch{Phase.SendingUp=>"Elevator leaving 1F",Phase.Returning=>"Elevator returning",
        Phase.Showing=>"Doors open on an empty cabin",Phase.Finished=>"Complete",_=>"Waiting near the security office"};

    public OfficeLiftEncounter(StoryDirector story) => this.story = story;

    public void Tick(float seconds, bool otherEncounterActive)
    {
        if (!story.Running || story.Opening || !story.definition.unattendedOfficeLift ||
            GameTransitions.Busy || GameShell.Paused || seconds <= 0) return;
        if (night != story.state)
        {
            night = story.state;
            phase = story.Has(StartedSignal) ? Phase.Finished : Phase.Waiting;
            elapsed = 0;
            reacted = false;
            retryPoint=null;
        }
        if (phase == Phase.Finished || !night.completedSteps.Contains(story.definition.workBeatId)) return;
        var lift = story.Binding("lift")?.elevator;
        if (lift == null) return;

        var player = InteractionScanner.Active;
        if (phase == Phase.Waiting)
        {
            var office = story.Binding("office.zone")?.GetComponent<BoxCollider>();
            if (otherEncounterActive || player == null || office == null ||
                office.bounds.SqrDistance(player.transform.position + Vector3.up * .5f) > 1.44f ||
                !LiftAvailable(lift))
            {
                elapsed = 0;
                return;
            }
            if ((elapsed += seconds) < 2.25f) return;
            if(night.night==1)retryPoint=story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),"Before the abnormal elevator arrival");
            night.signals.Add(StartedSignal);
            story.SaveCheckpoint();
            // When the cabin is downstairs, send it up first so the return still has a real arrival.
            if (lift.currentFloor == 1) Request(lift, 2, Phase.SendingUp);
            else Request(lift, 1, Phase.Returning);
            return;
        }

        elapsed += seconds;
        if (!lift.HasPower || elapsed > 35f)
        {
            phase = Phase.Finished;
            return;
        }
        switch (phase)
        {
            case Phase.SendingUp:
                if (!lift.DoorsReady(2)) break;
                if (LiftAvailable(lift)) Request(lift, 1, Phase.Returning);
                else phase = Phase.Finished;
                break;
            case Phase.Returning:
                if (lift.Moving||lift.currentFloor!=1||lift.DoorAmount<.08f) break;
                phase = Phase.Showing;
                elapsed = 0;
                break;
            case Phase.Showing:
                if(night.night==1&&player!=null&&!lift.Moving&&lift.currentFloor==1&&lift.IsInside(player.transform))
                {
                    phase=Phase.Finished;
                    story.LethalViolation("E01",retryPoint);
                    break;
                }
                if (elapsed >= 5f || lift.Moving||lift.DoorAmount<.02f)
                {
                    if (lift.DoorsReady(1) && LiftAvailable(lift)) lift.CloseDoors();
                    phase = Phase.Finished;
                    break;
                }
                if (!reacted && !otherEncounterActive && CanSeeCabin(player, lift))
                    reacted = story.PlayDialogue("elevator.empty");
                break;
        }
    }

    static bool LiftAvailable(ElevatorController lift) =>
        lift.CanStartUnattendedTrip() && lift.GetComponent<ElevatorPassengerService>()?.HasTrips != true;

    static bool CanSeeCabin(InteractionScanner player, ElevatorController lift) =>
        player != null && player.eyes != null && player.eyes == Camera.main &&
        !player.documentOpen && !player.phoneOpen && !player.cutscenePlaying && !player.menuOpen &&
        DeskNpcEncounter.CanSee(player.eyes, lift.cabin.TransformPoint(new Vector3(0, 0, 1.05f)));

    void Request(ElevatorController lift, int floor, Phase next)
    {
        lift.RequestFloor(floor);
        phase = next;
        elapsed = 0;
    }
}
