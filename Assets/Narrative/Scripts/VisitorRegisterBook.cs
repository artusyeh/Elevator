using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class VisitorRegisterBook : MonoBehaviour,IInteractionTarget
{
    [Serializable]
    public sealed class Row
    {
        public TextMesh timeIn, visitor, destination, purpose, timeOut;
    }

    public OfficeDeskDuty duty;
    public Row[] liveRows;
    public AudioSource pen;
    public string InteractionPrompt
    {
        get
        {
            var story=StoryDirector.Active;
            if(duty.CanSignOut)return "Record departure";
            if(duty.CanSignIn)return "Register visitor";
            if(story?.CanFileDisappearanceIncident==true)return "File incident report";
            return story?.CurrentId=="report"?"Submit report":"Check visitor register";
        }
    }
    public float InteractionRange => 1.8f;
    Coroutine writing;
    string storyName,storyRoom,storyArrival,storyDeparture;
    internal bool StoryInkEnabled=>!string.IsNullOrEmpty(storyName);
    internal void SetStoryInk(string name,string room,string arrival,string departure)
    {
        storyName=name;storyRoom=room;storyArrival=arrival;storyDeparture=departure;
        Refresh(StoryDirector.Active?.state?.officeDesk?.signedIn);
    }

    public bool CanInteract(InteractionScanner scanner) => duty!=null&&StoryDirector.Active!=null&&!StoryDirector.Active.Opening;

    public void Interact(InteractionScanner scanner)
    {
        if(!CanInteract(scanner))return;
        var story=StoryDirector.Active;
        if(duty.CanSignOut)duty.SignOut();
        else if(duty.CanSignIn)duty.SignIn();
        else if(story.CanFileDisappearanceIncident)story.FileDisappearanceIncident();
        else if(story.CurrentId=="report")story.Presentation.Report();
        else Inspect();
    }

    void Inspect()
    {
        var story=StoryDirector.Active;
        if(story.Presentation.Reading)return;
        StoryDirector.BeforeRegisterInspection(this);
        var rows=new List<string>();
        var visits=story.state?.officeDesk?.signedIn;
        if(visits!=null)
            foreach(var visit in visits)
            {
                var departure=visit.left?$"Out {visit.departureTime}":"Still in the building";
                rows.Add($"{visit.arrivalTime}   {visit.name}\nRoom {visit.destination} · {visit.purpose}\n{departure}");
            }

        if(StoryInkEnabled)rows.Add($"{storyArrival}   {storyName}\nRoom {storyRoom}\n{storyDeparture}");
        var document=ScriptableObject.CreateInstance<NarrativeDocument>();
        document.documentId="visitor-register";
        document.title="Visitor register";
        document.body=rows.Count>0?string.Join("\n\n",rows):"No visitors signed in this shift.";
        document.previewEuler=new Vector3(-68,0,0);
        document.previewFraming=1.08f;
        story.Presentation.Inspect(document,transform);
        Destroy(document);
    }

    public void Refresh(IReadOnlyList<OfficeVisit> visits,bool animate=false)
    {
        if(writing!=null)StopCoroutine(writing);
        var changes=new List<(TextMesh field,string value)>();
        int count=visits?.Count??0;
        int first=Mathf.Max(0,count-liveRows.Length+(StoryInkEnabled?1:0));
        for(int i=0;i<liveRows.Length;i++)
        {
            var row=liveRows[i];
            if(StoryInkEnabled&&i==liveRows.Length-1)
            {
                Write(row.timeIn,storyArrival);Write(row.visitor,storyName);Write(row.destination,storyRoom);
                Write(row.purpose,"");Write(row.timeOut,storyDeparture);
                continue;
            }
            var visit=i+first<count?visits[i+first]:null;
            Write(row.timeIn,visit?.arrivalTime);
            Write(row.visitor,visit?.name);
            Write(row.destination,visit?.destination);
            Write(row.purpose,visit?.purpose);
            Write(row.timeOut,visit==null?null:visit.left?visit.departureTime:"In");
        }
        writing=changes.Count>0?StartCoroutine(WriteInk(changes)):null;

        void Write(TextMesh field,string value)
        {
            value=value??"";
            if(field.text==value)return;
            if(animate)changes.Add((field,value));
            else field.text=value;
        }
    }

    IEnumerator WriteInk(List<(TextMesh field,string value)> changes)
    {
        if(pen!=null&&pen.clip!=null)
        {
            NarrativeSfx.RouteIfSpatial(pen);
            pen.Play();
        }
        foreach(var (field,value) in changes)
        {
            field.text="";
            for(int i=1;i<=value.Length;i++)
            {
                field.text=value.Substring(0,i);
                yield return new WaitForSeconds(.022f);
            }
        }
        writing=null;
    }
}
