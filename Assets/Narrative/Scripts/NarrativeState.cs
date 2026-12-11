using System;
using System.Collections.Generic;
using UnityEngine;
[Serializable]public class NarrativeValue{public string id,value;}
[Serializable]public class NarrativeWorldValue{public string binding;public NarrativeActionKind kind;public string text;public float number;public bool value;}
[Serializable]public class NarrativeDoorState{public string binding;public bool locked,open;}
[Serializable]public class NarrativeActorState{public string binding;public Vector3 position;public int waypoint;public bool walking;}
[Serializable]public class HorrorObjectState{public string binding;public bool active,locked,open,gateLocked,gateOpen;public Vector3 position;public Quaternion rotation;}
[Serializable]public class RetryDoorState{public string kind,name;public Vector3 position;public bool locked,open;}
[Serializable]public class RetryPatrolState
{
    public int floor,waypoint,mode;
    public Vector3 position,forward,lastKnown;
    public float remaining,pause;
}
[Serializable]public class NightState
{
    public int version=3,night=1,index,highestCompletedNight;
    public string stepId;
    public float seconds,beatSeconds,battery=100;
    [Range(0,100)] public float corruption;
    public float completionPauseElapsed;
    public bool completed,mainPower=true;
    public bool hasManagementNotice;
    public string managementNoticeTitle,managementNotice;
    public int elevatorFloor=1;
    public float retryElevatorDoors=-1;
    public bool playerInElevator;
    public Vector3 playerCabinLocal;
    public string scene="Alley",report="",dockId;
    public Vector3 playerPosition,playerRotation,eyeRotation;
    public List<string> signals=new List<string>(),keys=new List<string>();
    public List<string> stepSignals=new List<string>(),completedSteps=new List<string>();
    public List<string> heardDialogue=new List<string>();
    public List<string> previousReportRequests=new List<string>();
    public OfficeDeskState officeDesk=new OfficeDeskState();
    public List<string> workChecks=new List<string>(),pendingWorkEncounters=new List<string>(),completedWorkEncounters=new List<string>();
    public List<NarrativeValue> tasks=new List<NarrativeValue>(),requests=new List<NarrativeValue>(),circuits=new List<NarrativeValue>(),cctv=new List<NarrativeValue>();
    public List<PhoneStoryMessage> messages=new List<PhoneStoryMessage>();
    public List<PhoneManagementData.Record> records=new List<PhoneManagementData.Record>();
    public List<NarrativeWorldValue> world=new List<NarrativeWorldValue>();
    public List<NarrativeDoorState> doors=new List<NarrativeDoorState>();
    public List<NarrativeActorState> actors=new List<NarrativeActorState>();
    public List<HorrorObjectState> horrorObjects=new List<HorrorObjectState>();
    public bool horrorLighting, captureHorrorLighting;
    public List<RetryDoorState> retryDoors=new List<RetryDoorState>();
    public RetryPatrolState retryPatrol;
    public PhoneApplications.Page retryPhonePage;
    public bool retryFlashlight;
    public bool validateRetryArrival;
}
