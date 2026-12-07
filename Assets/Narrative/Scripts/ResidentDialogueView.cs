using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Presentation only: DialoguePlayer continues to own branching, timing and story events.
public sealed class ResidentDialogueView : MonoBehaviour
{
    [Header("Typewriter")]
    [Min(1)] public float charactersPerSecond=32;
    [Range(0,1)] public float typingPopVolume=.10f;
    public Vector2 typingPopPitch=new Vector2(.92f,1.08f);
    [Header("Portrait emphasis")]
    [Range(0,1)] public float inactiveOpacity=.34f;
    [Min(.01f)] public float speakerFadeSeconds=.24f;
    [Min(0)] public float bobPixels=6;
    [Min(0)] public float bobCyclesPerSecond=1.15f;

    RectTransform root,panel;
    CanvasGroup group;
    RawImage aki,resident;
    TMP_Text speakerLabel,body;
    readonly TMP_Text[] choices=new TMP_Text[3];
    Texture2D akiTexture,yuriTexture,satoTexture;
    readonly AudioSource[] typingVoices=new AudioSource[6];
    int nextTypingVoice;
    string residentName;
    int speaking=-1,characterCount;
    float typed,bobTime,opening;
    bool active,choiceMode;
    Vector2 lastSize;
    float lastTextScale=-1;

    internal bool Active=>active;
    internal bool IsTyping=>active&&!choiceMode&&body.gameObject.activeSelf&&body.maxVisibleCharacters<characterCount;
    internal float RevealSeconds=>characterCount/Mathf.Max(1,charactersPerSecond);

    // A physical conversation is required: phone impersonations and monologues stay as subtitles.
    internal static string ResidentFor(DialogueEntry entry,bool physicalConversation)
    {
        if(!physicalConversation||entry?.lines==null)return null;
        foreach(var line in entry.lines)
        {
            if(string.Equals(line?.speaker,"Yuri",StringComparison.OrdinalIgnoreCase))return "Yuri";
            if(string.Equals(line?.speaker,"Mrs. Sato",StringComparison.OrdinalIgnoreCase)||
                string.Equals(line?.speaker,"Sato",StringComparison.OrdinalIgnoreCase))return "Mrs. Sato";
        }
        return null;
    }

    internal void Initialize(Transform parent)
    {
        root=Rect("Resident portrait dialogue",parent,Vector2.zero,Vector2.one);
        group=root.gameObject.AddComponent<CanvasGroup>();
        group.interactable=false;group.blocksRaycasts=false;
        var shade=Rect("Conversation shade",root,Vector2.zero,Vector2.one).gameObject.AddComponent<Image>();
        shade.color=new Color(0,0,0,.18f);shade.raycastTarget=false;
        aki=Portrait("Aki portrait",.18f);
        resident=Portrait("Resident portrait",.82f);
        panel=Rect("Dialogue box",root,new Vector2(.5f,0),new Vector2(.5f,0));
        panel.pivot=new Vector2(.5f,0);
        var plate=panel.gameObject.AddComponent<Image>();
        plate.color=new Color(0,0,0,1);plate.raycastTarget=false;
        var border=panel.gameObject.AddComponent<Outline>();
        border.effectColor=new Color(.72f,.72f,.69f,.34f);border.effectDistance=new Vector2(1,-1);
        speakerLabel=Label("Speaker",panel,new Vector2(0,.75f),Vector2.one,UiTextRole.Heading);
        body=Label("Dialogue text",panel,Vector2.zero,new Vector2(1,.75f),UiTextRole.Body);
        for(int i=0;i<choices.Length;i++)
        {
            float top=1-i/3f;
            choices[i]=Label("Choice "+(i+1),panel,new Vector2(0,top-1/3f),new Vector2(1,top),UiTextRole.Body);
            choices[i].alignment=TextAlignmentOptions.MidlineLeft;
        }
        Hide();
    }

