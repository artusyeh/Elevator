using System;
using UnityEngine;
[CreateAssetMenu(menuName="Phone/Management Data")]
public sealed class PhoneManagementData : ScriptableObject
{
    public enum TaskStatus { Assigned,InProgress,Completed,Pending,Reported }
    [Serializable]public class Assignment
    {
        public string id,time,title,location;
        [TextArea]public string description;
        public TaskStatus status;
        public string reportReference;
        public string reportSource;
        public bool requiredForCloseout;
        public bool checksInAnyOrder;
        public string revealSignal;
        public string[] prerequisiteTasks=Array.Empty<string>();
        public string[] requiredItems=Array.Empty<string>();
        public WorkRequirement[] requirements=Array.Empty<WorkRequirement>();
        public TaskStatus completionStatus=TaskStatus.Completed;
        public NarrativeAction[] onCompletion=Array.Empty<NarrativeAction>();
    }
    [Serializable]public class Request
    {
        public string reference,time,location,title,status;
        public bool postedAtHandover;
        [TextArea]public string description;
    }
    [Serializable]public class Record{public string time,title,location;[TextArea]public string description;}
    public Assignment[] assignments;
    public Request[] requests;
    public Record[] records;
}
