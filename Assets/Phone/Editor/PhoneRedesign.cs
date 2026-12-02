using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

public static partial class ApartmentBuilder
{
    static PhoneUiTheme phoneTheme;
    static PhoneIcon Shape(string name,Transform parent,Vector2 size,Vector2 at,Color color,PhoneIcon.Symbol symbol=PhoneIcon.Symbol.RoundedRect,float radius=.16f)
    {var r=PhoneRect(name,parent,size,at);var g=r.gameObject.AddComponent<PhoneIcon>();g.symbol=symbol;g.color=color;g.cornerRadius=radius;g.raycastTarget=false;return g;}
    static Text Copy(string name,Transform parent,string value,Vector2 size,Vector2 at,int pixels=34,bool bold=false,Color? tint=null,TextAnchor align=TextAnchor.MiddleLeft)
    {var text=PhoneText(name,parent,value,size,at,pixels,align);text.font=phoneTheme.font;text.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;text.color=tint??phoneTheme.text;text.verticalOverflow=VerticalWrapMode.Truncate;return text;}
    static PhoneNavigationButton Nav(string name,Transform parent,Vector2 size,Vector2 at,PhoneNavigationButton.Action action,PhoneApplications.Page page=PhoneApplications.Page.Home,Color? color=null)
    {
        var graphic=Shape(name,parent,size,at,color??Color.clear);graphic.raycastTarget=true;var button=graphic.gameObject.AddComponent<Button>();button.targetGraphic=graphic;button.navigation=new Navigation{mode=Navigation.Mode.None};
        var c=button.colors;c.highlightedColor=new Color(.8f,.87f,.91f);c.pressedColor=new Color(.60f,.7f,.75f);button.colors=c;if(action==PhoneNavigationButton.Action.Conversation)button.transition=Selectable.Transition.None;
        var nav=graphic.gameObject.AddComponent<PhoneNavigationButton>();nav.action=action;nav.page=page;return nav;
    }
    static void Divider(Transform parent,float y){PhoneImage("Divider",parent,new Vector2(680,3),new Vector2(0,y),new Color(.15f,.19f,.21f));}
    static RectTransform AppPage(Transform screen,string name,string title,List<PhoneApplications.ScreenPage> pages,PhoneApplications.Page page)
    {
        var root=PhoneRect(name,screen,new Vector2(800,1600),Vector2.zero);PhoneImage("App Background",root,new Vector2(800,1600),Vector2.zero,phoneTheme.background);
        var back=Nav("Back",root,new Vector2(80,90),new Vector2(-335,625),PhoneNavigationButton.Action.Back);Shape("Back Icon",back.transform,new Vector2(42,42),Vector2.zero,phoneTheme.accent,PhoneIcon.Symbol.Back);
        Copy("App Title",root,title,new Vector2(585,80),new Vector2(35,625),43,true);Divider(root,565);
        pages.Add(new PhoneApplications.ScreenPage{page=page,root=root.gameObject});return root;
    }
    static RectTransform ScrollArea(Transform root,string name,float contentHeight)
    {
        var viewport=PhoneRect(name,root,new Vector2(720,1120),new Vector2(0,-25));var bg=viewport.gameObject.AddComponent<Image>();bg.color=Color.clear;viewport.gameObject.AddComponent<RectMask2D>();
        var content=PhoneRect("Content",viewport,new Vector2(720,contentHeight),Vector2.zero);content.anchorMin=content.anchorMax=new Vector2(.5f,1);content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=45;scroll.inertia=true;return content;
    }
    static InputField Entry(string name,Transform parent,Vector2 size,Vector2 at,string hint,bool multiline=false)
    {
        var bg=Shape(name,parent,size,at,phoneTheme.surface);bg.raycastTarget=true;var field=bg.gameObject.AddComponent<InputField>();field.targetGraphic=bg;
        field.lineType=multiline?InputField.LineType.MultiLineNewline:InputField.LineType.SingleLine;field.characterLimit=multiline?350:110;
        var text=Copy("Editable Text",bg.transform,"",size-new Vector2(40,22),Vector2.zero,32,false,null,multiline?TextAnchor.UpperLeft:TextAnchor.MiddleLeft);text.supportRichText=false;
        var placeholder=Copy("Placeholder",bg.transform,hint,size-new Vector2(40,22),Vector2.zero,32,false,phoneTheme.muted,multiline?TextAnchor.UpperLeft:TextAnchor.MiddleLeft);field.textComponent=text;field.placeholder=placeholder;return field;
    }

    static void RaisePhoneSystemLayers(Transform screen)
    {
        foreach (string name in new[] { "Flashlight Glance Screen", "System Chrome", "System Dialog" })
            screen.Find(name)?.SetAsLastSibling();
    }

