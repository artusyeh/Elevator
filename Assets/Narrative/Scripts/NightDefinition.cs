using System;
using System.Globalization;
using UnityEngine;

public enum NarrativeActionKind { Message,Subtitle,SetTime,TaskStatus,MaintenanceStatus,Record,SetFlag,SetCircuit,LightingMood,DoorLock,DoorOpen,Elevator,CctvChannel,MoveActor,Sound,SetActive,LightIntensity,Weather,InvokeBinding,Sequence,Battery,AdvanceTime,Animation,RestrictPlayer,Scene,Fade,PhoneCall,CameraFault,LightFault,RingTelephone,SeatLock,ElevatorDoors,CloseFloorDoors,ManagementNotice,Dialogue }
[Serializable]public class NarrativeAction
{
    public NarrativeActionKind kind;
    public string target;
    public string completionId;
    [TextArea(2,6)]public string text;
    public float number;
    public bool value;
    public PowerCircuit circuit;
    public AudioClip audio;
    public NarrativeSequence sequence;
}
[Serializable]public class NarrativeBeat
{
    public string id,title;
    [TextArea]public string objective,guidance,supervisorMessage,protagonistDialogue;
    public string nextStepId;
    public StoryCondition[] conditions=new StoryCondition[0];
    [Min(0)]public float completionPause;
    [Tooltip("Keeps this step active at the end of a partially authored night.")]
    public bool holdForContinuation;
    public bool checkpointOnBegin=true,checkpointOnComplete=true;
    public NarrativeSequence scriptedSequence;
    public string scene="Apartment";
    public string spawnBinding;
    public string[] waitForSignals=new string[0];
    public bool freshSignals;
    public NarrativeAction[] enter=new NarrativeAction[0],exit=new NarrativeAction[0];
}
[Serializable]public class PhoneStoryMessage
{
    public string contact="Supervisor",time,body;
    public string id;
    public bool outgoing,read;
}
[CreateAssetMenu(menuName="Narrative/Night Definition")]
public sealed class NightDefinition : ScriptableObject
{
    public const string WorkCompleteSignal="work.complete";
    public static readonly DateTime CampaignStart = new DateTime(2017, 11, 13);
    [Range(1,7)]public int nightNumber=1;
    public string title="The New Hire";
    public string protagonist="Aki Mori";
    [Tooltip("Optional start date (yyyy-MM-dd). Blank dates use consecutive campaign nights.")]
    public string date;
    public DateTime CalendarDate => string.IsNullOrWhiteSpace(date)
        ? CampaignStart.AddDays(nightNumber - 1)
        : DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    public float startSeconds=21*3600+50*60;
    [Range(0,100)]public float startingBattery=100;
    [TextArea]public string[] openingLines;
    [Min(.1f)]public float openingLineSeconds=3.1f,fadeSeconds=1.4f;
    public PhoneStoryMessage[] history;
    public PhoneStoryMessage[] closingMessages=Array.Empty<PhoneStoryMessage>();
    public string approachSignal="approach.apartment";
    public PhoneStoryMessage[] approachMessages=new PhoneStoryMessage[0];
    public PhoneManagementData management;
    public DialogueLibrary dialogue;
    public DailyEnvironmentProfile environment;
    public string workBeatId;
    public WorkEncounter[] workEncounters=Array.Empty<WorkEncounter>();
    public bool unattendedOfficeLift;
    public HorrorProfile horror;
    [Header("Close-range scares")]
    [Tooltip("Use -1 to keep this night's campaign default. Zero disables these scares.")]
    [Min(-1)]public int closeScareBudget=-1;
    [Tooltip("Use -1 to keep this night's campaign default.")]
    [Range(-1,1)]public float closeScareChance=-1;
    [Tooltip("Minimum and maximum seconds between scares. Leave at zero for the campaign defaults.")]
    public Vector2 closeScareCooldown;
    [Header("Building Services dashboard")]
    public string shiftLabel="Overnight security";
    public string staffPortalName="Aoba Property Management";
    public string managementNoticeTitle="Shift handover";
    [TextArea(2,4)]public string managementNotice="Keep shared passageways clear. Record unresolved faults before signing out and return borrowed keys to the office.";
    public NarrativeBeat[] beats;
}
