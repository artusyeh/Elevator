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
