using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PhoneMessageNotification : MonoBehaviour
{
    sealed class Alert
    {
        public PhoneStoryMessage message;
        public string heading,body;
        public PhoneIcon.Symbol symbol;
        public bool vibration;
        public bool Transient=>message==null;
    }
    readonly Queue<Alert> pending = new();
    Alert current;
    CanvasGroup group;
    RectTransform panel, viewport;
    TextMeshProUGUI title, preview;
    PhoneIcon icon;
    GameObject phoneHint;
    string reception;
    bool showingReception;
    NarrativePresentation presentation;
    AudioSource chimeSource;
    AudioSource buzzSource;
    float elapsed, exitElapsed;
    bool phoneWasOpen;
    const float BurstHold=1.55f;
    const float EnterTime=.20f;
    const float ExitTime=.16f;
    static readonly Vector2 Rest = new Vector2(-42, 42);

    public void Initialize(Canvas canvas, NarrativePresentation owner, AudioClip chime)
    {
        presentation=owner;
        if(chime!=null)
        {
            chimeSource=gameObject.AddComponent<AudioSource>();
            chimeSource.clip=chime;
            chimeSource.playOnAwake=false;
            chimeSource.spatialBlend=0;
            chimeSource.volume=.45f;
            GameOptions.Route(chimeSource,"Effects");
        }
        phoneWasOpen=InteractionScanner.Active!=null&&InteractionScanner.Active.phoneOpen;
        viewport=(RectTransform)canvas.transform;
        panel=Rect("Incoming Message",canvas.transform,Vector2.right,Vector2.right,
            Vector2.zero,new Vector2(384,136));
        panel.pivot=Vector2.right;
        panel.anchoredPosition=Rest;
        group=panel.gameObject.AddComponent<CanvasGroup>();
        group.interactable=false;
        group.blocksRaycasts=false;
        var card=panel.gameObject.AddComponent<PhoneIcon>();
        card.symbol=PhoneIcon.Symbol.RoundedRect;
        card.cornerRadius=.10f;
        card.color=new Color(.044f,.065f,.064f,.96f);
        card.raycastTarget=false;

        var tile=Rect("Message Icon",panel,Vector2.up,Vector2.up,new Vector2(36,-34),new Vector2(34,34));
        icon=tile.gameObject.AddComponent<PhoneIcon>();
        icon.symbol=PhoneIcon.Symbol.Chat;
        icon.color=new Color(.45f,.73f,.62f);
        icon.raycastTarget=false;
        title=Label("Title",new Vector2(60,-12),new Vector2(302,35),24,UiTextRole.Heading);
        title.text="New message";
        title.textWrappingMode=TextWrappingModes.NoWrap;
        preview=Label("Preview",new Vector2(60,-46),new Vector2(302,58),21,UiTextRole.Body);
        preview.lineSpacing=-4;
        preview.maxVisibleLines=2;

        var hint=Rect("Phone Shortcut",panel,Vector2.zero,Vector2.zero,new Vector2(60,10),new Vector2(164,24));
        phoneHint=hint.gameObject;
        hint.pivot=Vector2.zero;
        var row=hint.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.childAlignment=TextAnchor.MiddleLeft;
        row.childControlHeight=true;
        row.childControlWidth=true;
        row.childForceExpandHeight=false;
        row.childForceExpandWidth=false;
        InputHint.Add(hint,"Open Phone",InputHint.Load("Tab_Key_Dark"),29);
        group.alpha=0;
        panel.gameObject.SetActive(false);
    }

    public void Enqueue(PhoneStoryMessage message)
    {
        pending.Enqueue(new Alert{message=message,heading="New message",body=message.body,symbol=PhoneIcon.Symbol.Chat});
    }

    public void EnqueueTransient(string heading,string body,PhoneIcon.Symbol symbol,bool vibration)
    {
        pending.Enqueue(new Alert{heading=heading,body=body,symbol=symbol,vibration=vibration});
    }

    public void Clear()
    {
        reception=null;
        showingReception=false;
        ClearMessages();
    }

    void ClearMessages()
    {
        pending.Clear();
        current=null;
        panel.gameObject.SetActive(false);
    }

    public void SetReception(string text)
    {
        string next=string.IsNullOrWhiteSpace(text)?null:text;
        if(reception==next)return;
        reception=next;
        showingReception=false;
    }

    void Update()
    {
        if(panel==null)return;
        var scanner=InteractionScanner.Active;
        bool phoneOpen=scanner!=null&&scanner.phoneOpen;
        if(phoneOpen)
        {
            if(!phoneWasOpen)ClearMessages();
            phoneWasOpen=true;
            panel.gameObject.SetActive(false);
            return;
        }
        phoneWasOpen=false;
        bool obstructed=presentation.Busy||presentation.IllustratedDialogue||Time.timeScale<=0||
            (scanner!=null&&(scanner.menuOpen||scanner.cutscenePlaying));
        if(obstructed){panel.gameObject.SetActive(false);return;}
        if(current?.message?.read==true)current=null;
        while(current==null&&pending.Count>0)
        {
            var next=pending.Dequeue();
            if(next.message?.read==true)continue;
            current=next;
            showingReception=false;
            string body=(next.body??"").Trim().Replace('\r',' ').Replace('\n',' ');
            Show(next.heading,body,next.symbol,true,next.vibration);
        }
        bool hasReception=!string.IsNullOrWhiteSpace(reception);
        if(current==null&&hasReception&&!showingReception)
        {
            showingReception=true;
            Show("Visitor waiting",reception,PhoneIcon.Symbol.Building,false);
        }
        if(current==null&&!hasReception){panel.gameObject.SetActive(false);return;}
        panel.gameObject.SetActive(true);
        float delta=Time.unscaledDeltaTime;
        elapsed+=delta;
        if(current!=null&&((pending.Count>0||hasReception)&&elapsed>=BurstHold||current.Transient&&elapsed>=4.2f))exitElapsed+=delta;
        float enter=Mathf.Clamp01(elapsed/EnterTime);
        float exit=Mathf.Clamp01(exitElapsed/ExitTime);
        group.alpha=(1-Mathf.Pow(1-enter,3))*(1-exit);
        Vector2 corner=Rest;
        // Narrow Game views do not have enough horizontal room beside the subtitle.
        if(viewport.rect.width<viewport.rect.height*1.4f)
            corner.y=viewport.rect.height*.08f+118;
        panel.anchoredPosition=corner+Vector2.right*(22*Mathf.Pow(1-enter,3))+Vector2.down*(7*exit);
        if(exit>=1){current=null;panel.gameObject.SetActive(false);}
    }

    void Show(string heading,string body,PhoneIcon.Symbol symbol,bool hasPhoneHint,bool vibration=false)
    {
        title.text=heading;
        preview.text=body.Length>104?body.Substring(0,101)+"…":body;
        icon.symbol=symbol;
        icon.SetVerticesDirty();
        phoneHint.SetActive(hasPhoneHint);
        elapsed=0;
        exitElapsed=0;
        if(vibration)PlayVibration();
        else if(chimeSource!=null)chimeSource.Play();
    }

    void PlayVibration()
    {
        if(buzzSource==null)
        {
            const int rate=22050;
            var samples=new float[10240];
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate;
                float pulse=t<.15f?t:t-.22f;
                float envelope=pulse>0&&pulse<.15f?Mathf.Sin(Mathf.PI*pulse/.15f):0;
                samples[i]=envelope*(.28f*Mathf.Sin(817*t)+.067f*Mathf.Sin(2834*t));
            }
            var clip=AudioClip.Create("Handset vibration",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            buzzSource=gameObject.AddComponent<AudioSource>();
            buzzSource.clip=clip;buzzSource.playOnAwake=false;buzzSource.volume=.58f;
            GameOptions.Route(buzzSource,"Effects");
        }
        buzzSource.Play();
    }

    void OnDestroy()
    {
        if(buzzSource!=null&&buzzSource.clip!=null)Destroy(buzzSource.clip);
    }

    TextMeshProUGUI Label(string name,Vector2 at,Vector2 size,int points,UiTextRole role)
    {
        var rect=Rect(name,panel,Vector2.up,Vector2.up,at,size);
        rect.pivot=Vector2.up;
        rect.anchoredPosition=at;
        var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
        GameTypography.Current.Style(text,role);
        text.fontSize=points;
        text.richText=false;
        text.raycastTarget=false;
        text.alignment=TextAlignmentOptions.TopLeft;
        text.overflowMode=TextOverflowModes.Ellipsis;
        return text;
    }

    static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max,Vector2 at,Vector2 size)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin=min;
        rect.anchorMax=max;
        rect.sizeDelta=size;
        rect.anchoredPosition=at;
        return rect;
    }
}
