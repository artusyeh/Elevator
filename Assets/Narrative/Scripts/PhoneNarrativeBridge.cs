using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public sealed class PhoneNarrativeBridge : MonoBehaviour
{
    public RectTransform taskContent,maintenanceContent,recordsContent,messageContent;
    public PhoneStoryRow taskTemplate,requestTemplate,recordTemplate;
    public GameObject incomingTemplate,outgoingTemplate,dateTemplate;
    public GameObject messageScroll,reportForm,beginButton,reportButton;
    public InputField reportInput;
    public GameObject[] legacyMessages,unreadBadges;
    public Text[] contactNames,contactPreviews,contactTimes,unreadCounts;
    public Text dashboardNight,dashboardStatus,dashboardNoticeTitle,dashboardNoticeBody,dashboardFooter;
    PhoneApplications apps;
    PhoneControls controls;
    PhoneManagement manager;
    int taskCount=-1,recordCount=-1;
    PhoneStoryMessage[] renderedMessages;
    PhoneStoryMessage firstUnreadMessage;
    PhoneManagementData lastTaskData;
    string taskMembership,requestMembership;
    int rulesChapter;
    readonly System.Collections.Generic.List<GameObject> nightRuleRows=new();
    PhoneManagementData.Request transientRequest;
    string currentContact="Supervisor";
    float readingTime;
    bool refreshing;
    GameObject yuriRow;
    Text yuriPreview,yuriTime,yuriUnread;
    GameObject yuriBadge;
    bool renderedTyping;
    public bool StoryActive=>StoryDirector.Active!=null&&StoryDirector.Active.state!=null;
    void Awake()
    {
        apps=GetComponent<PhoneApplications>();controls=GetComponent<PhoneControls>();manager=GetComponent<PhoneManagement>();
    }
    void OnEnable(){StoryDirector.Changed+=Refresh;}
    void OnDisable(){StoryDirector.Changed-=Refresh;}
    void Start(){Refresh();}
    public static string Contact(int index)=>index==3?"Yuri":index==1?"Landlord":index==2?"Maintenance":"Supervisor";
    public void Refresh()
    {
        if(!StoryActive||apps==null)return;
        RefreshManagement();var director=StoryDirector.Active;
        RefreshRegulations(director.state.night);
        RefreshYuriContact(director);
        if(dashboardNight!=null)dashboardNight.text="Night "+director.state.night.ToString("00")+" · "+director.definition.shiftLabel;
        if(dashboardStatus!=null)dashboardStatus.text=director.ShiftStatus;
        if(dashboardNoticeTitle!=null)dashboardNoticeTitle.text=director.ManagementNoticeTitle;
        if(dashboardNoticeBody!=null)
        {
            string closeout=director.NightTwoReportStatusAvailable||
                director.CurrentId is "return" or "returnkey" or "closeout" or "report" or "leave"?
                director.ShiftCloseoutBlocker():null;
            dashboardNoticeBody.text=closeout??director.ManagementNotice;
        }
        if(dashboardFooter!=null)dashboardFooter.text=director.definition.staffPortalName+" · Staff portal";
        if(controls!=null&&controls.IsOpen&&apps.CurrentPage==PhoneApplications.Page.Conversation)RenderMessages(director);
        for(int i=0;i<contactNames.Length;i++)
        {
            string contact=Contact(i);var messages=director.state.messages.Where(m=>m.contact==contact).ToArray();var last=messages.LastOrDefault();int unread=messages.Count(m=>!m.outgoing&&!m.read);
            contactNames[i].text=contact;contactPreviews[i].text=last==null?"No messages":last.body.Length>50?last.body.Substring(0,47)+"…":last.body;
            contactTimes[i].text=last==null?"":last.time.Substring(Math.Max(0,last.time.Length-5));unreadBadges[i].SetActive(unread>0);unreadCounts[i].text=unread.ToString();
        }
    }
    void RefreshYuriContact(StoryDirector director)
    {
        bool available=director.state.night==4&&director.Has("n4.yuri.done");
        if(!available){if(yuriRow!=null)yuriRow.SetActive(false);return;}
        if(yuriRow==null)
        {
            var original=contactNames[contactNames.Length-1].transform.parent;
            yuriRow=Instantiate(original.gameObject,original.parent);
            yuriRow.name="Yuri conversation";
            var row=(RectTransform)yuriRow.transform;
            var source=(RectTransform)original;
            row.anchoredPosition=source.anchoredPosition-Vector2.up*(source.rect.height+16);
            yuriRow.GetComponent<PhoneNavigationButton>().index=3;
            row.Find("Contact").GetComponent<Text>().text="Yuri";
            yuriPreview=row.Find("Preview").GetComponent<Text>();
            yuriTime=row.Find("Time").GetComponent<Text>();
            yuriBadge=row.Find("Unread").gameObject;
            yuriUnread=yuriBadge.transform.Find("Count").GetComponent<Text>();
        }
        yuriRow.SetActive(true);
        var messages=director.state.messages.Where(message=>message.contact=="Yuri").ToArray();
        var last=messages.LastOrDefault();
        int unread=messages.Count(message=>!message.outgoing&&!message.read);
        yuriPreview.text=YuriTyping(director)?"typing…":last?.body??"No messages";
        yuriTime.text=last==null?"":last.time.Substring(Math.Max(0,last.time.Length-5));
        yuriBadge.SetActive(unread>0);
        yuriUnread.text=unread.ToString();
    }
    static bool YuriTyping(StoryDirector director)=>director.Has("n4.yuri.typing")&&!director.Has("n4.yuri.texted");
    void RefreshRegulations(int night)
    {
        if(rulesChapter==night)return;
        rulesChapter=night;
        var page=Array.Find(apps.pages,p=>p.page==PhoneApplications.Page.Regulations);
        var scroll=page.root!=null?page.root.GetComponentInChildren<ScrollRect>(true):null;
        if(scroll==null||scroll.content==null)return;
        var content=scroll.content;
        foreach(var old in nightRuleRows){old.SetActive(false);Destroy(old);}
        nightRuleRows.Clear();
        var children=content.Cast<RectTransform>().ToArray();
        var title=children.FirstOrDefault(row=>row.name=="Rule Title");
        var body=children.FirstOrDefault(row=>row.name=="Rule Text");
        var divider=children.FirstOrDefault(row=>row.name=="Divider");
        if(title==null||body==null)return;
        foreach(var row in children)
            if(row.name is "Rule Title" or "Rule Text" or "Divider")row.gameObject.SetActive(false);
        var rules=NightRegulations.For(night);
        const float rowHeight=300;
        for(int i=0;i<rules.Length;i++)
        {
            float offset=i*rowHeight;
            AddRow(title,$"{i+1:00}  {rules[i].title}",offset);
            AddRow(body,rules[i].text,offset);
            if(divider!=null)AddRow(divider,null,offset);
        }
        content.sizeDelta=new Vector2(content.sizeDelta.x,rules.Length*rowHeight+20);

        void AddRow(RectTransform template,string value,float offset)
        {
            var row=Instantiate(template,content,false);
            row.name="Night-specific rule";
            row.anchoredPosition=template.anchoredPosition-Vector2.up*offset;
            if(value!=null)row.GetComponent<Text>().text=value;
            row.gameObject.SetActive(true);
            nightRuleRows.Add(row.gameObject);
        }
    }
    static void Clear(Transform content){foreach(Transform child in content){child.gameObject.SetActive(false);Destroy(child.gameObject);}}
    PhoneStoryRow Row(PhoneStoryRow template,RectTransform parent,float at,int index)
    {
        var row=Instantiate(template,parent,false);row.gameObject.SetActive(true);var rt=(RectTransform)row.transform;rt.anchorMin=rt.anchorMax=new Vector2(.5f,1);rt.anchoredPosition=new Vector2(0,at);var nav=row.GetComponent<PhoneNavigationButton>();if(nav!=null)nav.index=index;return row;
    }
    public void RefreshManagement()
    {
        if(!StoryActive||refreshing||manager==null)return;refreshing=true;
        try
        {
            var director=StoryDirector.Active;var data=director.definition.management;manager.data=data;
            bool nightChanged=lastTaskData!=data;
            var evidence=MaintenancePhotography.Pending(director).Select(item=>item.Task).ToHashSet();
            var tasks=data.assignments.Select((task,index)=>(task,index))
                .Where(entry=>NarrativeWork.Revealed(director.state,entry.task)&&
                    (!NarrativeWork.Finished(director.state,entry.task.id)||evidence.Contains(entry.task.id))).ToArray();
            string membership=string.Join("|",tasks.Select(entry=>entry.index));
            if(nightChanged||taskMembership!=membership)
            {
                lastTaskData=data;taskMembership=membership;Clear(taskContent);taskCount=tasks.Length;manager.taskStatuses=new Text[data.assignments.Length];taskContent.sizeDelta=new Vector2(720,taskCount*230+25);
                for(int i=0;i<taskCount;i++){var (task,index)=tasks[i];var row=Row(taskTemplate,taskContent,-110-i*230,index);row.name="Assignment · "+task.id;row.time.gameObject.SetActive(false);row.title.text=task.title;row.location.text=task.location;manager.taskStatuses[index]=row.status;}
            }
            foreach(var (task,index) in tasks)manager.taskStatuses[index].text=
                evidence.Contains(task.id)?"Photo needed":
                PhoneManagement.StatusLabel(manager.GetTaskStatus(task.id));
            manager.RefreshOpenTask();
            var ordinaryRequests=data.requests.Where(r=>r.postedAtHandover||director.state.requests.Any(s=>s.id==r.reference));
            var requests=transientRequest!=null?ordinaryRequests.Prepend(transientRequest).ToArray():ordinaryRequests.ToArray();
            string requestIds=string.Join("|",requests.Select(item=>item.reference));
            if(nightChanged||requestMembership!=requestIds)
            {
                Clear(maintenanceContent);requestMembership=requestIds;maintenanceContent.sizeDelta=new Vector2(720,Mathf.Max(940,requests.Length*305+25));
                for(int i=0;i<requests.Length;i++)
                {
                    var item=requests[i];
                    var row=Row(requestTemplate,maintenanceContent,-150-i*305,i);
                    row.name=item.reference;row.time.text=string.IsNullOrEmpty(item.time)?item.reference:item.reference+"  ·  "+item.time;
                    row.title.text=item.title;row.location.text=item.location;row.body.text=item.description;
                    if(item.reference=="N3-ERR")
                    {
                        var navigation=row.GetComponent<PhoneNavigationButton>();
                        navigation.action=PhoneNavigationButton.Action.RecordDiscrepancy;
                    }
                    if(item!=transientRequest)continue;
                    row.GetComponent<PhoneNavigationButton>().action=PhoneNavigationButton.Action.OpenTransientRequest;
                    row.GetComponent<PhoneIcon>().raycastTarget=true;
                }
            }
            foreach(var row in maintenanceContent.GetComponentsInChildren<PhoneStoryRow>())
            {
                var request=Array.Find(requests,item=>item.reference==row.name);
                if(request!=null)row.status.text=StoryDirector.Value(director.state.requests,row.name,request.status);
            }
            if(recordCount!=director.state.records.Count)
            {
                Clear(recordsContent);recordCount=director.state.records.Count;recordsContent.sizeDelta=new Vector2(720,Mathf.Max(940,recordCount*275+25));
                for(int i=0;i<recordCount;i++){var item=director.state.records[i];var row=Row(recordTemplate,recordsContent,-135-i*275,i);row.time.text=item.time+"  ·  "+item.location;row.title.text=item.title;row.body.text=item.description.Length>140?item.description.Substring(0,137)+"…":item.description;}
            }
            bool reportReady=director.CurrentId=="report";
            bool incidentReady=director.CanFileDisappearanceIncident;
            bool showReportStatus=director.NightTwoReportStatusAvailable&&!reportReady;
            string title=incidentReady?"File incident report":showReportStatus?"Report status":"Submit report";
            var reportAction=incidentReady?PhoneNavigationButton.Action.FileIncidentReport:PhoneNavigationButton.Action.ShowReport;
            beginButton.SetActive(director.CurrentId=="begin"||reportReady||incidentReady);
            beginButton.GetComponentInChildren<Text>(true).text=reportReady||incidentReady?title:"Start shift";
            beginButton.GetComponent<PhoneNavigationButton>().action=reportReady||incidentReady?
                reportAction:PhoneNavigationButton.Action.BeginShift;
            reportButton.SetActive(reportReady||incidentReady||showReportStatus);
            reportButton.GetComponentInChildren<Text>(true).text=title;
            reportButton.GetComponent<PhoneNavigationButton>().action=reportAction;
            if(!reportReady)reportForm.SetActive(false);
        }
        finally{refreshing=false;}
    }

    internal void ShowTransientMaintenance(PhoneManagementData.Request request)
    {
        transientRequest=request;
        requestMembership=null;
        RefreshManagement();
        var scroll=maintenanceContent.GetComponentInParent<ScrollRect>(true);
        if(scroll!=null)scroll.verticalNormalizedPosition=1;
    }

    internal bool HasTransientMaintenance=>transientRequest!=null;

    internal void DismissTransientMaintenance()
    {
        if(transientRequest==null)return;
        transientRequest=null;
        requestMembership=null;
        if(UnityEngine.EventSystems.EventSystem.current!=null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        StoryDirector.Signal("n3.phone.502.vanished");
        RefreshManagement();
    }
    public bool OpenConversation(int index)
    {
        if(!StoryActive)return false;
        currentContact=Contact(index);
        ResetConversationView();
        apps.conversationTitle.text=currentContact;
        foreach(var item in legacyMessages)if(item!=null)item.SetActive(false);
        messageScroll.SetActive(true);
        apps.Open(PhoneApplications.Page.Conversation);
        Refresh();
        return true;
    }

    internal void OnPhoneOpened()
    {
        if(apps.CurrentPage!=PhoneApplications.Page.Conversation)return;
        ResetConversationView();
        Refresh();
    }

    void ResetConversationView()
    {
        renderedMessages=null;
        firstUnreadMessage=null;
    }

    public void SendMessage(string body){if(string.IsNullOrWhiteSpace(body))return;StoryDirector.Active.Send(currentContact,body.Trim(),true);apps.messageInput.text="";}

    void RenderMessages(StoryDirector director)
    {
        var messages=director.state.messages.Where(m=>m.contact==currentContact).ToArray();
        bool typing=currentContact=="Yuri"&&YuriTyping(director);
        bool opening=renderedMessages==null;
        if(!opening&&renderedMessages.SequenceEqual(messages)&&typing==renderedTyping)return;
        renderedMessages=messages;
        renderedTyping=typing;
        if(Array.IndexOf(messages,firstUnreadMessage)<0)firstUnreadMessage=null;
        // Preserve the boundary while this view is open, after the messages are marked read.
        bool hadDivider=firstUnreadMessage!=null;
        if(!hadDivider)firstUnreadMessage=Array.Find(messages,m=>!m.outgoing&&!m.read);
        bool showUnreadStart=!hadDivider&&firstUnreadMessage!=null;

        var scroll=messageContent.GetComponentInParent<ScrollRect>();
        bool followLatest=opening||scroll.verticalNormalizedPosition<=.02f;
        float previousOffset=messageContent.anchoredPosition.y;
        float y=0,unreadStart=0;
        string date=null;
        Clear(messageContent);
        foreach(var message in messages)
        {
            string day=message.time.Length>=10?message.time.Substring(0,10):"Tonight";
            if(day!=date)
            {
                AddMessageSeparator(day,y);
                date=day;
                y+=75;
            }
            if(message==firstUnreadMessage)
            {
                unreadStart=y;
                AddMessageSeparator("New messages",y,true);
                y+=64;
            }
            var bubble=Instantiate(message.outgoing?outgoingTemplate:incomingTemplate,messageContent,false);bubble.SetActive(true);var body=bubble.transform.Find("Body").GetComponent<Text>();body.text=message.body;
            float height=Mathf.Max(95,body.preferredHeight+63);var rect=(RectTransform)bubble.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.sizeDelta=new Vector2(570,height);rect.anchoredPosition=new Vector2(message.outgoing?65:-65,-y-height*.5f);
            body.rectTransform.sizeDelta=new Vector2(510,height-55);body.rectTransform.anchoredPosition=new Vector2(0,12);var time=bubble.transform.Find("Time").GetComponent<Text>();time.text=message.time.Substring(Math.Max(0,message.time.Length-5));time.rectTransform.anchoredPosition=new Vector2(0,-height*.5f+22);y+=height+24;
        }
        if(typing){AddMessageSeparator("Yuri is typing…",y);y+=64;}
        messageContent.sizeDelta=new Vector2(720,Mathf.Max(920,y+20));
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        float scrollableHeight=Mathf.Max(0,messageContent.rect.height-scroll.viewport.rect.height);
        float offset=showUnreadStart?unreadStart-60:followLatest?scrollableHeight:previousOffset;
        scroll.verticalNormalizedPosition=scrollableHeight>0?1-Mathf.Clamp01(offset/scrollableHeight):1;
        director.ReadMessages(currentContact);
    }

    void AddMessageSeparator(string label,float y,bool unread=false)
    {
        var separator=Instantiate(dateTemplate,messageContent,false);
        separator.name=unread?"New Messages Divider":"Message Date";
        var rect=(RectTransform)separator.transform;
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);
        rect.anchoredPosition=new Vector2(0,-y-30);
        var text=separator.GetComponentInChildren<Text>(true);
        text.text=label;
        if(unread)text.color=new Color(.53f,.75f,.68f);
        separator.SetActive(true);
    }
    public void ShowRecord(int index)
    {
        if(!StoryActive||index<0||index>=StoryDirector.Active.state.records.Count)return;var record=StoryDirector.Active.state.records[index];var doc=ScriptableObject.CreateInstance<NarrativeDocument>();doc.title=record.title;doc.body=record.time+"\n"+record.location+"\n\n"+record.description;StoryDirector.Active.Presentation.Read(doc);Destroy(doc);
    }
    public void BeginShift()=>StoryDirector.Active?.TryBeginShift();
    public void ShowReport()
    {
        var director=StoryDirector.Active;
        if(director?.CurrentId!="report")
        {
            if(director?.NightTwoReportStatusAvailable==true)
                director.Presentation.Notify(director.ShiftCloseoutBlocker());
            return;
        }
        apps.Open(PhoneApplications.Page.Records);
        reportInput.text="";
        var help=reportForm.transform.Find("Help")?.GetComponent<Text>();
        if(help!=null)
        {
            int count=director.PhonePhotos.EvidenceLabels().Length;
            help.text=count==0?"Summarize your patrol and any incidents.":
                $"Summarize your patrol and any incidents.\n{count} evidence {(count==1?"photo":"photos")} attached.";
        }
        reportForm.SetActive(true);
    }
    public void CancelReport(){reportForm.SetActive(false);}
    public void SubmitReport(){if(StoryActive&&StoryDirector.Active.TrySubmitReport(reportInput.text))reportForm.SetActive(false);}
    public void TickReading(float dt)
    {
        if(!StoryActive||apps.CurrentPage!=PhoneApplications.Page.Regulations){readingTime=0;return;}
        readingTime+=Mathf.Max(0,dt);var scroll=apps.GetComponentInChildren<ScrollRect>();if(scroll!=null&&scroll.verticalNormalizedPosition<=.03f)StoryDirector.Signal("rules.read");
    }
    void Update(){TickReading(Time.unscaledDeltaTime);}
}
