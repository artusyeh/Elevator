using System;
using System.Collections.Generic;

public enum OfficeVisitorKind { Delivery, Courier, Guest, NightMaintenance, Resident }

[Serializable]
public sealed class OfficeVisit
{
    public string id, name, destination, purpose, arrivalTime, departureTime;
    public OfficeVisitorKind kind;
    public bool answered, left;

    public bool RequiresSignIn => kind==OfficeVisitorKind.Delivery || kind==OfficeVisitorKind.Courier ||
        kind==OfficeVisitorKind.Guest || kind==OfficeVisitorKind.NightMaintenance;
}

[Serializable]
public sealed class OfficeDeskState
{
    public bool radioOn;
    public int radioChannel, radioVolume=2;
    public int lastVisitMinute=-1;
    public OfficeVisit waiting;
    public List<OfficeVisit> signedIn=new List<OfficeVisit>();
    public List<string> handled=new List<string>();
    public string queuedEncounter;
    public string returningVisit;
    public OfficeNpcProgress encounter;
    public bool VisitorNeedsRegister => waiting?.RequiresSignIn==true ||
        queuedEncounter=="ito" || encounter?.id=="ito" ||
        signedIn.Exists(visit=>visit.RequiresSignIn&&!visit.left);
}

[Serializable]
public sealed class OfficeNpcProgress
{
    public string id;
    public OfficeNpcPhase phase;
    public int waypoint;
    public int floor=1;
    public UnityEngine.Vector3 position;
    public float yaw;
    public bool conversationFinished;
    public bool finalConversationFinished;
}

public enum OfficeNpcPhase { Entering, Attention, Waiting, ToElevator, AtElevator, Leaving, ToRoom, AtRoom, GoingInside, ReturningToLift, ReturningToDesk, AtDesk, WaitingForPower, ExitingHome }
