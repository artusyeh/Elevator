using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public sealed class NarrativePresentation : MonoBehaviour
{
    public CanvasGroup blackout;
    public Text monologue,subtitle,notification;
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
    NightOpeningArtwork openingArtwork;
    readonly HashSet<int> viewedOpenings=new();
    readonly HashSet<int> viewedClosings=new();
    public ObjectInspection Inspection { get; private set; }
    public bool Reading => modal.activeSelf || (Inspection != null && Inspection.IsOpen);
    public bool Busy=>Reading||blackout.alpha>.01f;
    internal bool IllustratedDialogue=>StoryDirector.Active?.Dialogue?.IllustratedFocus==true;
    public void ResetView()
    {
        openingArtwork?.End();
        StoryDirector.Active.Dialogue.Clear();
        if(incoming!=null)incoming.Clear();
        if(Inspection!=null)Inspection.Hide();
        SetInspectionHud(true);
        ClearObjective();
        readSignal=null;restorePhone=false;
        blackout.alpha=0;blackout.gameObject.SetActive(false);modal.SetActive(false);subtitle.text="";notification.text="";
        var scan=InteractionScanner.Active;if(scan!=null){scan.documentOpen=false;scan.menuOpen=false;scan.cutscenePlaying=false;}Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
    }
    public IEnumerator Opening(NightDefinition night)
    {
        var scan=InteractionScanner.Active;if(scan!=null)scan.cutscenePlaying=true;
        blackout.gameObject.SetActive(true);blackout.alpha=1;
        if(openingArtwork==null)openingArtwork=blackout.GetComponent<NightOpeningArtwork>()??blackout.gameObject.AddComponent<NightOpeningArtwork>();
        try
        {
            var entry=night.dialogue?.Find("opening");
            if(entry==null&&night.openingLines?.Length>0)
            {
                entry=new DialogueEntry{id="opening",category=DialogueCategory.Narrative,mandatory=true,
                    lines=night.openingLines.Select(text=>new DialogueLine{text=text,seconds=night.openingLineSeconds,pauseAfter=.22f}).ToArray()};
            }
            openingArtwork.Begin(night.nightNumber,OpeningReadSeconds(entry)+Mathf.Max(0,night.fadeSeconds));
            while(!openingArtwork.FadedIn)yield return null;
            if(entry==null)yield return new WaitForSeconds(3);
            else yield return TransitionDialogue(entry,viewedOpenings.Contains(night.nightNumber)||
                StoryDirector.Active.state.highestCompletedNight>=night.nightNumber);
            viewedOpenings.Add(night.nightNumber);
            monologue.text="";
            float t=0;while(t<night.fadeSeconds){t+=Time.deltaTime;blackout.alpha=1-Mathf.SmoothStep(0,1,t/night.fadeSeconds);yield return null;}
        }
        finally
        {
            openingArtwork.End();
            blackout.alpha=0;blackout.gameObject.SetActive(false);
            if(scan!=null)scan.cutscenePlaying=false;
        }
    }
    static float OpeningReadSeconds(DialogueEntry entry)
    {
        if(entry?.lines==null)return 3;
        float seconds=0;
        foreach(var line in entry.lines)
        {
            if(line==null||string.IsNullOrWhiteSpace(line.text))continue;
            float read=line.seconds>0?line.seconds:Mathf.Clamp(1+line.text.Length/19f,1.6f,8);
            if(line.voice!=null)read=Mathf.Max(read,line.voice.length);
            seconds+=read+Mathf.Max(0,line.pauseAfter);
        }
        return Mathf.Max(.1f,seconds);
    }

    internal IEnumerator Closing(NightDefinition night,DialogueEntry entry)
    {
        openingArtwork?.End();
        var phone=FindFirstObjectByType<PhoneControls>();
        if(phone!=null&&phone.IsOpen)phone.SetOpen(false);
        Restrict(true);
        ClearObjective();
        StoryDirector.Active.Dialogue.Clear();
        yield return Fade(1,.85f);
        yield return TransitionDialogue(entry,viewedClosings.Contains(night.nightNumber));
        viewedClosings.Add(night.nightNumber);
        Restrict(false);
    }

    void OnDisable(){openingArtwork?.End();}

    IEnumerator TransitionDialogue(DialogueEntry entry,bool seen)
    {
        if(entry==null)yield break;
        var dialogue=StoryDirector.Active.Dialogue;
        bool finished=false;
        if(!dialogue.Enqueue(entry,()=>finished=true))yield break;
        if(seen)Notify("[Space] Skip");
        while(!finished)
        {
            if(seen&&!GameShell.Paused&&Keyboard.current?.spaceKey.wasPressedThisFrame==true)
            {
                dialogue.Clear();
                break;
            }
            yield return null;
        }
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
    public IEnumerator Fade(float target,float seconds){blackout.gameObject.SetActive(true);float initial=blackout.alpha,elapsed=0;while(elapsed<seconds){elapsed+=Time.deltaTime;blackout.alpha=Mathf.Lerp(initial,target,Mathf.SmoothStep(0,1,elapsed/seconds));yield return null;}blackout.alpha=target;if(target<=0)blackout.gameObject.SetActive(false);}
    public void Notify(string text){notification.text=text;notificationUntil=Time.unscaledTime+4;}
    internal void ClearCinematicNotices()
    {
        notification.text="";
        notificationUntil=0;
        incoming?.Clear();
    }
    public void NotifyMessage(PhoneStoryMessage message)
    {
        Notifications().Enqueue(message);
    }
    public void NotifyTransientPhone(string heading,string body,PhoneIcon.Symbol icon,bool vibration=false)
    {
        Notifications().EnqueueTransient(heading,body,icon,vibration);
    }
    public void SetReceptionAlert(string text)
    {
        if(text!=null||incoming!=null)Notifications().SetReception(text);
    }
    PhoneMessageNotification Notifications()
    {
        if(incoming==null)
        {
            incoming=gameObject.AddComponent<PhoneMessageNotification>();
            incoming.Initialize(notification.GetComponentInParent<Canvas>(true),this,messageChime);
        }
        return incoming;
    }
    void Update()
    {
        if(GameShell.Paused||GameShell.ConsumedEscape)return;
        if(StoryDirector.Active!=null&&StoryDirector.Active.IsApartmentShowcase&&
            StoryDirector.Active.state?.completed==true&&Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)
            Application.Quit();
        if(Reading && Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)Close();
        if(Time.unscaledTime>notificationUntil)notification.text="";
    }
    void LateUpdate()=>RefreshObjectiveVisibility();
    void BeginModal(bool legacy=true)
    {
        var phone=Object.FindFirstObjectByType<PhoneControls>();restorePhone=phone!=null&&phone.IsOpen;if(restorePhone)phone.SetOpen(false);
        var scan=InteractionScanner.Active;if(scan!=null)scan.SetDocumentOpen(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;modal.SetActive(legacy);
    }
    public void Inspect(NarrativeDocument document, Transform source)
    {
        if(document==null||Reading)return;
        if(source!=null&&(document.documentId=="visitor-register"||document.documentId=="guard-logbook"))
            OfficeInteractionAudio.Play(source,"Office Paper Shuffle",.55f);
        if(source!=null&&document.documentId=="guard-jacket")
            OfficeInteractionAudio.Play(source,"Jacket Foley",.35f,maxDistance:5);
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
        RefreshObjectiveVisibility();
        notification.gameObject.SetActive(visible);
    }
    void RefreshObjectiveVisibility()
    {
        bool visible=Inspection?.IsOpen!=true&&!IllustratedDialogue;
        if(objectiveGroup.gameObject.activeSelf!=visible)objectiveGroup.gameObject.SetActive(visible);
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
