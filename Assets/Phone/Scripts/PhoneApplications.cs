using System;
using UnityEngine;
using UnityEngine.UI;
public sealed class PhoneApplications : MonoBehaviour
{
    public static string FormatDate(DateTime date) =>
        date.ToString("dddd, d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public enum Page { Home,WhatsApp,Management,Conversation,Tasks,Shift,Directory,Maintenance,Regulations,Records,Dialer,Camera,Gallery,Residents,Surveillance }
    [Serializable]public struct ScreenPage {public Page page;public GameObject root;}
    public ScreenPage[] pages;
    public PhoneContent content;
    public GameObject home,whatsApp,management;
    public Button whatsAppButton,managementButton,homeButton,backButton;
    public Text timeLabel,batteryLabel;
    public PhoneBattery battery;
    public Text largeTime,dateLabel,conversationTitle,incomingText,outgoingText,sentText,dialText;
    public InputField messageInput;
    public GameObject modal,glance;
    public Text modalText;
    PhoneIcon[] batteryIcons;
    PhoneCameraApp cameraApp;
    string digits="";
    public Page CurrentPage {get;private set;}
    float nextStatus;
    int shownBattery=-1;
    string horrorTime;
    bool anomalousCall;
    internal bool AnomalousCallVisible=>anomalousCall&&modal!=null&&modal.activeSelf;
    void OnEnable(){PhoneBattery.Changed+=OnChargeChanged;}
    void OnDisable(){PhoneBattery.Changed-=OnChargeChanged;}
    void OnChargeChanged(float value){if(battery!=null&&shownBattery!=battery.Percentage){UpdateStatus();shownBattery=battery.Percentage;}}
    void Awake()
    {
        batteryIcons=GetComponentsInChildren<PhoneIcon>(true);
        cameraApp=GetComponent<PhoneCameraApp>();
        if(home!=null)
        {
            gameObject.AddComponent<ResidentsPhonePage>().Bind(this);
            gameObject.AddComponent<RemoteSurveillance>().Bind(this);
        }
        if(pages==null||pages.Length==0){whatsAppButton.onClick.AddListener(()=>Open(Page.WhatsApp));managementButton.onClick.AddListener(()=>Open(Page.Management));homeButton.onClick.AddListener(GoHome);backButton.onClick.AddListener(GoHome);}
        GoHome();UpdateStatus();RefreshTasks();
    }
    public void Open(Page page)
    {
        if(page==Page.Residents&&!ResidentsPhonePage.Available)page=Page.Home;
        if(page==Page.Surveillance&&!RemoteSurveillance.Available)page=Page.Home;
        if(page==Page.Shift||page==Page.Directory)page=Page.Management;
        if(UnityEngine.EventSystems.EventSystem.current!=null)UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        CurrentPage=page;if(modal!=null)modal.SetActive(false);
        if(pages!=null&&pages.Length>0){foreach(var entry in pages)if(entry.root!=null)entry.root.SetActive(entry.page==page);}else{home.SetActive(page==Page.Home);whatsApp.SetActive(page==Page.WhatsApp);management.SetActive(page==Page.Management);}
        var manager=GetComponent<PhoneManagement>();if(manager!=null){manager.ShowList();manager.Refresh();}
        if(cameraApp!=null)cameraApp.PageOpened(page);
        if(StoryDirector.Active!=null)StoryDirector.Active.Publish(StoryEventKind.PhonePageViewed,page.ToString());
    }
    internal void ShowAnomalousCall(string caller)
    {
        if(modal==null||modalText==null)return;
        Open(Page.Dialer);
        anomalousCall=true;
        modalText.text="Incoming call\n\n"+caller+"\n\nBack to disconnect";
        modal.SetActive(true);
    }
    internal void ClearAnomalousCall()
    {
        if(anomalousCall&&modal!=null)modal.SetActive(false);
        anomalousCall=false;
    }
    public void GoHome(){Open(Page.Home);}
    internal void PlaceSecondRowShortcut(RectTransform tile,RectTransform caption)
    {
        const float rowSpacing=260f;
        var first=(RectTransform)whatsAppButton.transform;
        tile.anchoredPosition=new Vector2(first.anchoredPosition.x,tile.anchoredPosition.y-rowSpacing);
        caption.anchoredPosition=new Vector2(first.anchoredPosition.x,caption.anchoredPosition.y-rowSpacing);
    }
    public void Activate(PhoneNavigationButton button)
    {
        switch(button.action)
        {
            case PhoneNavigationButton.Action.Navigate:Open(button.page);break;
            case PhoneNavigationButton.Action.Conversation:
                var storyMessages=GetComponent<PhoneNarrativeBridge>();if(storyMessages!=null&&storyMessages.OpenConversation(button.index))break;
                var c=content.contacts[Mathf.Clamp(button.index,0,content.contacts.Length-1)];conversationTitle.text=c.name;incomingText.text=c.incoming;outgoingText.text=c.outgoing;sentText.text="";messageInput.text="";Open(Page.Conversation);break;
            case PhoneNavigationButton.Action.Back:if(modal!=null&&modal.activeSelf)modal.SetActive(false);else if(CurrentPage==Page.Tasks||CurrentPage==Page.Maintenance||CurrentPage==Page.Regulations||CurrentPage==Page.Records)Open(Page.Management);else if(CurrentPage==Page.Gallery)Open(Page.Camera);else Open(CurrentPage==Page.Conversation?Page.WhatsApp:Page.Home);break;
            case PhoneNavigationButton.Action.Call:modalText.text="Call unavailable\n\nUnable to connect.";modal.SetActive(true);break;
            case PhoneNavigationButton.Action.Flashlight:GetComponent<PhoneControls>().ToggleFlashlight();break;
            case PhoneNavigationButton.Action.Task:var managementUi=GetComponent<PhoneManagement>();if(managementUi!=null)managementUi.ShowTask(button.index);break;
            case PhoneNavigationButton.Action.SendMessage:var messaging=GetComponent<PhoneNarrativeBridge>();if(messaging!=null&&messaging.StoryActive)messaging.SendMessage(messageInput.text);else if(!string.IsNullOrWhiteSpace(messageInput.text)){sentText.text=messageInput.text.Trim()+"\nDraft only · not delivered";messageInput.text="";}break;
            case PhoneNavigationButton.Action.Record:GetComponent<PhoneNarrativeBridge>().ShowRecord(button.index);break;
            case PhoneNavigationButton.Action.BeginShift:GetComponent<PhoneNarrativeBridge>().BeginShift();break;
            case PhoneNavigationButton.Action.ShowReport:GetComponent<PhoneNarrativeBridge>().ShowReport();break;
            case PhoneNavigationButton.Action.CancelReport:GetComponent<PhoneNarrativeBridge>().CancelReport();break;
            case PhoneNavigationButton.Action.SubmitReport:GetComponent<PhoneNarrativeBridge>().SubmitReport();break;
            case PhoneNavigationButton.Action.FileIncidentReport:StoryDirector.Active?.FileDisappearanceIncident();break;
            case PhoneNavigationButton.Action.Dial:if(digits.Length<16)digits+=button.argument;dialText.text=digits;break;
            case PhoneNavigationButton.Action.ClearDial:if(digits.Length>0)digits=digits.Substring(0,digits.Length-1);dialText.text=digits;break;
            case PhoneNavigationButton.Action.CapturePhoto:cameraApp?.RequestCapture();break;
            case PhoneNavigationButton.Action.CameraZoom:cameraApp?.ToggleZoom();break;
            case PhoneNavigationButton.Action.PreviousPhoto:cameraApp?.StepGallery(-1);break;
            case PhoneNavigationButton.Action.NextPhoto:cameraApp?.StepGallery(1);break;
            case PhoneNavigationButton.Action.OpenTransientRequest:GetComponent<PhoneNarrativeBridge>().DismissTransientMaintenance();break;
            case PhoneNavigationButton.Action.RecordDiscrepancy:
                Open(Page.Tasks);
                var records=GetComponent<PhoneManagement>();
                int recordsIndex=System.Array.FindIndex(records.data.assignments,task=>task.id=="n3.records");
                records.ShowTask(recordsIndex);
                break;
        }
    }
    void RefreshTasks()
    {
        var manager=GetComponent<PhoneManagement>();if(manager!=null)manager.Refresh();
    }
    void UpdateStatus()
    {
        var now=StoryDirector.CurrentClock;
        string time=horrorTime??now.ToString("HH:mm");
        if(timeLabel!=null)timeLabel.text=time;
        if(largeTime!=null)largeTime.text=time;
        if(dateLabel!=null)dateLabel.text=FormatDate(now);
        if(batteryLabel!=null)batteryLabel.text=battery.Percentage+"%";
        if(batteryIcons==null)return;
        Color chargeColor=battery.Charge<=10 ? new Color(.88f,.40f,.35f) :
            battery.Charge<=20 ? new Color(.88f,.69f,.37f) : new Color(.91f,.94f,.95f);
        foreach(var icon in batteryIcons)
        {
            if(icon==null||icon.symbol is not (PhoneIcon.Symbol.Battery or PhoneIcon.Symbol.StatusBattery))continue;
            icon.SetBattery(battery.Charge/100);
            icon.color=chargeColor;
        }
    }
    internal void SetHorrorTime(string value)
    {
        horrorTime=string.IsNullOrEmpty(value)?null:value;
        UpdateStatus();
    }
    void Update(){if(Time.unscaledTime<nextStatus)return;nextStatus=Time.unscaledTime+1;UpdateStatus();shownBattery=battery.Percentage;}
    void LateUpdate(){if(glance!=null){var show=GetComponent<PhonePresentation>();glance.SetActive(show.FlashlightActive&&!show.Raised&&show.Amount<.1f);}}
}