    static void StylePhoneStatus(PhoneApplications apps, Transform chrome, Transform glance)
    {
        const float statusY = 729;
        var white = new Color(.91f, .94f, .95f);
        apps.timeLabel.rectTransform.sizeDelta = new Vector2(128, 60);
        apps.timeLabel.rectTransform.anchoredPosition = new Vector2(-298, statusY);
        apps.timeLabel.fontSize = 35;
        apps.timeLabel.fontStyle = FontStyle.Normal;
        apps.timeLabel.color = white;

        var signal = (RectTransform)chrome.Find("Signal");
        signal.sizeDelta = new Vector2(40, 38);
        signal.anchoredPosition = new Vector2(25, statusY);
        signal.GetComponent<PhoneIcon>().color = white;
        var carrier = chrome.Find("Mobile Network")?.GetComponent<Text>();
        if (carrier == null)
            carrier = Copy("Mobile Network", chrome, "docomo 4G", new Vector2(172, 60),
                new Vector2(139, statusY), 35, false, white);
        carrier.font = apps.timeLabel.font;
        var wifi = chrome.Find("Wi-Fi");
        if (wifi != null) UnityEngine.Object.DestroyImmediate(wifi.gameObject);

        var percent = apps.batteryLabel;
        percent.rectTransform.sizeDelta = new Vector2(86, 60);
        percent.rectTransform.anchoredPosition = new Vector2(257, statusY);
        percent.alignment = TextAnchor.MiddleRight;
        percent.fontSize = 35;
        percent.fontStyle = FontStyle.Normal;
        percent.color = white;
        var battery = chrome.Find("Battery Icon").GetComponent<PhoneIcon>();
        battery.rectTransform.sizeDelta = new Vector2(60, 60);
        battery.rectTransform.anchoredPosition = new Vector2(334, statusY);
        battery.symbol = PhoneIcon.Symbol.StatusBattery;
        battery.color = white;
        battery.SetAllDirty();

        // The glance screen is presented on the same physical screen and shares its status bar.
        foreach (Transform child in glance.Cast<Transform>().ToArray())
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        PhoneImage("Glance Background", glance, new Vector2(800, 1600), Vector2.zero, new Color(.026f, .035f, .042f));
        Shape("Flashlight Active", glance, new Vector2(166, 166), new Vector2(0, 414),
            new Color(.15f, .24f, .25f), PhoneIcon.Symbol.RoundedRect, .5f);
        Shape("Flashlight", glance, new Vector2(100, 100), new Vector2(0, 414), white, PhoneIcon.Symbol.Flashlight);
        var caption = Copy("Flashlight State", glance, "Flashlight on", new Vector2(510, 62),
            new Vector2(0, 283), 46, false, white, TextAnchor.MiddleCenter);
        caption.font = apps.timeLabel.font;
    }

