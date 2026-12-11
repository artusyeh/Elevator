using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public sealed class GameShell : MonoBehaviour
{
    public const string TitleScene="Main Menu";
    public static GameShell Active {get;private set;}
    public static bool Paused=>Active!=null&&Active.paused;
    public static bool ConsumedEscape=>Active!=null&&Active.escapeFrame==Time.frameCount;
    enum Page { Home, Settings, Controls, Credits, Confirm, Death }
    PresentationTheme theme;
    Canvas canvas;
    RectTransform panel;
    Page page;
    bool title,paused;
    int deathNight;
    Action retryDeath;
    Material deathBrush;
    int escapeFrame=-1, tab;
    float saveAt=-1, timeBeforePause;
    bool audioWasPaused, priorMenu, priorCursor;
    CursorLockMode priorLock;
    Action confirmed;
    string confirmation, message;
    readonly List<Selectable> entries=new List<Selectable>();
    public string CurrentPage=>page.ToString();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()=>Active=null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
#if !ELEVATOR_APARTMENT_SHOWCASE
        if(Active!=null||PresentationTheme.Current==null)return;
        var host=new GameObject("Game Menu");
        DontDestroyOnLoad(host);
        host.AddComponent<GameShell>();
#endif
    }
    void Awake()
    {
        Active=this;
        theme=PresentationTheme.Current;
        canvas=PresentationUI.Canvas(gameObject,900);
        SceneManager.sceneLoaded+=SceneChanged;
        SceneChanged(SceneManager.GetActiveScene(),LoadSceneMode.Single);
    }
    void OnDestroy(){SceneManager.sceneLoaded-=SceneChanged;if(deathBrush!=null)Destroy(deathBrush);if(Active==this)Active=null;}
    void Start()=>GameOptions.Apply();
    void OnApplicationQuit(){if(saveAt>=0)GameOptions.Save();}
    void SceneChanged(Scene scene,LoadSceneMode mode)
    {
        if(mode==LoadSceneMode.Additive)return;
        title=scene.name==TitleScene;
        retryDeath=null;
        if(deathBrush!=null){Destroy(deathBrush);deathBrush=null;}
        if(page==Page.Death)page=Page.Home;
        if(paused)ReleasePause();
        if(title){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;Show(Page.Home);}
        else canvas.gameObject.SetActive(false);
    }
    void Update()
    {
        if(saveAt>=0&&Time.unscaledTime>=saveAt){GameOptions.Save();saveAt=-1;}
        if(GameTransitions.Busy)return;
        var keys=Keyboard.current;
        if(keys==null)return;
#if UNITY_EDITOR || ELEVATOR_PLAYTEST_SHORTCUTS
        var chapter=keys.digit5Key.wasPressedThisFrame?1:keys.digit6Key.wasPressedThisFrame?2:
            keys.digit7Key.wasPressedThisFrame?3:keys.digit8Key.wasPressedThisFrame?4:
            keys.digit9Key.wasPressedThisFrame?5:keys.digit0Key.wasPressedThisFrame?6:
            keys.minusKey.wasPressedThisFrame?7:0;
        var focus=InteractionScanner.Active;
        if(chapter>0&&(page==Page.Death||StoryDirector.Active?.FatalSequenceActive!=true)&&
            (!title&&!paused||page==Page.Home)&&
            (focus==null||!focus.phoneOpen&&!focus.documentOpen)&&
            StoryDirector.Active?.Dialogue?.ConsumesNumberKeys!=true)
        {
            if(paused)Resume();
            canvas.gameObject.SetActive(false);
            StoryDirector.EnsureRuntime()?.StartPlaytestNight(chapter);
            return;
        }
#endif
        if(page==Page.Death||StoryDirector.Active?.FatalSequenceActive==true)return;
        if(!keys.escapeKey.wasPressedThisFrame)return;
        var scanner=InteractionScanner.Active;
        if(title||paused)
        {
            escapeFrame=Time.frameCount;
            Back();
        }
        else if(StoryDirector.Active!=null&&scanner!=null&&!scanner.phoneOpen&&!scanner.documentOpen)
        {
            escapeFrame=Time.frameCount;
            OpenPause();
        }
    }
    public void OpenPause()
    {
        if(title||paused||GameTransitions.Busy||StoryDirector.Active==null||StoryDirector.Active.FatalSequenceActive)return;
        var scanner=InteractionScanner.Active;
        priorMenu=scanner!=null&&scanner.menuOpen;
        priorLock=Cursor.lockState;priorCursor=Cursor.visible;
        timeBeforePause=Time.timeScale;audioWasPaused=AudioListener.pause;
        paused=true;
        Time.timeScale=0;AudioListener.pause=true;
        if(scanner!=null)scanner.SetMenuOpen(true);
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        Show(Page.Home);
    }
    void ReleasePause()
    {
        paused=false;
        Time.timeScale=timeBeforePause;AudioListener.pause=audioWasPaused;
        var scanner=InteractionScanner.Active;
        if(scanner!=null)scanner.SetMenuOpen(priorMenu);
        Cursor.lockState=priorLock;Cursor.visible=priorCursor;
    }
    public void Resume()
    {
        if(!paused)return;
        ReleasePause();
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
        canvas.gameObject.SetActive(false);
    }
    void Back()
    {
        if(page==Page.Home){if(paused)Resume();return;}
        Show(Page.Home);
    }
    void EnsureEvents()
    {
        if(EventSystem.current!=null)return;
        var receiver=new GameObject("Menu Event System",typeof(EventSystem));
        SceneManager.MoveGameObjectToScene(receiver,title?SceneManager.GetSceneByName(TitleScene):SceneManager.GetActiveScene());
        receiver.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }
    void Show(Page next)
    {
        page=next;
        EnsureEvents();
        canvas.gameObject.SetActive(true);
        if(panel!=null){panel.gameObject.SetActive(false);Destroy(panel.gameObject);}
        entries.Clear();
        panel=PresentationUI.Fill(next.ToString(),canvas.transform);
        bool home=page==Page.Home;
        var dim=PresentationUI.Ink(PresentationUI.Fill("Green-black falloff",panel),home?theme.shade:null,
            page==Page.Death?new Color(.034f,.020f,.019f,1):
                home?new Color(1,1,1,title?.95f:.83f):new Color(.034f,.048f,.043f,.96f));
        if(home)Home();
        else if(page==Page.Death)Death();
        else
        {
            string heading=page==Page.Confirm?"THE ELEVATOR":page.ToString().ToUpperInvariant();
            Label("Section",heading,.10f,.85f,.8f,76,theme.logo,theme.paper);
            Rule(.10f,.80f,.8f);
            switch(page)
            {
                case Page.Settings:Settings();break;
                case Page.Controls:Controls();break;
                case Page.Credits:Credits();break;
                case Page.Confirm:Confirmation();break;
            }
        }
        var group=panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha=0;
        StartCoroutine(Appear(group));
        var first=page==Page.Settings&&tab<entries.Count?entries[tab]:entries.FirstOrDefault(item=>item.IsInteractable());
        if(first!=null)EventSystem.current.SetSelectedGameObject(first.gameObject);
    }
    System.Collections.IEnumerator Appear(CanvasGroup group)
    {
        while(group!=null&&group.alpha<1){group.alpha=Mathf.MoveTowards(group.alpha,1,Time.unscaledDeltaTime*8);yield return null;}
    }
    internal void ShowDeath(int night,Action retry)
    {
        deathNight=night;
        retryDeath=retry;
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        Show(Page.Death);
    }
    void Death()
    {
        var field=PresentationUI.Ink(PresentationUI.Fill("Dry ink field",panel),theme.shade,new Color(.71f,.55f,.51f,.28f));
        field.raycastTarget=false;
        Label("Current night","NIGHT "+GameTransitions.Roman(deathNight),.09f,.746f,.7f,31,theme.smallCaps,theme.muted);
        Label("Death heading","YOU DIED",.087f,.627f,.82f,79,theme.serif,theme.paper);
        var brush=PresentationUI.Ink(Row("Ending brush",.092f,.54f,.52f,12),theme.brush,theme.ink);
        deathBrush=PresentationUI.RevealMaterial(brush);
        if(deathBrush!=null)StartCoroutine(RevealDeathBrush(deathBrush));
        Button("Try Again","Try Again",.099f,.416f,.42f,()=>retryDeath?.Invoke(),retryDeath!=null,theme.paper,37);
    }
    System.Collections.IEnumerator RevealDeathBrush(Material brush)
    {
        float time=0;
        while(brush!=null&&time<.86f)
        {
            time+=Time.unscaledDeltaTime;
            brush.SetFloat("_Sweep",Mathf.Clamp01(time/.86f));
            yield return null;
        }
    }
    void Home()
    {
        if(title)
        {
            Label("THE","THE",.065f,.779f,.45f,61,theme.logo,theme.paper);
            Label("ELEVATOR","ELEVATOR",.06125f,.6733f,.45f,157,theme.logo,theme.paper);
            Rule(.065f,.562f,.28f);
            bool exists=GameProgress.TryRead(out var progress);
            bool available=exists&&Resources.Load<NightDefinition>("Narrative/Night "+progress.currentNight)!=null;
            Button("Continue",exists?"Continue — Night "+GameTransitions.Roman(progress.currentNight):"Continue",
                .074f,.466f,.39f,()=>BeginChapter(progress.currentNight),available);
            Button("New Game","New Game",.074f,.398f,.34f,()=>{if(exists)Confirm("Start a new game and replace your chapter progress?",NewGame);else NewGame();});
            Button("Settings","Settings",.074f,.330f,.34f,OpenSettings);
            Button("Controls","Controls",.074f,.262f,.34f,()=>Show(Page.Controls));
            Button("Credits","Credits",.074f,.194f,.34f,()=>Show(Page.Credits));
            Button("Exit Game","Exit Game",.074f,.126f,.34f,()=>Confirm("Exit The Elevator?",Application.Quit));
        }
        else
        {
            Label("Paused","PAUSED",.07f,.76f,.4f,104,theme.logo,theme.paper);
            Rule(.073f,.67f,.28f);
            Button("Resume","Resume",.080f,.56f,.37f,Resume);
            Button("Settings","Settings",.080f,.483f,.37f,OpenSettings);
            Button("Controls","Controls",.080f,.406f,.37f,()=>Show(Page.Controls));
            Button("Restart Night","Restart Night",.080f,.329f,.4f,()=>Leave(()=>BeginChapter(StoryDirector.Active.state.night)));
            Button("Return to Main Menu","Return to Main Menu",.080f,.252f,.45f,()=>Leave(ReturnToTitle));
            Button("Exit Game","Exit Game",.080f,.175f,.37f,()=>Leave(Application.Quit));
        }
        if(!string.IsNullOrEmpty(message))Label("Status",message,.073f,.064f,.49f,26,theme.serif,theme.muted);
    }
    void OpenSettings(){tab=0;Show(Page.Settings);}
    void NewGame()
    {
        if(GameProgress.NewGame()){BeginChapter(1);return;}
        message="Chapter progress could not be saved.";
        Show(Page.Home);
    }
    void BeginChapter(int night)
    {
        if(GameTransitions.Busy||Resources.Load<NightDefinition>("Narrative/Night "+night)==null)return;
        if(paused)Resume();
        canvas.gameObject.SetActive(false);
        StoryDirector.EnsureRuntime()?.StartNight(night);
    }
    internal void ReturnToTitle()
    {
        if(paused)Resume();
        var story=StoryDirector.Active;
        if(story!=null){story.DiscardTemporaryCheckpoint();Destroy(story.gameObject);}
        canvas.gameObject.SetActive(false);
        GameTransitions.Load(TitleScene,page==Page.Death?LoadingStyle.Brush:LoadingStyle.Indicator);
    }
    void Leave(Action action)=>Confirm("Progress made during this night will be lost.",action);
    void Confirm(string question,Action action){confirmation=question;confirmed=action;Show(Page.Confirm);}
    void Confirmation()
    {
        Label("Question",confirmation,.11f,.60f,.75f,42,theme.serif,theme.paper);
        Button("Back","Back",.11f,.43f,.23f,Back);
        Button("Confirm","Confirm",.36f,.43f,.24f,()=>confirmed?.Invoke());
    }
    void Settings()
    {
        string[] tabs={"Audio","Display","Controls","Accessibility"};
        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            Button(tabs[i]+" section",tabs[i],.112f+i*.197f,.731f,.182f,()=>{tab=index;Show(Page.Settings);},true,tab==i?theme.paper:theme.muted,34);
        }
        Rule(.10f,.674f,.80f);
        var values=GameOptions.Current;
        float y=.598f;
        switch(tab)
        {
            case 0:
                Slider("Master volume",y,0,1,values.master,v=>values.master=v);
                Slider("Music volume",y-.093f,0,1,values.music,v=>values.music=v);
                Slider("Sound effects",y-.186f,0,1,values.effects,v=>values.effects=v);
                Slider("Ambient volume",y-.279f,0,1,values.ambient,v=>values.ambient=v);
                Slider("Dialogue volume",y-.372f,0,1,values.dialogue,v=>values.dialogue=v);
                break;
            case 1:
                Cycle("Resolution",y,Resolution(),ChangeResolution);
                Cycle("Display mode",y-.076f,Screen.fullScreenMode==FullScreenMode.Windowed?"Windowed":"Fullscreen",()=>
                    values.display=(int)(Screen.fullScreenMode==FullScreenMode.Windowed?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed));
                var names=QualitySettings.names;
                if(names.Length>1)Cycle("Graphics quality",y-.152f,names[QualitySettings.GetQualityLevel()],
                    ()=>values.quality=(QualitySettings.GetQualityLevel()+1)%names.Length);
                Slider("Brightness",y-.228f,-.65f,.65f,values.brightness,v=>values.brightness=v,v=>v.ToString("+0.00;-0.00;0.00"));
                Cycle("VSync",y-.304f,QualitySettings.vSyncCount>0?"On":"Off",()=>values.vsync=QualitySettings.vSyncCount>0?0:1);
                Cycle("Frame-rate limit",y-.380f,values.fps>0?values.fps+" FPS":"Unlimited",
                    ()=>values.fps=Next(new[]{30,60,120,0},values.fps));
                break;
            case 2:
                Slider("Mouse sensitivity",y,.25f,2.5f,values.sensitivity,v=>values.sensitivity=v,v=>v.ToString("0.00")+"×");
                Cycle("Invert mouse Y",y-.10f,values.invertY?"On":"Off",()=>values.invertY=!values.invertY,false);
                break;
            default:
                Cycle("Subtitles",y,values.subtitles?"On":"Off",()=>values.subtitles=!values.subtitles,false);
                Slider("Subtitle size",y-.076f,.8f,1.5f,values.subtitleSize,v=>values.subtitleSize=v);
                Slider("Camera shake",y-.152f,0,1,values.shake,v=>values.shake=v);
                Cycle("Reduced flashing",y-.228f,values.reducedFlashing?"On":"Off",()=>values.reducedFlashing=!values.reducedFlashing,false);
                Cycle("Motion Blur",y-.304f,values.disableMotionBlur?"Off":"On",()=>values.disableMotionBlur=!values.disableMotionBlur,false);
                Cycle("Walking Motion",y-.380f,values.disableWalkingMotion?"Off":"On",()=>values.disableWalkingMotion=!values.disableWalkingMotion,false);
                Cycle("Replace required spins",y-.456f,values.avoidRequiredSpins?"On":"Off",()=>values.avoidRequiredSpins=!values.avoidRequiredSpins,false);
                break;
        }
        Button("Back","Back",.11f,.092f,.21f,Back,true,theme.muted,35);
        Button("Restore Defaults","Restore Defaults",.62f,.092f,.28f,()=>{GameOptions.RestoreDefaults();Show(Page.Settings);},true,theme.muted,35);
    }
    static int Next(int[] list,int value)=>list[(Array.IndexOf(list,value)+1)%list.Length];
    static string Resolution()=>$"{Screen.width} × {Screen.height}";
    static void ChangeResolution()
    {
        var choices=Screen.resolutions.Select(value=>(value.width,value.height)).Distinct().ToList();
        if(choices.Count<=1)choices=new List<(int,int)>{(1280,720),(1600,900),(1920,1080)};
        int position=choices.IndexOf((Screen.width,Screen.height));
        var next=choices[(position+1)%choices.Count];
        GameOptions.Current.width=next.Item1;GameOptions.Current.height=next.Item2;
        GameOptions.Current.display=(int)Screen.fullScreenMode;
    }
    void Cycle(string name,float y,string value,Action apply,bool display=true)
    {
        Label(name+" label",name,.12f,y,.37f,37,theme.serif,theme.paper);
        Button(name,value+"   ›",.57f,y,.31f,()=>{apply();ChangedValue(display);StartCoroutine(Redraw());},true,theme.paper,36);
    }
    System.Collections.IEnumerator Redraw()
    {
        string selected=EventSystem.current?.currentSelectedGameObject?.name;
        yield return null;
        if(page!=Page.Settings)yield break;
        Show(Page.Settings);
        var match=entries.Find(item=>item.name==selected);
        if(match!=null)EventSystem.current.SetSelectedGameObject(match.gameObject);
    }
    void Slider(string name,float y,float min,float max,float value,Action<float> assign,Func<float,string> display=null)
    {
        display??=v=>Mathf.RoundToInt(v*100)+"%";
        Label(name+" label",name,.12f,y,.35f,37,theme.serif,theme.paper);
        var readout=Label(name+" value",display(value),.80f,y,.088f,34,theme.smallCaps,theme.paper);
        readout.alignment=TextAnchor.MiddleRight;
        var row=Row(name,.51f,y,.267f,54);
        var hit=row.gameObject.AddComponent<Image>();hit.color=Color.clear;
        var slider=row.gameObject.AddComponent<Slider>();slider.transition=Selectable.Transition.None;
        InkFocus(row);
        var track=PresentationUI.Rect("Engraved track",row,new Vector2(.03f,.5f),new Vector2(.97f,.5f),Vector2.zero,new Vector2(0,4));
        PresentationUI.Ink(track,theme.track,new Color(.50f,.49f,.41f,.65f));
        for(int i=0;i<11;i++)
        {
            var tick=PresentationUI.Rect("Etched tick",track,new Vector2(i/10f,.5f),new Vector2(i/10f,.5f),
                new Vector2(0,-8),new Vector2(i%5==0?1.6f:1.15f,i%5==0?13:7+(i%3)));
            tick.localRotation=Quaternion.Euler(0,0,(i%3-1)*3);
            PresentationUI.Ink(tick,null,new Color(.68f,.66f,.56f,i%5==0?.70f:.53f));
        }
        var fillArea=PresentationUI.Rect("Oil-ink fill channel",track,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
        var fill=PresentationUI.Ink(PresentationUI.Rect("Oil ink",fillArea,Vector2.zero,Vector2.one,Vector2.zero,new Vector2(0,8)),
            theme.track,theme.paper);
        var travel=PresentationUI.Rect("Handle travel",row,new Vector2(.03f,0),new Vector2(.97f,1),Vector2.zero,Vector2.zero);
        var hand=PresentationUI.Rect("Carved handle",travel,Vector2.zero,Vector2.one,Vector2.zero,new Vector2(22,0));
        var diamond=PresentationUI.Rect("Diamond",hand,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(11,11));
        diamond.localRotation=Quaternion.Euler(0,0,45);
        PresentationUI.Ink(diamond,null,new Color(.25f,.22f,.19f,.90f));
        PresentationUI.Ink(PresentationUI.Rect("Carved face",diamond,Vector2.zero,Vector2.one,new Vector2(-.5f,.5f),new Vector2(-2,-2)),
            null,theme.paper);
        slider.fillRect=fill.rectTransform;slider.handleRect=hand;slider.targetGraphic=hit;
        slider.minValue=min;slider.maxValue=max;slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(next=>{assign(next);readout.text=display(next);ChangedValue(false);});
        entries.Add(slider);
    }
    void ChangedValue(bool display)
    {
        GameOptions.Apply(display);
        saveAt=Time.unscaledTime+.18f;
    }
    void Controls()
    {
        var keys=new[]{("W A S D","Move",""),("Mouse","Look",""),("E","Interact",""),("Q","Knock",""),
            ("","Phone","Tab_Key_Dark"),("F","Flashlight",""),("Shift","Sprint",""),("Ctrl","Crouch",""),
            ("","Drag to rotate an inspected object","Mouse_Left_Key_Dark"),("","Back / Pause","Esc_Key_Dark")
#if UNITY_EDITOR || ELEVATOR_PLAYTEST_SHORTCUTS
            ,("5–8","Start Nights I–IV",""),("9 / 0 / −","Start Nights V / VI / VII","")
#endif
        };
        float spacing=keys.Length>10?.0525f:.068f;
        for(int i=0;i<keys.Length;i++)
        {
            var (key,description,icon)=keys[i];
            float y=.726f-i*spacing;
            var glyph=string.IsNullOrEmpty(icon)?null:InputHint.Load(icon);
            if(glyph!=null)
            {
                var badge=PresentationUI.Rect("Input icon",panel,new Vector2(.135f,y),new Vector2(.135f,y),Vector2.zero,new Vector2(62,38));
                var image=badge.gameObject.AddComponent<Image>();image.sprite=glyph;image.preserveAspect=true;image.raycastTarget=false;
            }
            else Label("Key "+key,key,.11f,y,.18f,33,theme.smallCaps,theme.muted);
            Label(description,description,.30f,y,.62f,37,theme.serif,theme.paper);
        }
        Button("Back","Back",.11f,.085f,.25f,Back);
    }
    void Credits()
    {
        Label("Game","The Elevator",.11f,.686f,.7f,55,theme.serif,theme.paper);
        Label("Title font","Road Rage  /  The Road Rage Project Authors",.11f,.576f,.76f,37,theme.serif,theme.paper);
        Label("Menu fonts","IM Fell English  /  Igino Marini",.11f,.498f,.76f,37,theme.serif,theme.paper);
        Label("Character art","Visitor, resident and cat models  /  vinish.dev · CC BY 4.0",.11f,.420f,.76f,37,theme.serif,theme.paper);
        Label("Cat recordings","Zabuhailo and BigSoundBank.com  /  CC0",.11f,.342f,.76f,37,theme.serif,theme.paper);
        Label("Aki reactions","Aki reaction recordings  /  AderuMoro on Freesound · CC BY 4.0 · edited",.11f,.264f,.83f,34,theme.serif,theme.paper);
        Button("Back","Back",.11f,.16f,.25f,Back);
    }
    Text Label(string name,string value,float x,float y,float width,int size,Font font,Color color)
    {
        var rect=Row(name,x,y,width,size*1.18f);
        var label=PresentationUI.Text(rect,font,value,size,color);
        label.horizontalOverflow=HorizontalWrapMode.Overflow;
        label.verticalOverflow=VerticalWrapMode.Overflow;
        return label;
    }
    RectTransform Row(string name,float x,float y,float width,float height)
    {
        var rect=PresentationUI.Rect(name,panel,new Vector2(x,y),new Vector2(x+width,y),Vector2.zero,new Vector2(0,height));
        return rect;
    }
    void Rule(float x,float y,float width)=>PresentationUI.Ink(Row("Engraved rule",x,y,width,3),theme.brush,theme.muted);
    void Button(string key,string value,float x,float y,float width,Action action,bool enabled=true,Color? color=null,int size=43)
    {
        var row=Row(key,x,y,width,60);
        var hit=row.gameObject.AddComponent<Image>();hit.color=Color.clear;
        var button=row.gameObject.AddComponent<Button>();button.transition=Selectable.Transition.None;button.targetGraphic=hit;
        button.interactable=enabled;
        if(enabled)InkFocus(row);
        PresentationUI.Text(PresentationUI.Fill("Option lettering",row),theme.serif,value,size,
            enabled?color??theme.paper:new Color(.49f,.49f,.45f));
        button.onClick.AddListener(action.Invoke);
        entries.Add(button);
    }
    void InkFocus(RectTransform row)
    {
        var effect=PresentationUI.Rect("Dry brush selection",row,Vector2.zero,Vector2.one,new Vector2(-5,0),new Vector2(15,10));
        var ink=PresentationUI.Ink(effect,theme.brush,new Color(.47f,.11f,.095f,.70f));
        effect.SetAsFirstSibling();
        var mark=row.gameObject.AddComponent<InkSelection>();
        mark.impression=ink;
    }
}