    internal bool Begin(DialogueEntry entry,bool physicalConversation)
    {
        Hide();
        residentName=ResidentFor(entry,physicalConversation);
        if(residentName==null)return false;
        if(akiTexture==null)akiTexture=Resources.Load<Texture2D>("Dialogue Portraits/Aki");
        if(yuriTexture==null)yuriTexture=Resources.Load<Texture2D>("Dialogue Portraits/Yuri");
        if(satoTexture==null)satoTexture=Resources.Load<Texture2D>("Dialogue Portraits/Mrs.Sato");
        var other=residentName=="Yuri"?yuriTexture:satoTexture;
        // If art is unavailable, use the working subtitle presentation instead of an empty UI.
        if(akiTexture==null||other==null)return false;
        aki.texture=akiTexture;resident.texture=other;
        PrepareTypingAudio();
        active=true;root.gameObject.SetActive(true);
        group.alpha=0;opening=0;
        aki.color=resident.color=new Color(1,1,1,inactiveOpacity);
        Layout();
        return true;
    }

    internal void ShowLine(DialogueLine line)
    {
        if(!active)return;
        choiceMode=false;
        StopTypingAudio();
        foreach(var label in choices)label.gameObject.SetActive(false);
        speakerLabel.gameObject.SetActive(true);body.gameObject.SetActive(true);
        speakerLabel.text=string.IsNullOrWhiteSpace(line.speaker)?"Aki":line.speaker;
        body.text=line.text;body.maxVisibleCharacters=int.MaxValue;
        body.ForceMeshUpdate();
        characterCount=body.textInfo.characterCount;typed=0;body.maxVisibleCharacters=0;
        SetSpeaker(string.Equals(speakerLabel.text,"Aki",StringComparison.OrdinalIgnoreCase)?0:
            string.Equals(speakerLabel.text,residentName,StringComparison.OrdinalIgnoreCase)||
            residentName=="Mrs. Sato"&&speakerLabel.text=="Sato"?1:-1);
    }

    internal void ShowChoices(DialogueResponse[] options)
    {
        if(!active)return;
        choiceMode=true;
        StopTypingAudio();
        body.text="";speakerLabel.text="";
        body.gameObject.SetActive(false);speakerLabel.gameObject.SetActive(false);
        SetSpeaker(-1);
        for(int i=0;i<choices.Length;i++)
        {
            bool shown=i<options.Length;
            choices[i].text=shown?$"{i+1}   {options[i].label}":"";
            choices[i].gameObject.SetActive(shown);
        }
    }

    internal void ClearLine()
    {
        if(!active)return;
        StopTypingAudio();
        body.text="";speakerLabel.text="";characterCount=0;
        SetSpeaker(-1);
    }

    internal void SetVisible(bool visible)
    {
        if(!visible)StopTypingAudio();
        if(root!=null)root.gameObject.SetActive(active&&visible);
    }

    internal void Tick(float dt)
    {
        if(!active)return;
        Layout();
        opening=Mathf.MoveTowards(opening,1,dt/Mathf.Max(.01f,speakerFadeSeconds));
        group.alpha=opening;
        if(IsTyping)
        {
            int previous=body.maxVisibleCharacters;
            typed+=dt*Mathf.Max(1,charactersPerSecond);
            body.maxVisibleCharacters=Mathf.Min(characterCount,Mathf.FloorToInt(typed));
            PlayTypingPops(previous,body.maxVisibleCharacters);
        }
        bobTime+=dt;
        Emphasize(aki,0,dt);Emphasize(resident,1,dt);
    }

    void PrepareTypingAudio()
    {
        if(typingVoices[0]!=null)return;
        var clip=Resources.Load<AudioClip>("Audio/Dialogue Pop");
        if(clip==null)return;
        // A small reusable pool preserves each pop's pitch without accumulating unlimited tails.
        for(int i=0;i<typingVoices.Length;i++)
        {
            var source=new GameObject("Typewriter pop "+(i+1)).AddComponent<AudioSource>();
            source.transform.SetParent(root,false);
            source.playOnAwake=false;source.loop=false;source.clip=clip;
            source.spatialBlend=0;source.dopplerLevel=0;source.reverbZoneMix=0;
            GameOptions.Route(source,"Effects");
            typingVoices[i]=source;
        }
    }

