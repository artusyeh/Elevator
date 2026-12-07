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
    [Range(0,1)] public float inactiveBrightness=.68f;
    [Min(.01f)] public float speakerFadeSeconds=.22f;

    const float PortraitBottom=.105f;
    const float PortraitSlotAspect=.83f;
    const float ListenerOpacity=.70f;

    RectTransform root,panel,brush;
    Texture2D shadeTexture;
    Material portraitMaterial,choiceReveal;
    CanvasGroup group;
    RawImage aki,resident;
    TMP_Text speakerLabel,body;
    readonly TMP_Text[] choices=new TMP_Text[3];
    readonly RawImage[] choiceInk=new RawImage[3];
    Texture2D akiTexture,yuriTexture,satoTexture;
    readonly AudioSource[] typingVoices=new AudioSource[6];
    int nextTypingVoice;
    string residentName;
    DialogueLine lastLine;
    int speaking=-1,characterCount;
    float typed,opening;
    bool active,choiceMode,layoutDirty,visible=true;
    Vector2 lastSize;
    float lastTextScale=-1;

    internal bool Active=>active;
    internal bool FocusesHud=>active||opening>0;
    internal bool ChoicesVisible=>active&&choiceMode&&visible;
    internal bool IsTyping=>active&&!choiceMode&&body.gameObject.activeSelf&&body.maxVisibleCharacters<characterCount;
    internal float RevealSeconds=>characterCount/Mathf.Max(1,charactersPerSecond);

    // Use portraits for the major in-person story exchanges. Routine work and calls use subtitles.
    internal static string ResidentFor(DialogueEntry entry,bool physicalConversation)
    {
        if(!physicalConversation)return null;
        return entry?.id switch
        {
            "n2.yuri.lift" or "n2.yuri.noise" or "n2.yuri.time" or "n2.yuri.clock.live" or "n2.yuri.note" or
                "n3.yuri" or "n4.yuri" or "n4.stay" => "Yuri",
            "n2.sato.first" or "n2.sato.paper" or "n2.sato.loose" or "n2.sato.note" or
                "n3.sato.saw" or "n3.sato.missed" or "n4.sato" => "Mrs. Sato",
            _ => null
        };
    }

    internal void Initialize(Text subtitle)
    {
        root=Rect("Resident portrait dialogue",subtitle.transform.parent,Vector2.zero,Vector2.one);
        group=root.gameObject.AddComponent<CanvasGroup>();
        group.interactable=false;group.blocksRaycasts=false;
        var shade=Rect("Dialogue gradient",root,Vector2.zero,new Vector2(1,.47f));
        shadeTexture=CreateShade();
        PresentationUI.Ink(shade,shadeTexture,Color.black);
        var shader=Resources.Load<Shader>("Dialogue Portraits/Portrait Tone");
        if(shader!=null)portraitMaterial=new Material(shader);
        aki=Portrait("Aki portrait");
        resident=Portrait("Resident portrait");

        var bottomCenter=new Vector2(.5f,0);
        panel=Rect("Dialogue subtitles",root,bottomCenter,bottomCenter);
        panel.pivot=new Vector2(.5f,1);

        var theme=PresentationTheme.Current;
        if(theme!=null&&theme.brush!=null)
        {
            brush=Rect("Speaker ink",panel,Vector2.up,Vector2.up);
            brush.pivot=new Vector2(0,1);
            PresentationUI.Ink(brush,theme.brush,theme.ink);
        }

        var typography=GameTypography.Current;
        var font=typography?.regularSdf;
        speakerLabel=Label("Speaker",panel,typography?.mediumSdf??font,
            Color.Lerp(subtitle.color,theme!=null?theme.paper:subtitle.color,.35f));
        speakerLabel.characterSpacing=4;
        body=Label("Dialogue text",panel,font,subtitle.color);
        for(int i=0;i<choices.Length;i++)
        {
            if(theme!=null&&theme.brush!=null)
            {
                var underlay=Rect("Choice ink "+(i+1),panel,Vector2.up,Vector2.up);
                underlay.pivot=new Vector2(0,.5f);
                choiceInk[i]=PresentationUI.Ink(underlay,theme.brush,new Color(.47f,.11f,.095f,.70f));
                if(i==0)choiceReveal=PresentationUI.RevealMaterial(choiceInk[i]);
                else if(choiceReveal!=null)choiceInk[i].material=choiceReveal;
            }
            choices[i]=Label("Choice "+(i+1),panel,font,subtitle.color);
        }
        Hide(true);
    }

    internal bool Begin(DialogueEntry entry,bool physicalConversation)
    {
        string name=ResidentFor(entry,physicalConversation);
        if(name==null)return false;
        if(akiTexture==null)akiTexture=Resources.Load<Texture2D>("Dialogue Portraits/Aki");
        if(yuriTexture==null)yuriTexture=Resources.Load<Texture2D>("Dialogue Portraits/Yuri");
        if(satoTexture==null)satoTexture=Resources.Load<Texture2D>("Dialogue Portraits/Mrs.Sato");
        var other=name=="Yuri"?yuriTexture:satoTexture;
        // If art is unavailable, use the working subtitle presentation instead of an empty UI.
        if(akiTexture==null||other==null||portraitMaterial==null)return false;
        Hide(true);
        residentName=name;
        aki.texture=akiTexture;
        resident.texture=other;
        CropPortrait(aki,.885f);
        CropPortrait(resident,name=="Yuri"?.915f:.75f);
        PrepareTypingAudio();
        active=true;root.gameObject.SetActive(visible);
        group.alpha=0;opening=0;
        aki.color=resident.color=PortraitTint(inactiveBrightness,ListenerOpacity);
        panel.gameObject.SetActive(false);
        layoutDirty=true;
        return true;
    }

    internal void ShowLine(DialogueLine line)
    {
        if(!active)return;
        choiceMode=false;
        StopTypingAudio();
        foreach(var label in choices)label.gameObject.SetActive(false);
        ShowChoiceInk(-1);
        lastLine=line;
        DisplayLine(line);
        Layout();
        body.ForceMeshUpdate(true);
        characterCount=body.textInfo.characterCount;typed=0;body.maxVisibleCharacters=0;
        speaking=string.Equals(speakerLabel.text,"Aki",StringComparison.OrdinalIgnoreCase)?0:
            string.Equals(speakerLabel.text,residentName,StringComparison.OrdinalIgnoreCase)||
            residentName=="Mrs. Sato"&&speakerLabel.text=="Sato"?1:-1;
    }

    internal void ShowChoices(DialogueResponse[] options)
    {
        if(!active)return;
        choiceMode=true;
        StopTypingAudio();
        DisplayLine(lastLine);
        speaking=0;
        for(int i=0;i<choices.Length;i++)
        {
            bool shown=i<options.Length;
            choices[i].text=shown?$"{i+1}   {options[i].label}":"";
            choices[i].gameObject.SetActive(shown);
        }
        ShowChoiceInk(-1);
        FocusChoice(-1);
        Layout();
    }

    internal void FocusChoice(int index)
    {
        for(int i=0;i<choices.Length;i++)
            choices[i].color=i==index?Color.Lerp(body.color,Color.white,.23f):body.color;
    }

    internal bool BeginChoiceConfirmation(int index)
    {
        if(!ChoicesVisible||choiceReveal==null||choiceInk[index]==null)return false;
        FocusChoice(index);
        SetChoiceSweep(0);
        ShowChoiceInk(index);
        return true;
    }

    internal void SetChoiceSweep(float progress)
    {
        if(choiceReveal!=null)choiceReveal.SetFloat("_Sweep",Mathf.SmoothStep(0,1,progress));
    }

    void ShowChoiceInk(int index)
    {
        for(int i=0;i<choiceInk.Length;i++)
            if(choiceInk[i]!=null)choiceInk[i].gameObject.SetActive(choiceMode&&i==index);
    }

    void DisplayLine(DialogueLine line)
    {
        bool hasLine=!string.IsNullOrWhiteSpace(line?.text);
        panel.gameObject.SetActive(hasLine||choiceMode);
        speakerLabel.gameObject.SetActive(hasLine);
        body.gameObject.SetActive(hasLine);
        if(brush!=null)brush.gameObject.SetActive(hasLine);
        speakerLabel.text=hasLine?(string.IsNullOrWhiteSpace(line.speaker)?"Aki":line.speaker):"";
        body.text=hasLine?line.text:"";
        body.maxVisibleCharacters=int.MaxValue;
        layoutDirty=true;
    }

    internal void ClearLine()
    {
        if(!active)return;
        StopTypingAudio();
        DisplayLine(null);
        characterCount=0;
        // Keep the current portrait through the small pause between lines.
    }

    internal void SetVisible(bool visible)
    {
        if(this.visible&&!visible)StopTypingAudio();
        this.visible=visible;
        if(!visible&&!active&&opening>0)Hide(true);
        if(root!=null)root.gameObject.SetActive(visible&&FocusesHud);
    }

    internal void Tick(float dt)
    {
        if(!visible||!FocusesHud)return;
        opening=Mathf.MoveTowards(opening,active?1:0,dt/Mathf.Max(.01f,speakerFadeSeconds));
        group.alpha=Mathf.SmoothStep(0,1,opening);
        if(!active)
        {
            if(opening<=0)Hide(true);
            return;
        }
        Layout();
        if(IsTyping)
        {
            int previous=body.maxVisibleCharacters;
            typed+=dt*Mathf.Max(1,charactersPerSecond);
            body.maxVisibleCharacters=Mathf.Min(characterCount,Mathf.FloorToInt(typed));
            PlayTypingPops(previous,body.maxVisibleCharacters);
        }
        Emphasize(aki,0,dt);
        Emphasize(resident,1,dt);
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

    void Emphasize(RawImage portrait,int index,float dt)
    {
        bool speakingHere=speaking==index;
        var previous=portrait.color;
        float step=dt/Mathf.Max(.01f,speakerFadeSeconds);
        float brightness=Mathf.MoveTowards(previous.r,speakingHere?1:inactiveBrightness,(1-inactiveBrightness)*step);
        float opacity=Mathf.MoveTowards(previous.a,speakingHere?1:ListenerOpacity,(1-ListenerOpacity)*step);
        if(brightness!=previous.r||opacity!=previous.a)portrait.color=PortraitTint(brightness,opacity);
    }

    static Color PortraitTint(float brightness,float opacity)=>new Color(brightness,brightness,brightness,opacity);

    void Layout()
    {
        var size=root.rect.size;
        float scale=GameOptions.Current.subtitleSize;
        if(!layoutDirty&&size==lastSize&&Mathf.Approximately(scale,lastTextScale))return;
        if(size.x<=0||size.y<=0)return;
        lastSize=size;
        lastTextScale=scale;
        layoutDirty=false;

        float width=Mathf.Min(size.x*.445f,size.y*.75f);
        float gap=size.y*.014f;
        float gutter=size.x*.026f;
        float portraitHeight=Mathf.Min(size.y*.50f,(size.x-width-2*(gap+gutter))/(2*PortraitSlotAspect));
        float portraitCenter=width*.5f+gap+portraitHeight*PortraitSlotAspect*.5f;
        SizePortrait(aki,portraitHeight,-portraitCenter);
        SizePortrait(resident,portraitHeight,portraitCenter);
        if(!panel.gameObject.activeSelf)return;

        float y=0;
        if(speakerLabel.gameObject.activeSelf)
        {
            if(brush!=null)
            {
                brush.anchoredPosition=new Vector2(0,-12*scale);
                brush.sizeDelta=new Vector2(25,6);
            }
            float nameInset=brush!=null?35:0;
            y+=PlaceLabel(speakerLabel,nameInset,y,width-nameInset,25*scale)+6;
            y+=PlaceLabel(body,0,y,width,31*scale);
        }

        if(choiceMode)
        {
            y=Mathf.Max(y+15,104*scale);
            for(int i=0;i<choices.Length;i++)
            {
                var label=choices[i];
                if(!label.gameObject.activeSelf)continue;
                float rowHeight=PlaceLabel(label,10,y,width-10,27*scale);
                if(choiceInk[i]!=null)
                {
                    var ink=choiceInk[i].rectTransform;
                    float inkWidth=label.GetPreferredValues(label.text,width-10,0).x;
                    ink.anchoredPosition=new Vector2(-7,-y-rowHeight*.61f);
                    ink.sizeDelta=new Vector2(Mathf.Min(width,inkWidth+42*scale),rowHeight+2);
                }
                y+=rowHeight+3;
            }
        }

        panel.sizeDelta=new Vector2(width,y);
        panel.anchoredPosition=new Vector2(0,Mathf.Max(size.y*.275f+(scale-1)*140,y+size.y*.036f));
    }

    static void CropPortrait(RawImage portrait,float top)
        =>portrait.uvRect=new Rect(0,PortraitBottom,1,top-PortraitBottom);

    static void SizePortrait(RawImage portrait,float height,float center)
    {
        if(portrait.texture==null)return;
        float aspect=(float)portrait.texture.width/portrait.texture.height/portrait.uvRect.height;
        portrait.rectTransform.sizeDelta=new Vector2(height*aspect,height);
        portrait.rectTransform.anchoredPosition=new Vector2(center,0);
    }

    static float PlaceLabel(TMP_Text label,float x,float y,float width,float fontSize)
    {
        label.fontSize=fontSize;
        var measurement=label.GetPreferredValues(label.text,width,0);
        float height=Mathf.Ceil(measurement.y)+2;
        label.rectTransform.anchoredPosition=new Vector2(x,-y);
        label.rectTransform.sizeDelta=new Vector2(width,height);
        return height;
    }

    static Texture2D CreateShade()
    {
        const int height=256;
        var texture=new Texture2D(1,height,TextureFormat.RGBA32,false,true)
            {name="Dialogue gradient",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var pixels=new Color32[height];
        for(int y=0;y<height;y++)
        {
            float v=(float)y/(height-1);
            float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,1,v));
            pixels[y]=new Color32(255,255,255,(byte)(alpha*202));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        return texture;
    }

    internal void Hide(bool immediate=false)
    {
        StopTypingAudio();
        active=false;
        if(!immediate&&visible&&opening>0)return;
        opening=0;
        choiceMode=false;speaking=-1;characterCount=0;typed=0;
        lastLine=null;
        layoutDirty=true;
        if(root!=null)root.gameObject.SetActive(false);
    }

    void OnDisable(){Hide(true);}
    void OnDestroy()
    {
        if(root!=null)Destroy(root.gameObject);
        if(shadeTexture!=null)Destroy(shadeTexture);
        if(portraitMaterial!=null)Destroy(portraitMaterial);
        if(choiceReveal!=null)Destroy(choiceReveal);
    }

    RawImage Portrait(string title)
    {
        var anchor=new Vector2(.5f,0);
        var rect=Rect(title,root,anchor,anchor);
        rect.pivot=anchor;
        var image=rect.gameObject.AddComponent<RawImage>();
        image.raycastTarget=false;
        if(portraitMaterial!=null)image.material=portraitMaterial;
        return image;
    }

    static RectTransform Rect(string title,Transform parent,Vector2 min,Vector2 max)
    {
        var rect=new GameObject(title,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;
        rect.anchoredPosition=Vector2.zero;rect.sizeDelta=Vector2.zero;
        return rect;
    }

    static TMP_Text Label(string title,Transform parent,TMP_FontAsset font,Color color)
    {
        var rect=Rect(title,parent,Vector2.up,Vector2.up);
        rect.pivot=Vector2.up;
        var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font=font!=null?font:TMP_Settings.defaultFontAsset;
        text.color=color;
        text.alignment=TextAlignmentOptions.TopLeft;
        text.richText=false;
        text.raycastTarget=false;
        return text;
    }
}
