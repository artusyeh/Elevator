using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class DialoguePlayer : MonoBehaviour
{
    const float ReactionDelay=.48f;
    const float ChoiceSweepSeconds=.20f,ChoiceHoldSeconds=.06f;

    sealed class Request
    {
        public DialogueEntry entry;
        public Action finished;
        public float expires;
        public float readyAt;
        public Transform speaker;
        public bool trackSpeaker;
    }

    readonly List<Request> pending = new List<Request>();
    Request current;
    int lineIndex;
    float remaining, playbackTime;
    bool inPause, suspended, voiceWasPlaying;
    Text subtitle;
    ResidentDialogueView portraits;
    Text responses;
    AudioSource voice;
    DialogueLine[] lines;
    DialogueResponse[] visibleResponses;
    bool responseOpened, waitingForResponse, inEnding;
    string lastLine;
    int responseInputFrame=-1,selectedResponse,confirmedResponse=-1;
    float confirmationTime;
    float fearCaptionUntil;

    public string CurrentId => current?.entry.id;
    public bool HasChoices => waitingForResponse&&confirmedResponse<0;
    internal bool IllustratedFocus => portraits?.FocusesHud==true;
    bool CheckingYuriTime => (CurrentId is "n2.yuri.time" or "n2.yuri.clock.live")&&
        InteractionScanner.Active?.phoneOpen==true;
    internal bool ConsumesNumberKeys => waitingForResponse||responseInputFrame==Time.frameCount;
    public DialogueControls Restrictions => current?.entry.restrict ?? DialogueControls.None;
    public bool HasMandatory => current?.entry.mandatory==true || pending.Exists(request=>request.entry.mandatory);
    public bool HasAny=>current!=null||pending.Count>0;
    public bool Has(string id) => !string.IsNullOrEmpty(id) &&
        (CurrentId == id || pending.Exists(request => request.entry.id == id));
    internal bool AllowsFearReaction=>!suspended&&current==null&&pending.Count==0;
    internal bool AllowsFearAudio=>!suspended&&current==null&&
        !pending.Exists(request=>request.entry.mandatory||request.readyAt-playbackTime<=.045f);

    internal bool TryFearCaption(string line)
    {
        if(!AllowsFearReaction||subtitle==null||!GameOptions.Current.subtitles)return false;
        subtitle.text="Aki: "+line;
        fearCaptionUntil=playbackTime+Mathf.Clamp(1+line.Length/24f,1.4f,2.3f);
        return true;
    }

    internal void ClearFearCaption()
    {
        if(fearCaptionUntil<=0)return;
        if(current==null&&subtitle!=null)subtitle.text="";
        fearCaptionUntil=0;
    }

    public void Initialize(Text label)
    {
        subtitle = label;
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0;
        GameOptions.Route(voice,"Dialogue");
        var rect = subtitle.rectTransform;
        rect.anchorMin = new Vector2(.12f, .08f);
        rect.anchorMax = new Vector2(.88f, .08f);
        rect.pivot = new Vector2(.5f, 0);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0, 126);
        rect.SetAsLastSibling();
        subtitle.alignment = TextAnchor.LowerCenter;
        subtitle.fontSize = 32;
        subtitle.supportRichText = false;
        subtitle.raycastTarget = false;
        subtitle.color = GameTypography.Current != null ? GameTypography.Current.primary : Color.white;
        var outline = subtitle.GetComponent<Outline>() ?? subtitle.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, .86f);
        outline.effectDistance = new Vector2(1.3f, -1.3f);

        var prompt = new GameObject("Dialogue responses",typeof(RectTransform),typeof(Text),typeof(Outline));
        responses=prompt.GetComponent<Text>();
        var position=responses.rectTransform;
        position.SetParent(rect.parent,false);
        position.anchorMin=new Vector2(.29f,.08f);
        position.anchorMax=new Vector2(.77f,.08f);
        position.pivot=new Vector2(.5f,0);
        position.sizeDelta=new Vector2(0,156);
        position.anchoredPosition=Vector2.zero;
        responses.font=subtitle.font;
        responses.color=subtitle.color;
        responses.alignment=TextAnchor.LowerLeft;
        responses.lineSpacing=1.16f;
        responses.supportRichText=false;
        responses.raycastTarget=false;
        var promptOutline=prompt.GetComponent<Outline>();
        promptOutline.effectColor=outline.effectColor;
        promptOutline.effectDistance=outline.effectDistance;
        responses.enabled=false;
        portraits=gameObject.AddComponent<ResidentDialogueView>();
        portraits.Initialize(subtitle);
    }

    public bool Enqueue(DialogueEntry entry, Action finished, Transform speaker=null)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.lines == null ||
            !Array.Exists(entry.lines, line => line != null && !string.IsNullOrWhiteSpace(line.text)))
            return false;
        ClearFearCaption();
        // Two sources may ask for the same line. One playback satisfies both callbacks.
        var duplicate = CurrentId == entry.id && current.speaker==speaker ? current :
            pending.Find(request => request.entry.id == entry.id && request.speaker==speaker);
        if (duplicate != null)
        {
            duplicate.finished += finished;
            return true;
        }
        float readyAt=playbackTime+(IsAkiReaction(entry,speaker)?ReactionDelay:0);
        pending.Add(new Request { entry = entry, finished = finished, readyAt=readyAt, expires = readyAt + 6,
            speaker=speaker,trackSpeaker=speaker!=null });
        return true;
    }

    static bool IsAkiReaction(DialogueEntry entry,Transform speaker)
    {
        if(entry.id=="opening")return false;
        var first=Array.Find(entry.lines,line=>line!=null&&!string.IsNullOrWhiteSpace(line.text));
        if(first==null||!IsAkiLine(first,speaker==null))return false;
        return entry.category==DialogueCategory.Reaction||
            speaker==null&&!Array.Exists(entry.lines,line=>line!=null&&!string.IsNullOrWhiteSpace(line.text)&&
                !IsAkiLine(line,true));
    }

    // The first night's internal monologue deliberately has no speaker label.
    static bool IsAkiLine(DialogueLine line,bool allowUnlabelled)
        =>string.Equals(line.speaker,"Aki",StringComparison.OrdinalIgnoreCase)||
            allowUnlabelled&&string.IsNullOrWhiteSpace(line.speaker);

    public void DropOptional()
    {
        ClearFearCaption();
        pending.RemoveAll(request => !request.entry.mandatory);
        if (current != null && !current.entry.mandatory) StopCurrent();
    }

    public void Clear()
    {
        ClearFearCaption();
        pending.Clear();
        StopCurrent(true);
        SetSuspended(false);
    }

    public void SetSuspended(bool value)
    {
        if (suspended == value) return;
        suspended = value;
        RefreshVisibility();
        if (voice == null) return;
        if (value)
        {
            voiceWasPlaying = voice.isPlaying;
            if (voiceWasPlaying) voice.Pause();
        }
        else if (voiceWasPlaying) voice.UnPause();
    }

    void RefreshVisibility()
    {
        bool showPlainText=!suspended&&(portraits?.Active!=true||CheckingYuriTime);
        if(subtitle!=null)subtitle.enabled=showPlainText&&(GameOptions.Current.subtitles||CurrentId=="opening");
        if(responses!=null)responses.enabled=showPlainText&&waitingForResponse;
        portraits?.SetVisible(!suspended&&InteractionScanner.Active?.phoneOpen!=true);
    }

    void StopCurrent(bool immediately=false)
    {
        current = null;
        portraits?.Hide(immediately);
        if (subtitle != null)
        {
            subtitle.text = "";
            subtitle.rectTransform.anchoredPosition=Vector2.zero;
        }
        if(responses!=null){responses.enabled=false;responses.text="";}
        visibleResponses=null;
        waitingForResponse=false;
        confirmedResponse=-1;
        lastLine=null;
        if (voice != null) voice.Stop();
        voiceWasPlaying = false;
    }

    void Update()
    {
        if(subtitle==null)return;
        subtitle.fontSize=Mathf.RoundToInt(32*GameOptions.Current.subtitleSize);
        responses.fontSize=Mathf.RoundToInt(29*GameOptions.Current.subtitleSize);
        RefreshVisibility();
        if(suspended)return;
        float dt=Mathf.Min(Time.unscaledDeltaTime,.10f);
        playbackTime += dt;
        if(fearCaptionUntil>0&&playbackTime>=fearCaptionUntil)ClearFearCaption();
        pending.RemoveAll(request => (!RetainNarrative(request) && request.expires < playbackTime) || OutOfRange(request));
        if(current!=null&&OutOfRange(current))
        {
            string id=CurrentId;
            StopCurrent();
            StoryDirector.Active?.Publish(StoryEventKind.DialogueLeft,id);
        }
        int next = -1;
        for (int i = 0; i < pending.Count; i++)
            if (pending[i].readyAt<=playbackTime &&
                (next < 0 || pending[i].entry.priority > pending[next].entry.priority)) next = i;
        if (next >= 0 && (current == null ||
            (!RetainNarrative(current) && pending[next].entry.priority > current.entry.priority)))
        {
            StopCurrent();
            current = pending[next];
            pending.RemoveAt(next);
            var begun=current;
            StoryDirector.Active?.Publish(StoryEventKind.DialogueStarted,begun.entry.id);
            if(current==begun)
            {
                responseOpened=false;
                inEnding=false;
                portraits.Begin(begun.entry,begun.trackSpeaker);
                StartLines(begun.entry.lines);
            }
            return;
        }
        portraits.Tick(dt);
        if (current == null) return;
        if(waitingForResponse)
        {
            ReadResponses(dt);
            return;
        }
        remaining -= dt;
        if (remaining > 0 || (portraits.IsTyping&&!CheckingYuriTime)) return;
        var line = lines[lineIndex];
        if (!inPause && line.pauseAfter > 0)
        {
            subtitle.text = "";
            portraits.ClearLine();
            inPause = true;
            remaining = line.pauseAfter;
        }
        else NextLine();
    }

    static bool RetainNarrative(Request request)=>request.entry.mandatory||request.trackSpeaker||
        request.entry.category==DialogueCategory.Narrative;

    static bool OutOfRange(Request request)
    {
        if(!request.trackSpeaker)return false;
        if(request.speaker==null||!request.speaker.gameObject.activeInHierarchy)return true;
        var player=InteractionScanner.Active;
        float range=request.entry.leaveDistance;
        return range>0 && player!=null &&
            (player.transform.position-request.speaker.position).sqrMagnitude>range*range;
    }

    void StartLines(DialogueLine[] sequence)
    {
        lines=sequence??Array.Empty<DialogueLine>();
        lineIndex=-1;
        NextLine();
    }

    void NextLine()
    {
        while (++lineIndex < lines.Length)
        {
            var line = lines[lineIndex];
            if (line == null || string.IsNullOrWhiteSpace(line.text)) continue;
            inPause = false;
            subtitle.text = string.IsNullOrWhiteSpace(line.speaker) ? line.text : line.speaker + ": " + line.text;
            lastLine=subtitle.text;
            remaining = line.seconds > 0 ? line.seconds : Mathf.Clamp(1 + line.text.Length / 19f, 1.6f, 8);
            if (line.voice != null)
            {
                voice.PlayOneShot(line.voice);
                remaining = Mathf.Max(remaining, line.voice.length);
            }
            if(portraits.Active)
            {
                portraits.ShowLine(line);
                remaining=Mathf.Max(remaining,portraits.RevealSeconds+1.2f);
            }
            RefreshVisibility();
            return;
        }
        var prompt=current.entry.response;
        if(!responseOpened && prompt?.choices!=null)
        {
            responseOpened=true;
            var choices=new List<DialogueResponse>(3);
            foreach(var choice in prompt.choices)
                if(choice!=null&&!string.IsNullOrWhiteSpace(choice.id)&&!string.IsNullOrWhiteSpace(choice.label))
                {
                    choices.Add(choice);
                    if(choices.Count==3)break;
                }
            if(choices.Count>0)
            {
                visibleResponses=choices.ToArray();
                waitingForResponse=true;
                selectedResponse=0;
                remaining=prompt.seconds;
                subtitle.text=lastLine;
                subtitle.rectTransform.anchoredPosition=Vector2.up*(42*choices.Count+8);
                var display=new string[choices.Count];
                for(int i=0;i<choices.Count;i++)display[i]=(i+1)+"   "+choices[i].label;
                responses.text=string.Join("\n",display);
                if(portraits.Active)portraits.ShowChoices(visibleResponses);
                RefreshVisibility();
                return;
            }
        }
        if(responseOpened&&!inEnding&&prompt?.ending?.Length>0)
        {
            inEnding=true;
            StartLines(prompt.ending);
            return;
        }
        var finished=current.finished;
        StopCurrent();
        finished?.Invoke();
    }

    void ReadResponses(float dt)
    {
        if(confirmedResponse>=0)
        {
            confirmationTime+=dt;
            portraits.SetChoiceSweep(confirmationTime/ChoiceSweepSeconds);
            if(confirmationTime>=ChoiceSweepSeconds+ChoiceHoldSeconds||!portraits.ChoicesVisible)
                ResolveResponse(visibleResponses[confirmedResponse]);
            return;
        }

        var keyboard=Keyboard.current;
        var selected=EventSystem.current?.currentSelectedGameObject;
        bool editing=selected!=null&&(selected.GetComponent<InputField>()!=null||
            selected.GetComponent<TMPro.TMP_InputField>()!=null);
        if(keyboard!=null&&!editing)
        {
            for(int i=0;i<visibleResponses.Length;i++)
                if(keyboard[Key.Digit1+i].wasPressedThisFrame||keyboard[Key.Numpad1+i].wasPressedThisFrame)
                {
                    responseInputFrame=Time.frameCount;
                    ConfirmChoice(i);
                    return;
                }
            if(portraits.ChoicesVisible)
            {
                int count=visibleResponses.Length;
                int direction=keyboard.upArrowKey.wasPressedThisFrame?-1:keyboard.downArrowKey.wasPressedThisFrame?1:0;
                if(direction!=0)
                {
                    selectedResponse=(selectedResponse+count+direction)%count;
                    portraits.FocusChoice(selectedResponse);
                }
                if(keyboard.enterKey.wasPressedThisFrame||keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    ConfirmChoice(selectedResponse);
                    return;
                }
            }
        }
        if(current.entry.response.seconds>0&&(remaining-=dt)<=0)ResolveResponse(null);
    }

    void ConfirmChoice(int index)
    {
        if(portraits.BeginChoiceConfirmation(index))
        {
            confirmedResponse=index;
            confirmationTime=0;
        }
        else ResolveResponse(visibleResponses[index]);
    }

    internal void ResolvePhysicalResponse(string response)
    {
        if(!waitingForResponse||confirmedResponse>=0)return;
        ResolveResponse(new DialogueResponse{id=response});
    }

    void ResolveResponse(DialogueResponse response)
    {
        var request=current;
        waitingForResponse=false;
        confirmedResponse=-1;
        responses.enabled=false;
        responses.text="";
        subtitle.rectTransform.anchoredPosition=Vector2.zero;
        subtitle.text="";
        var story=StoryDirector.Active;
        if(response==null)story?.Publish(StoryEventKind.DialogueSilence,request.entry.id);
        else
        {
            story?.Publish(StoryEventKind.DialogueResponse,request.entry.id,response.id);
            if(response.continues&&current==request)
                story?.Publish(StoryEventKind.DialogueContinued,request.entry.id,response.id);
        }
        // A fatal response clears the queue synchronously.
        if(current==request)StartLines(response==null ? request.entry.response.onSilence : response.lines);
    }
}
