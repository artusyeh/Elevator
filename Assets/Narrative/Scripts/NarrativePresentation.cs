using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public sealed class NarrativePresentation : MonoBehaviour
{
    public CanvasGroup blackout,titleGroup;
    public Text monologue,nightTitle,chapterTitle,subtitle,notification;
    public AudioClip messageChime;
    public CanvasGroup objectiveGroup;
    public Text objectiveText,guidanceText;
    public GameObject modal,reportEntry;
    public Text documentTitle,documentBody;
    public RectTransform documentContent;
    public ScrollRect documentScroll;
    public InputField reportInput;
    public GameObject submitButton;
    public NarrativeDocument regulations;
    float notificationUntil;
    string readSignal;
    bool restorePhone;
    PhoneMessageNotification incoming;
    public ObjectInspection Inspection { get; private set; }
    public bool Reading => modal.activeSelf || (Inspection != null && Inspection.IsOpen);
    public bool Busy=>Reading||blackout.alpha>.01f;
    public void ResetView()
    {
        StoryDirector.Active.Dialogue.Clear();
        if(incoming!=null)incoming.Clear();
        if(Inspection!=null)Inspection.Hide();
        SetInspectionHud(true);
        ClearObjective();
        readSignal=null;restorePhone=false;
        blackout.alpha=0;blackout.gameObject.SetActive(false);titleGroup.alpha=0;titleGroup.gameObject.SetActive(false);modal.SetActive(false);subtitle.text="";notification.text="";
        var scan=InteractionScanner.Active;if(scan!=null){scan.documentOpen=false;scan.menuOpen=false;scan.cutscenePlaying=false;}Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
    }
    public IEnumerator Opening(NightDefinition night)
    {
        var scan=InteractionScanner.Active;if(scan!=null)scan.cutscenePlaying=true;
        blackout.gameObject.SetActive(true);blackout.alpha=1;titleGroup.alpha=0;
        bool finished=false;
        if(StoryDirector.Active.PlayDialogue("opening",()=>finished=true))
        {
            while(!finished)yield return null;
        }
        else foreach(string line in night.openingLines)
        {
            monologue.text=line;float elapsed=0;
            while(elapsed<night.openingLineSeconds){elapsed+=Time.unscaledDeltaTime;float fade=Mathf.Min(elapsed/.3f,(night.openingLineSeconds-elapsed)/.3f);monologue.color=new Color(.88f,.89f,.88f,Mathf.Clamp01(fade));yield return null;}
        }
        monologue.text="";
        if(night.nightNumber>1)
        {
            nightTitle.text=$"NIGHT {night.nightNumber:00}";
            chapterTitle.text=night.title;
            titleGroup.gameObject.SetActive(true);
            titleGroup.alpha=1;
            yield return new WaitForSecondsRealtime(1.5f);
            titleGroup.gameObject.SetActive(false);
        }
        titleGroup.alpha=0;
        float t=0;while(t<night.fadeSeconds){t+=Time.unscaledDeltaTime;blackout.alpha=1-Mathf.SmoothStep(0,1,t/night.fadeSeconds);yield return null;}
        blackout.alpha=0;blackout.gameObject.SetActive(false);if(scan!=null)scan.cutscenePlaying=false;
    }
    public void Say(string speaker,string text,float seconds,string completionId=null) =>
        StoryDirector.Active.PlayLegacyDialogue(speaker,text,seconds,completionId);
    public void Objective(string objective,string guidance)
    {
        if(string.IsNullOrWhiteSpace(objective)&&string.IsNullOrWhiteSpace(guidance))
        {
            ClearObjective();
            return;
        }
        objectiveText.text=objective;
        guidanceText.text=guidance;
        objectiveGroup.alpha=1;
    }
    void ClearObjective()
    {
        objectiveText.text="";
        guidanceText.text="";
        objectiveGroup.alpha=0;
    }
    public void Restrict(bool value){var scan=InteractionScanner.Active;if(scan!=null)scan.SetCutscenePlaying(value);}
    public IEnumerator Fade(float target,float seconds){blackout.gameObject.SetActive(true);float initial=blackout.alpha,elapsed=0;while(elapsed<seconds){elapsed+=Time.unscaledDeltaTime;blackout.alpha=Mathf.Lerp(initial,target,Mathf.SmoothStep(0,1,elapsed/seconds));yield return null;}blackout.alpha=target;if(target<=0)blackout.gameObject.SetActive(false);}
    public void Notify(string text){notification.text=text;notificationUntil=Time.unscaledTime+4;}
    public void NotifyMessage(PhoneStoryMessage message)
    {
        if(incoming==null)
        {
            incoming=gameObject.AddComponent<PhoneMessageNotification>();
            incoming.Initialize(notification.GetComponentInParent<Canvas>(true),this,messageChime);
        }
        incoming.Enqueue(message);
    }
    void Update()
    {
        if(StoryDirector.Active!=null&&StoryDirector.Active.IsApartmentShowcase&&
            StoryDirector.Active.state?.completed==true&&Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)
            Application.Quit();
        if(Reading && Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)Close();
        if(Time.unscaledTime>notificationUntil)notification.text="";
    }
    void BeginModal(bool legacy=true)
    {
        var phone=Object.FindFirstObjectByType<PhoneControls>();restorePhone=phone!=null&&phone.IsOpen;if(restorePhone)phone.SetOpen(false);
        var scan=InteractionScanner.Active;if(scan!=null)scan.SetDocumentOpen(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;modal.SetActive(legacy);
    }
    public void Inspect(NarrativeDocument document, Transform source)
    {
        if(document==null||Reading)return;
        if(Inspection==null)
        {
            Inspection=gameObject.AddComponent<ObjectInspection>();
            Inspection.Initialize(modal.GetComponentInParent<Canvas>(true));
        }
        if(!Inspection.Open(document,source)){Read(document);return;}
        BeginModal(false);
        SetInspectionHud(false);
        readSignal="document."+document.documentId+".read";
    }
    void SetInspectionHud(bool visible)
    {
        objectiveGroup.gameObject.SetActive(visible);
        notification.gameObject.SetActive(visible);
    }
    public void Read(NarrativeDocument document)
    {
        if(document==null)return;BeginModal();reportEntry.SetActive(false);submitButton.SetActive(false);documentTitle.text=document.title;documentBody.gameObject.SetActive(true);documentBody.text=document.body;readSignal="document."+document.documentId+".read";
        Canvas.ForceUpdateCanvases();documentContent.sizeDelta=new Vector2(documentContent.sizeDelta.x,Mathf.Max(590,documentBody.preferredHeight+40));documentBody.rectTransform.sizeDelta=new Vector2(documentBody.rectTransform.sizeDelta.x,documentContent.sizeDelta.y);documentScroll.verticalNormalizedPosition=1;
    }
    public void Rules(Transform prop)
    {
        if(Reading)return;
        if(prop!=null)Inspect(regulations,prop);else Read(regulations);
        readSignal="rules.read";
    }
    public void Report(){BeginModal();readSignal=null;documentTitle.text="Nightly report";documentBody.gameObject.SetActive(false);reportEntry.SetActive(true);submitButton.SetActive(true);reportInput.text="";}
    public void Submit(){if(StoryDirector.Active.TrySubmitReport(reportInput.text))Close();}
    public void Close()
    {
        if(!Reading)return;
        bool inspecting=Inspection!=null&&Inspection.IsOpen;
        bool readToEnd=inspecting?Inspection.ReadToEnd:
            documentScroll.verticalNormalizedPosition<=.03f||documentContent.rect.height<=documentScroll.viewport.rect.height+1;
        string completedRead=readToEnd?readSignal:null;
        readSignal=null;
        if(inspecting){Inspection.Hide();SetInspectionHud(true);}
        modal.SetActive(false);var scan=InteractionScanner.Active;if(scan!=null){scan.SetDocumentOpen(false);scan.IgnoreInputThisFrame();}
        var phone=Object.FindFirstObjectByType<PhoneControls>();if(restorePhone&&phone!=null&&phone.GetComponent<PhoneBattery>().CanUse)phone.SetOpen(true);else{Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        restorePhone=false;
        if(!string.IsNullOrEmpty(completedRead))StoryDirector.Signal(completedRead);
    }
    public void Finish(){StoryDirector.Active.Dialogue.Clear();ClearObjective();}
}