    void PlayTypingPops(int previous,int revealed)
    {
        if(typingVoices[0]==null||!root.gameObject.activeInHierarchy||AudioListener.pause)return;
        float low=Mathf.Clamp(typingPopPitch.x,.5f,2f);
        float high=Mathf.Clamp(typingPopPitch.y,low,2f);
        for(int i=previous;i<revealed;i++)
        {
            char glyph=body.textInfo.characterInfo[i].character;
            if(char.IsWhiteSpace(glyph)||char.IsControl(glyph))continue;
            var source=typingVoices[nextTypingVoice++%typingVoices.Length];
            source.Stop();
            source.pitch=UnityEngine.Random.Range(low,high);
            source.volume=Mathf.Clamp01(typingPopVolume);
            source.Play();
        }
    }

    void StopTypingAudio()
    {
        foreach(var source in typingVoices)if(source!=null)source.Stop();
        nextTypingVoice=0;
    }

    void SetSpeaker(int value)
    {
        if(speaking==value)return;
        speaking=value;bobTime=0;
        aki.rectTransform.anchoredPosition=Vector2.zero;
        resident.rectTransform.anchoredPosition=Vector2.zero;
    }

    void Emphasize(RawImage portrait,int index,float dt)
    {
        bool talking=speaking==index;
        float alpha=Mathf.MoveTowards(portrait.color.a,talking?1:inactiveOpacity,dt/Mathf.Max(.01f,speakerFadeSeconds));
        portrait.color=new Color(1,1,1,alpha);
        // Only the current speaker moves. Listening and choice portraits remain completely still.
        float bob=talking?Mathf.Sin(bobTime*Mathf.PI*2*bobCyclesPerSecond)*bobPixels:0;
        portrait.rectTransform.anchoredPosition=Vector2.up*bob;
    }

    void Layout()
    {
        var size=root.rect.size;
        float scale=GameOptions.Current.subtitleSize;
        if(size==lastSize&&Mathf.Approximately(scale,lastTextScale))return;
        lastSize=size;lastTextScale=scale;
        panel.sizeDelta=new Vector2(size.x*.68f,Mathf.Max(236,size.y*.25f));
        panel.anchoredPosition=new Vector2(0,size.y*.055f);
        foreach(var portrait in new[]{aki,resident})
        {
            if(portrait.texture==null)continue;
            float aspect=(float)portrait.texture.width/portrait.texture.height;
            float height=Mathf.Min(size.y*.79f,size.x*.36f/aspect);
            portrait.rectTransform.sizeDelta=new Vector2(height*aspect,height);
        }
        speakerLabel.fontSizeMax=32*scale;speakerLabel.fontSizeMin=22;
        body.fontSizeMax=30*scale;body.fontSizeMin=20;
        foreach(var label in choices){label.fontSizeMax=29*scale;label.fontSizeMin=18;}
    }

    internal void Hide()
    {
        StopTypingAudio();
        active=false;choiceMode=false;speaking=-1;characterCount=0;typed=0;
        lastSize=Vector2.zero;lastTextScale=-1;
        if(root!=null)root.gameObject.SetActive(false);
    }

    void OnDisable(){Hide();}
    void OnDestroy(){if(root!=null)Destroy(root.gameObject);}

    RawImage Portrait(string title,float x)
    {
        var rect=Rect(title,root,new Vector2(x,0),new Vector2(x,0));
        rect.pivot=new Vector2(.5f,0);
        var image=rect.gameObject.AddComponent<RawImage>();image.raycastTarget=false;
        return image;
    }

    static RectTransform Rect(string title,Transform parent,Vector2 min,Vector2 max)
    {
        var rect=new GameObject(title,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;
        rect.anchoredPosition=Vector2.zero;rect.sizeDelta=Vector2.zero;
        return rect;
    }

    static TMP_Text Label(string title,Transform parent,Vector2 min,Vector2 max,UiTextRole role)
    {
        var rect=Rect(title,parent,min,max);
        rect.offsetMin=new Vector2(32,12);rect.offsetMax=new Vector2(-32,-12);
        var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font=GameTypography.Current?.Sdf(role)??TMP_Settings.defaultFontAsset;
        text.color=new Color(.94f,.93f,.90f);
        text.alignment=TextAlignmentOptions.TopLeft;
        text.richText=false;text.raycastTarget=false;
        text.enableAutoSizing=true;text.fontSize=30;text.fontSizeMin=20;text.fontSizeMax=30;
        text.overflowMode=TextOverflowModes.Overflow;
        return text;
    }
}