    public static void RefreshPhoneStatusUi()
    {
        phoneTheme = AssetDatabase.LoadAssetAtPath<PhoneUiTheme>("Assets/Phone/Modern UI Theme.asset");
        var root = PrefabUtility.LoadPrefabContents(PhonePath);
        try
        {
            var apps = root.GetComponent<PhoneApplications>();
            var screen = root.GetComponent<PhonePresentation>().screen.transform;
            StylePhoneStatus(apps, screen.Find("System Chrome"), apps.glance.transform);
            RaisePhoneSystemLayers(screen);
            if (PrefabUtility.SaveAsPrefabAsset(root, PhonePath) == null)
                throw new InvalidOperationException("Could not save the phone UI prefab.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static string RedesignPhoneUi()
    {
        const string themePath="Assets/Phone/Modern UI Theme.asset",contentPath="Assets/Phone/Prototype Content.asset";
        phoneTheme=AssetDatabase.LoadAssetAtPath<PhoneUiTheme>(themePath);if(phoneTheme==null){phoneTheme=ScriptableObject.CreateInstance<PhoneUiTheme>();phoneTheme.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");AssetDatabase.CreateAsset(phoneTheme,themePath);}
        var content=AssetDatabase.LoadAssetAtPath<PhoneContent>(contentPath);if(content==null)
        {
            content=ScriptableObject.CreateInstance<PhoneContent>();content.directory=AssetDatabase.LoadAssetAtPath<BuildingDirectory>(BuildingBase+"Apartments.asset");
            content.contacts=new[]{
                new PhoneContent.Contact{name="Building Office",preview="The shift log is on the desk.",time="22:41",unread=true,incoming="The shift log is on the desk. Please leave your notes there.",outgoing="Thanks. I'll check it before the next round."},
                new PhoneContent.Contact{name="Maintenance",preview="Received. Thank you.",time="21:18",incoming="Spare parts are stored in the maintenance room.",outgoing="Received. Thank you."},
                new PhoneContent.Contact{name="Resident · 503",preview="Thank you for your help.",time="Yesterday",incoming="Thank you for your help earlier.",outgoing="You're welcome. Have a good evening."}};
            content.tasks=new[]{"Review the shift log","Check shared corridor lights","Inspect the entrance gate","Record equipment condition"};
            content.maintenance=new[]{"Common-area lighting|Routine inspection|Open","Water pump service|Scheduled check|Pending","Entrance intercom|Sound quality check|Reviewed"};
            content.regulations=FinalizedNightOneRegulations();
            AssetDatabase.CreateAsset(content,contentPath);
        }
        var root=PrefabUtility.LoadPrefabContents(PhonePath);
        try
        {
            var apps=root.GetComponent<PhoneApplications>();var show=root.GetComponent<PhonePresentation>();var canvas=show.screen.GetComponent<Canvas>();var screen=(RectTransform)canvas.transform;
            foreach(Transform t in screen.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(t.gameObject);
            if(screen.GetComponent<RectMask2D>()==null)screen.gameObject.AddComponent<RectMask2D>();
            apps.content=content;apps.homeButton=apps.backButton=null;
            var pages=new List<PhoneApplications.ScreenPage>();
            var home=PhoneRect("Home Screen",screen,new Vector2(800,1600),Vector2.zero);pages.Add(new PhoneApplications.ScreenPage{page=PhoneApplications.Page.Home,root=home.gameObject});apps.home=home.gameObject;
            var wallpaper=PhoneRect("Atmospheric Wallpaper",home,new Vector2(800,1600),Vector2.zero).gameObject.AddComponent<PhoneWallpaper>();wallpaper.raycastTarget=false;
            apps.largeTime=Copy("Clock",home,"23:14",new Vector2(700,202),new Vector2(0,440),156,false,null,TextAnchor.MiddleCenter);
            apps.dateLabel=Copy("Date",home,PhoneApplications.FormatDate(NightDefinition.CampaignStart),new Vector2(700,76),new Vector2(0,308),49,false,new Color(.75f,.78f,.77f),TextAnchor.MiddleCenter);
            var waIcon=Nav("WhatsApp",home,new Vector2(140,140),new Vector2(-260,15),PhoneNavigationButton.Action.Navigate,PhoneApplications.Page.WhatsApp,new Color(.06f,.62f,.36f));Shape("Chat Symbol",waIcon.transform,new Vector2(108,108),Vector2.zero,Color.white,PhoneIcon.Symbol.Chat);apps.whatsAppButton=waIcon.GetComponent<Button>();
            Copy("App Name",home,"WhatsApp",new Vector2(180,80),new Vector2(-260,-105),29,false,null,TextAnchor.MiddleCenter);
            var amIcon=Nav("Apartment Management",home,new Vector2(140,140),new Vector2(-65,15),PhoneNavigationButton.Action.Navigate,PhoneApplications.Page.Management,new Color(.22f,.36f,.49f));Shape("Building Symbol",amIcon.transform,new Vector2(100,100),Vector2.zero,Color.white,PhoneIcon.Symbol.Building);apps.managementButton=amIcon.GetComponent<Button>();
            Copy("App Name",home,"Apartment\nManagement",new Vector2(190,95),new Vector2(-65,-111),28,false,null,TextAnchor.MiddleCenter);
            Shape("Page Dot",home,new Vector2(8,8),new Vector2(0,-430),new Color(.75f,.81f,.85f),PhoneIcon.Symbol.RoundedRect,.5f);
            Shape("Translucent Dock",home,new Vector2(680,185),new Vector2(0,-575),new Color(.20f,.28f,.32f,.52f),PhoneIcon.Symbol.RoundedRect,.28f);
            foreach(bool light in new[]{false,true})
            {
                var icon=Nav(light?"Flashlight Shortcut":"Phone Shortcut",home,new Vector2(122,122),new Vector2(light?155:-155,-575),light?PhoneNavigationButton.Action.Flashlight:PhoneNavigationButton.Action.Navigate,PhoneApplications.Page.Dialer,light?new Color(.27f,.32f,.36f):new Color(.10f,.49f,.32f));Shape("Shortcut Icon",icon.transform,new Vector2(78,78),Vector2.zero,Color.white,light?PhoneIcon.Symbol.Flashlight:PhoneIcon.Symbol.Phone);
            }
            var chats=AppPage(screen,"WhatsApp · Conversations","Chats",pages,PhoneApplications.Page.WhatsApp);apps.whatsApp=chats.gameObject;
            Copy("Search Hint",chats,"Messages",new Vector2(650,75),new Vector2(0,492),31,false,phoneTheme.muted);
            for(int i=0;i<content.contacts.Length;i++)
            {
                var c=content.contacts[i];float y=335-i*185;var row=Nav("Conversation · "+c.name,chats,new Vector2(720,174),new Vector2(0,y),PhoneNavigationButton.Action.Conversation);row.index=i;
                Shape("Avatar",row.transform,new Vector2(104,104),new Vector2(-285,4),i==0?new Color(.18f,.40f,.36f):new Color(.22f,.30f,.36f),PhoneIcon.Symbol.RoundedRect,.5f);Shape("Profile",row.transform,new Vector2(75,75),new Vector2(-285,4),new Color(.70f,.80f,.82f),PhoneIcon.Symbol.Person);
                Copy("Contact",row.transform,c.name,new Vector2(390,55),new Vector2(-15,32),35,true);Copy("Preview",row.transform,c.preview,new Vector2(440,65),new Vector2(10,-35),29,false,phoneTheme.muted);
                Copy("Time",row.transform,c.time,new Vector2(155,40),new Vector2(260,42),24,false,c.unread?phoneTheme.accent:phoneTheme.muted,TextAnchor.MiddleRight);
                if(c.unread){Shape("Unread",row.transform,new Vector2(34,34),new Vector2(311,-27),phoneTheme.accent,PhoneIcon.Symbol.RoundedRect,.5f);Copy("Count",row.transform,"1",new Vector2(30,32),new Vector2(311,-27),23,true,phoneTheme.background,TextAnchor.MiddleCenter);}
                PhoneImage("Row Divider",row.transform,new Vector2(535,4),new Vector2(70,-85),new Color(.15f,.19f,.21f));
            }
            var chat=AppPage(screen,"WhatsApp · Conversation","Building Office",pages,PhoneApplications.Page.Conversation);apps.conversationTitle=chat.Find("App Title").GetComponent<Text>();apps.conversationTitle.rectTransform.sizeDelta=new Vector2(500,80);apps.conversationTitle.rectTransform.anchoredPosition=new Vector2(-5,625);apps.conversationTitle.fontSize=36;
            var call=Nav("Call Contact",chat,new Vector2(75,80),new Vector2(320,625),PhoneNavigationButton.Action.Call);Shape("Call Icon",call.transform,new Vector2(48,48),Vector2.zero,phoneTheme.accent,PhoneIcon.Symbol.Phone);
            Shape("Date Pill",chat,new Vector2(175,55),new Vector2(0,475),phoneTheme.surface);Copy("Date Separator",chat,"TODAY",new Vector2(160,50),new Vector2(0,475),24,false,phoneTheme.muted,TextAnchor.MiddleCenter);
            Shape("Incoming Bubble",chat,new Vector2(565,195),new Vector2(-65,290),phoneTheme.surface);apps.incomingText=Copy("Incoming Message",chat,content.contacts[0].incoming,new Vector2(515,140),new Vector2(-65,300),33);Copy("Incoming Time",chat,"22:41",new Vector2(490,35),new Vector2(-65,216),22,false,phoneTheme.muted,TextAnchor.MiddleRight);
            Shape("Outgoing Bubble",chat,new Vector2(550,180),new Vector2(75,55),new Color(.075f,.28f,.24f));apps.outgoingText=Copy("Outgoing Message",chat,content.contacts[0].outgoing,new Vector2(500,128),new Vector2(75,65),33);Copy("Outgoing Time",chat,"22:43  ✓✓",new Vector2(495,32),new Vector2(75,-11),22,false,phoneTheme.muted,TextAnchor.MiddleRight);
            apps.sentText=Copy("Local Draft",chat,"",new Vector2(620,200),new Vector2(20,-190),31,false,phoneTheme.accent);
            apps.messageInput=Entry("Message Input",chat,new Vector2(595,95),new Vector2(-43,-565),"Message");var send=Nav("Send Draft",chat,new Vector2(85,85),new Vector2(305,-565),PhoneNavigationButton.Action.SendMessage,PhoneApplications.Page.Home,new Color(.08f,.38f,.28f));Shape("Send Icon",send.transform,new Vector2(54,54),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.Send);
            InstallManagementUi(root,apps,screen,pages);
            var dialer=AppPage(screen,"Phone · Dialer","Phone",pages,PhoneApplications.Page.Dialer);apps.dialText=Copy("Number",dialer,"",new Vector2(690,100),new Vector2(0,435),48,false,null,TextAnchor.MiddleCenter);
            string[] digits={"1","2","3","4","5","6","7","8","9","*","0","#"};for(int i=0;i<12;i++){var key=Nav("Dial "+digits[i],dialer,new Vector2(150,140),new Vector2(-210+i%3*210,260-i/3*180),PhoneNavigationButton.Action.Dial,PhoneApplications.Page.Home,phoneTheme.surface);key.argument=digits[i];Copy("Digit",key.transform,digits[i],new Vector2(100,100),Vector2.zero,52,false,null,TextAnchor.MiddleCenter);}
            var dial=Nav("Call Number",dialer,new Vector2(140,110),new Vector2(0,-510),PhoneNavigationButton.Action.Call,PhoneApplications.Page.Home,new Color(.08f,.45f,.28f));Shape("Call",dial.transform,new Vector2(62,62),Vector2.zero,phoneTheme.text,PhoneIcon.Symbol.Phone);var erase=Nav("Delete Digit",dialer,new Vector2(140,100),new Vector2(210,-510),PhoneNavigationButton.Action.ClearDial);Shape("Backspace",erase.transform,new Vector2(48,48),Vector2.zero,phoneTheme.muted,PhoneIcon.Symbol.Backspace);
            // Shared chrome remains above app pages. Nothing is a static screenshot.
            var chrome=PhoneRect("System Chrome",screen,new Vector2(800,1600),Vector2.zero);apps.timeLabel=Copy("Status Time",chrome,"23:14",new Vector2(190,60),new Vector2(-265,729),30,true);
            Shape("Signal",chrome,new Vector2(43,37),new Vector2(165,729),phoneTheme.text,PhoneIcon.Symbol.Signal);apps.batteryLabel=Copy("Battery Percentage",chrome,"100%",new Vector2(90,50),new Vector2(288,729),26,true,null,TextAnchor.MiddleCenter);Shape("Battery Icon",chrome,new Vector2(46,37),new Vector2(355,729),phoneTheme.text,PhoneIcon.Symbol.StatusBattery);
            var homeAction=Nav("Home Indicator",chrome,new Vector2(310,100),new Vector2(0,-727),PhoneNavigationButton.Action.Navigate);Shape("Home Bar",homeAction.transform,new Vector2(235,9),Vector2.zero,new Color(.8f,.85f,.86f),PhoneIcon.Symbol.RoundedRect,.5f);apps.homeButton=homeAction.GetComponent<Button>();
            var glance=PhoneRect("Flashlight Glance Screen",screen,new Vector2(800,1600),Vector2.zero);apps.glance=glance.gameObject;
            StylePhoneStatus(apps,chrome,glance);glance.gameObject.SetActive(false);
            var modal=PhoneRect("System Dialog",screen,new Vector2(800,1600),Vector2.zero);apps.modal=modal.gameObject;var shade=PhoneImage("Scrim",modal,new Vector2(800,1600),Vector2.zero,new Color(0,0,0,.78f));shade.raycastTarget=true;Shape("Dialog Card",modal,new Vector2(680,400),Vector2.zero,phoneTheme.surface);apps.modalText=Copy("Dialog Text",modal,"",new Vector2(590,230),new Vector2(0,40),34,false,null,TextAnchor.MiddleCenter);var dismiss=Nav("Dismiss Dialog",modal,new Vector2(590,80),new Vector2(0,-135),PhoneNavigationButton.Action.Back);Copy("Dismiss Text",dismiss.transform,"OK",new Vector2(550,70),Vector2.zero,34,true,phoneTheme.accent,TextAnchor.MiddleCenter);modal.gameObject.SetActive(false);
            RaisePhoneSystemLayers(screen);
            foreach(var scroll in root.GetComponentsInChildren<ScrollRect>(true))
                foreach(RectTransform item in scroll.content){var at=item.anchoredPosition;item.anchorMin=item.anchorMax=new Vector2(.5f,1);item.anchoredPosition=at;}
            AddPhoneCameraPages(root,apps,screen,pages);
            RaisePhoneSystemLayers(screen);
            apps.pages=pages.ToArray();foreach(var entry in pages)entry.root.SetActive(entry.page==PhoneApplications.Page.Home);
            show.flashlightPosition=new Vector3(.16f,-.145f,.24f);show.screen.alpha=0;show.screen.blocksRaycasts=false;show.screen.interactable=false;
            PrefabUtility.SaveAsPrefabAsset(root,PhonePath);AssetDatabase.SaveAssets();return "Phone UI saved with four management sections, conversations, dock shortcuts and battery glance.";
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
}
