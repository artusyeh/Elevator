using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CloseRangeScares : MonoBehaviour
{
    public enum Site { Alley, Corridor, Stairs, Lift, Office, Room, Phone }
    public enum Cue { Turn, Pass, Fixture, DoorOpen, DoorClose, Lift, Window, Monitor, RemoteMonitor, Mirror, PhoneUp, PhoneDown, Camera, Photo, Gallery, Mail, Inspect, HangUp, Authored }
    public enum Shot { Face, Overhead, Corner, Elevator, Glass, Camera, Mirror, Crawl, Ito, Double, Door, Monitor, Washer, Gallery, Hand, Behind, Reflection, Dark }

    public sealed class Entry
    {
        public readonly Shot shot;
        public readonly string id, title, clip, motion;
        public readonly Site site;
        public readonly Cue[] cues;
        public readonly float duration;
        public readonly bool full;
        internal Entry(Shot shot,string title,Site site,float duration,string clip,string motion,bool full,params Cue[] cues)
        {
            this.shot=shot;id="JS"+((int)shot+1).ToString("00");this.title=title;this.site=site;
            this.duration=duration;this.clip=clip;this.motion=motion;this.full=full;this.cues=cues;
        }
    }

    const string Impact="Metal Stinger", Pressure="Entity/Window Pressure", Scream="Female Scream";
    public const string PreviewPrefix="CLOSE-SCARE.";
    public static readonly Entry[] Entries={
        new(Shot.Face,"Instant face",Site.Corridor,.19f,Impact,"SuddenHeadTurn",true,Cue.Turn,Cue.Authored),
        new(Shot.Overhead,"Inverted head",Site.Lift,.38f,Pressure,"CeilingDrop",true,Cue.Lift,Cue.Pass,Cue.PhoneDown),
        new(Shot.Corner,"Peripheral corner ambush",Site.Alley,.40f,Impact,"HunchedSprint",false,Cue.Pass,Cue.Turn),
        new(Shot.Elevator,"Elevator doorway rush",Site.Lift,.32f,"Elevator Banging","ElevatorIntrusion",false,Cue.Lift,Cue.Authored),
        new(Shot.Glass,"Office window impact",Site.Office,.28f,Pressure,"WindowBend",false,Cue.Window,Cue.Authored),
        new(Shot.Camera,"Phone camera intrusion",Site.Phone,.30f,Impact,"SlowHeadTurn",false,Cue.Camera,Cue.Photo,Cue.Authored),
        new(Shot.Mirror,"Elevator mirror lunge",Site.Lift,.35f,Pressure,"ReachingAttack",false,Cue.Mirror,Cue.Authored),
        new(Shot.Crawl,"Low spider lunge",Site.Corridor,.44f,Impact,"CrawlLunge",false,Cue.Pass,Cue.Authored),
        new(Shot.Ito,"False Ito lunge",Site.Corridor,.29f,Pressure,null,false,Cue.Authored),
        new(Shot.Double,"Duplicate Aki",Site.Corridor,.33f,Pressure,null,false,Cue.Turn,Cue.DoorOpen,Cue.Authored),
        new(Shot.Door,"Doorway face",Site.Room,.24f,Impact,"SuddenHeadTurn",false,Cue.DoorOpen,Cue.Authored),
        new(Shot.Monitor,"CCTV face",Site.Office,.25f,"CCTV Broken","ReachingAttack",false,Cue.Monitor,Cue.RemoteMonitor,Cue.Authored),
        new(Shot.Washer,"Washing-machine head",Site.Room,.29f,"Elevator Banging","HunchedWalk",false,Cue.Authored),
        new(Shot.Gallery,"Gallery replacement",Site.Phone,.21f,Pressure,"SuddenHeadTurn",false,Cue.Gallery),
        new(Shot.Hand,"Mailbox hand",Site.Office,.24f,"Heavy Door Slam","ReachingAttack",false,Cue.Mail,Cue.Inspect),
        new(Shot.Behind,"Shape behind the door",Site.Room,.24f,Impact,"SlowHeadTurn",false,Cue.DoorClose),
        new(Shot.Reflection,"False reflection",Site.Lift,.31f,Pressure,null,false,Cue.Mirror),
        new(Shot.Dark,"Darkness apparition",Site.Stairs,.19f,Scream,"ThreatenedPosture",true,Cue.Fixture,Cue.PhoneUp,
            Cue.PhoneDown,Cue.HangUp,Cue.Inspect,Cue.Turn,Cue.Authored)
    };
    // Early chapters use anonymous silhouettes even when a later reuse of the same shot exposes a face.
    static readonly int[][] Pools={
        new[]{3,12,16,18},
        new[]{3,5,6,12,13,18},
        new[]{3,4,5,6,7,11,15,18},
        new[]{2,3,4,5,6,7,11,12,16,18},
        new[]{2,3,4,6,7,8,11,12,13,14,15,18},
        new[]{1,2,3,4,5,6,7,8,9,10,11,12,14,18},
        new[]{1,2,3,4,5,6,7,8,10,11,12,14,15,16,17,18}
    };
    static readonly int[] Limits={1,2,3,4,5,7,8};
    public static Entry[] Pool(int night)=>Pools[Mathf.Clamp(night,1,7)-1].Select(i=>Entries[i-1]).ToArray();
    static readonly Cue[] MovementCues={Cue.Turn,Cue.Pass,Cue.Fixture,Cue.Mirror};

    internal sealed class History
    {
        internal readonly HashSet<Shot> seen=new();
        internal float nextAllowed;
        internal void Reset(){seen.Clear();nextAllowed=Time.time+12;}
    }

    StoryDirector story;
    History history;
    Entry[] candidates;
    CloseScareView display;
    ElevatorController lift;
    ApartmentMirror[] mirrors;
    LightCircuit[] fixtures;
    CctvMonitor[] monitors;
    Renderer officeWindow;
    PhoneControls phone;
    PhoneCameraApp cameraApp;
    RawImage remoteCctv;
    bool alley, insideLift, phoneOpen, sampled;
    Vector3 heading, position;
    float pollAt;
    int budget;
    float chance;
    Vector2 cooldown;
    Site site;
    PhoneApplications.Page page;
    readonly Dictionary<Cue,float> nextRoll=new();
    (Entry entry,Site site,bool full,bool cameraOnly,float duration,float intensity,int sound) preview;
    (Cue cue,Site site,Vector3 point) pendingInspection;
    float previewAt,previewPhoneDeadline;
    float pendingInspectionUntil;
    bool previewPhone,previewPhotoRequested;
    Texture lastGalleryImage,lastRemoteImage;

    internal static CloseRangeScares Install(StoryDirector story,Scene scene,History history)
    {
        var root=new GameObject("Close-range horror");
        SceneManager.MoveGameObjectToScene(root,scene);
        var scares=root.AddComponent<CloseRangeScares>();
        scares.story=story;
        scares.history=history;
        scares.alley=scene.name=="Alley";
        scares.candidates=Pool(story.state.night);
        var settings=story.definition;
        scares.budget=settings.closeScareBudget>=0?settings.closeScareBudget:Limits[story.state.night-1];
        scares.chance=settings.closeScareChance>=0?settings.closeScareChance:story.state.night>=5?.46f:.30f;
        float spacing=(7-story.state.night)*4;
        var custom=settings.closeScareCooldown;
        scares.cooldown=custom.x>0?new Vector2(custom.x,Mathf.Max(custom.x,custom.y)):new Vector2(29+spacing,44+spacing);
        scares.lift=FindFirstObjectByType<ElevatorController>();
        scares.mirrors=FindObjectsByType<ApartmentMirror>(FindObjectsSortMode.None);
        scares.fixtures=FindObjectsByType<LightCircuit>(FindObjectsSortMode.None);
        scares.monitors=FindObjectsByType<CctvMonitor>(FindObjectsSortMode.None);
        if(scene.name=="Apartment")
            scares.officeWindow=GameObject.Find("Reception Glass")?.GetComponent<Renderer>();
        InteractionScanner.Interacted+=scares.OnInteraction;
        return scares;
    }

    void OnDisable()
    {
        InteractionScanner.Interacted-=OnInteraction;
        display?.Clear(stopSound:true);
        if(previewPhone&&phone!=null&&phone.isActiveAndEnabled)phone.SetOpen(false);
        previewPhone=false;
    }

    void Update()
    {
        var scanner=InteractionScanner.Active;
        if(scanner==null||scanner.eyes==null)return;
        if(phone==null)phone=scanner.GetComponentInChildren<PhoneControls>(true);
        if(cameraApp==null)cameraApp=scanner.GetComponentInChildren<PhoneCameraApp>(true);
        if(remoteCctv==null&&story.state.night==7&&phone?.applications is { } apps)
            remoteCctv=apps.pages.FirstOrDefault(item=>item.page==PhoneApplications.Page.Surveillance)
                .root?.transform.Find("Captured Photo")?.GetComponent<RawImage>();
        if(!Playable()||scanner.documentOpen)display?.Clear(stopSound:true);
        if(preview.entry!=null)
        {
            if(Playable()&&Time.time>=previewAt)RunPreview(scanner);
            return;
        }
        if(IsolatedPreview)return;
        if(Time.time<pollAt)return;
        pollAt=Time.time+.16f;
        bool inLift=lift!=null&&lift.IsInside(scanner.transform);
        bool raised=phone!=null&&phone.IsOpen;
        var openPage=phone?.applications?.CurrentPage??PhoneApplications.Page.Home;
        Vector3 feet=scanner.transform.position,forward=scanner.eyes.transform.forward;
        var current=Area(feet,inLift);
        if(pendingInspectionUntil>0&&(Time.time>pendingInspectionUntil||!scanner.documentOpen))
        {
            if(Time.time<=pendingInspectionUntil)
                Try(pendingInspection.cue,pendingInspection.site,pendingInspection.point);
            pendingInspectionUntil=0;
        }
        if(sampled)
        {
            if(inLift!=insideLift)Try(Cue.Lift,Site.Lift,feet+forward*.8f+Vector3.up*1.35f);
            if(raised!=phoneOpen)Try(raised?Cue.PhoneUp:Cue.PhoneDown,current);
            if(raised&&(openPage!=page||!phoneOpen))
            {
                if(openPage==PhoneApplications.Page.Camera)Try(Cue.Camera,Site.Phone);
            }
            var gallery=raised&&openPage==PhoneApplications.Page.Gallery?cameraApp?.galleryImage?.texture:null;
            if(gallery!=null&&gallery!=lastGalleryImage)Try(Cue.Gallery,Site.Phone);
            lastGalleryImage=gallery;
            var remote=raised&&openPage==PhoneApplications.Page.Surveillance?remoteCctv?.texture:null;
            if(remote!=null&&remote!=lastRemoteImage)Try(Cue.RemoteMonitor,Site.Phone);
            lastRemoteImage=remote;
            if(history.seen.Count<budget&&Time.time>=history.nextAllowed)
            {
                bool walking=Vector3.Distance(position,feet)>.18f;
                if(Vector3.Angle(heading,forward)>37)Try(Cue.Turn,current);
                if(inLift&&TryMirror(scanner.eyes,out Vector3 glass))Try(Cue.Mirror,Site.Lift,glass);
                if(walking&&current==Site.Office&&officeWindow!=null&&
                   (story.state.night==4||story.state.night==7||EstablishedFace))
                    Try(Cue.Window,Site.Office,officeWindow.bounds.center);
                if(walking&&(site!=current||CrossedRouteCell(position,feet)))
                {
                    if(TryFixture(feet,out Vector3 tube))Try(Cue.Fixture,current,tube);
                    Try(Cue.Pass,current);
                }
            }
        }
        sampled=true;
        (insideLift,phoneOpen,page,position,heading,site)=(inLift,raised,openPage,feet,forward,current);
    }

    Site Area(Vector3 feet,bool inLift)=>alley?Site.Alley:inLift?Site.Lift:story.IsInArea("office.zone")?Site.Office:
        feet.x< -2.4f&&feet.z>9.6f?Site.Stairs:feet.y< -2.3f||feet.y>1.6f?Site.Corridor:Site.Room;

    bool CrossedRouteCell(Vector3 before,Vector3 now)
    {
        if(alley&&(now.z<5||now.z>39))return false;
        return Mathf.FloorToInt(now.z/3.1f)!=Mathf.FloorToInt(before.z/3.1f)||
            Mathf.FloorToInt(now.x/2.4f)!=Mathf.FloorToInt(before.x/2.4f)||
            Mathf.FloorToInt(now.y/1.2f)!=Mathf.FloorToInt(before.y/1.2f);
    }

    bool TryFixture(Vector3 feet,out Vector3 point)
    {
        foreach(var bank in fixtures)
        {
            if(bank==null||bank.lights==null)continue;
            foreach(var lamp in bank.lights)
            {
                if(lamp==null)continue;
                var delta=lamp.transform.position-feet;
                if(delta.y is >1.6f and <3.5f&&delta.x*delta.x+delta.z*delta.z<2.0f)
                {point=lamp.transform.position;return true;}
            }
        }
        point=default;
        return false;
    }

    bool TryMirror(Camera viewer,out Vector3 point)
    {
        foreach(var mirror in mirrors)
        {
            if(mirror==null||!mirror.isActiveAndEnabled)continue;
            var screen=mirror.mirrorSurface;
            Vector3 at=screen!=null?screen.bounds.center:mirror.transform.position;
            if(Facing(viewer,at,3.1f)){point=at;return true;}
        }
        point=default;
        return false;
    }

    bool Playable()=>story.Running&&!story.Opening&&!story.FatalSequenceActive&&!story.FinalEndingActive&&!GameShell.Paused&&
        !GameTransitions.Busy&&Time.timeScale>0&&InteractionScanner.Active?.menuOpen!=true;
    bool EstablishedFace=>story.state.night>=7||story.state.night==6&&story.Has("n6.window.seen");
    bool IsolatedPreview
    {
        get
        {
#if UNITY_EDITOR
            return story.IsDevelopmentPreview&&!story.DevelopmentContinuesStory;
#else
            return false;
#endif
        }
    }
    static bool Facing(Camera viewer,Vector3 point,float range)
    {
        Vector3 offset=point-viewer.transform.position;
        var uv=viewer.WorldToViewportPoint(point);
        return offset.sqrMagnitude<range*range&&uv.z>.16f&&uv.x is >.12f and <.88f&&uv.y is >.10f and <.90f&&
            !Physics.Raycast(viewer.transform.position,offset.normalized,Mathf.Max(0,offset.magnitude-.28f),
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    }

    static bool Fits(Entry entry,Site site,Cue cue) => entry.site==site||
        (entry.shot switch
        {
            Shot.Corner=>site is Site.Corridor or Site.Stairs,
            Shot.Dark=>site is Site.Alley or Site.Corridor or Site.Lift or Site.Office or Site.Room,
            Shot.Overhead=>site==Site.Stairs||cue==Cue.PhoneDown&&site==Site.Corridor,
            Shot.Door or Shot.Behind=>site is Site.Corridor or Site.Office,
            Shot.Hand=>cue==Cue.Mail||site is Site.Room or Site.Corridor,
            Shot.Monitor=>cue==Cue.RemoteMonitor&&site==Site.Phone,
            _=>false
        });

    internal void Observe(StoryEventKind kind,string target)
    {
        if(!isActiveAndEnabled||target==null||kind is not (StoryEventKind.CctvSwitched or StoryEventKind.DoorOpened or
            StoryEventKind.DoorClosed or StoryEventKind.SequenceCompleted)||InteractionScanner.Active is not { } player)return;
        var current=Area(player.transform.position,insideLift);
        switch(kind)
        {
            case StoryEventKind.CctvSwitched:
                var monitor=Array.Find(monitors,item=>item!=null&&item.monitorId==target&&item.Powered);
                if(monitor?.screen!=null)Try(Cue.Monitor,Site.Office,monitor.screen.bounds.center);
                break;
            case StoryEventKind.DoorOpened:
            case StoryEventKind.DoorClosed:
                if(!target.StartsWith("n2.washer",StringComparison.Ordinal))
                    Try(kind==StoryEventKind.DoorOpened?Cue.DoorOpen:Cue.DoorClose,current,
                        (player.FocusedTarget as MonoBehaviour)?.transform.position);
                break;
            case StoryEventKind.SequenceCompleted when target=="silent-call":
                Try(Cue.HangUp,Site.Office,authored:true,selected:Shot.Dark);
                break;
        }
    }

    void OnInteraction(IInteractionTarget target)
    {
        if(target is not NarrativeInteractable item||InteractionScanner.Active is not { } player)return;
        string id=item.document?.documentId??item.signal??"";
        if(id.Contains("mailbox",StringComparison.OrdinalIgnoreCase))
        {
            pendingInspection=(Cue.Mail,Site.Office,item.transform.position);
            pendingInspectionUntil=Time.time+18;
            Try(Cue.Mail,Site.Office,item.transform.position);
        }
        else if(id.Contains("maint",StringComparison.OrdinalIgnoreCase)||
            id.Contains("inspect",StringComparison.OrdinalIgnoreCase))
        {
            var current=Area(player.transform.position,insideLift);
            if(player.documentOpen)
            {
                pendingInspection=(Cue.Inspect,current,item.transform.position);
                pendingInspectionUntil=Time.time+18;
            }
            else Try(Cue.Inspect,current,item.transform.position);
        }
    }

    internal void Photo()=>Try(Cue.Photo,Site.Phone);
    internal void Authored(Shot shot,Vector3? at=null,GameObject model=null,bool impactAlreadyPlaying=false)=>
        Try(Cue.Authored,Entries[(int)shot].site,at,true,shot,model,impactAlreadyPlaying);

    void Try(Cue cue,Site at,Vector3? anchor=null,bool authored=false,Shot? selected=null,GameObject model=null,bool muted=false)
    {
        if(!Playable()||IsolatedPreview||display?.Visible==true||
           Time.time<history.nextAllowed||history.seen.Count>=budget||
           InteractionScanner.Active is not {eyes: { } viewer} player||player.documentOpen||
           story.FatalSequenceActive||story.Dialogue.CurrentId!=null||story.CurrentId is "home" or "finish"||
           (!alley&&!story.Working&&cue!=Cue.HangUp&&
            !(story.state.night==7&&(authored||story.CurrentId=="emergency"&&story.Has("n7.protection.failed")))))return;
        if(!authored&&(!story.MicroHorrorAvailable||player.cutscenePlaying||
            player.phoneOpen&&at!=Site.Phone&&cue is not (Cue.PhoneDown or Cue.PhoneUp)))return;
        if(authored&&player.phoneOpen&&at!=Site.Phone)return;
        if(nextRoll.TryGetValue(cue,out float ready)&&Time.time<ready&&!authored)return;
        var valid=candidates.Where(entry=>!history.seen.Contains(entry.shot)&&
            (selected.HasValue?entry.shot==selected.Value:entry.cues.Contains(cue)&&Fits(entry,at,cue))&&
            (entry.shot!=Shot.Face||EstablishedFace)&&
            (!anchor.HasValue||entry.full||Facing(viewer,anchor.Value,authored?7.5f:4.5f))).ToArray();
        if(valid.Length==0)return;
        nextRoll[cue]=Time.time+(MovementCues.Contains(cue)?8:4.8f);
        if(!authored&&(chance<=0||UnityEngine.Random.value>chance))return;
        var choice=valid[UnityEngine.Random.Range(0,valid.Length)];
        RawImage screen=PhoneSurface(choice);
        if(at==Site.Phone&&screen==null)return;
        bool expand=screen!=null&&EstablishedFace&&story.state.night>=6&&UnityEngine.Random.value<.36f;
        if(Show(choice,viewer,choice.full,anchor,screen,expand,choice.duration,1,muted?0:1,model))
        {
            history.seen.Add(choice.shot);
            history.nextAllowed=Time.time+UnityEngine.Random.Range(cooldown.x,cooldown.y);
        }
    }

    RawImage PhoneSurface(Entry entry)
    {
        if(phone?.IsOpen!=true||cameraApp==null)return null;
        if(entry.shot==Shot.Camera&&phone.applications.CurrentPage==PhoneApplications.Page.Camera)return cameraApp.liveImage;
        if(entry.shot==Shot.Gallery&&phone.applications.CurrentPage==PhoneApplications.Page.Gallery&&
           cameraApp.galleryImage?.texture!=null)return cameraApp.galleryImage;
        if(entry.shot==Shot.Monitor&&phone.applications.CurrentPage==PhoneApplications.Page.Surveillance)return remoteCctv;
        return null;
    }

    bool Show(Entry entry,Camera viewer,bool full,Vector3? point,RawImage screen,bool expand,float duration,float intensity,int sound,GameObject model)
    {
        if(display==null)display=gameObject.AddComponent<CloseScareView>();
        if(entry.shot==Shot.Ito&&model==null)
            model=FindFirstObjectByType<DeskNpcEncounter>()?.ModelOf("ito")?.gameObject;
        return display.Play(entry,viewer,story.state.night,EstablishedFace||IsolatedPreview&&story.state.night==6,
            full,point,screen,expand,duration,intensity,sound,model);
    }

#if UNITY_EDITOR
    internal void Preview(string eventId,int stage)
    {
        var entry=Array.Find(Entries,item=>eventId==PreviewPrefix+item.id);
        if(entry==null)return;
        int selected=stage&15;
        var at=selected>=1&&selected<=7?(Site)(selected-1):entry.site;
        preview=(entry,at,(stage&16)!=0,(stage&32)!=0,
            UnityEditor.SessionState.GetFloat(PreviewPrefix+"duration",0),
            UnityEditor.SessionState.GetFloat(PreviewPrefix+"intensity",1),
            UnityEditor.SessionState.GetInt(PreviewPrefix+"sound",1));
        previewAt=Time.time+.65f;
        if(at==Site.Alley)
        {
            var feetInAlley=new Vector3(0,.05f,16);
            NightTwoScene.PreviewAim(feetInAlley,feetInAlley+Vector3.forward*2+Vector3.up*1.55f);
            return;
        }
        if(at==Site.Phone)return;
        Vector3 feet=at switch
        {
            Site.Office=>new Vector3(.68f,0,7.12f),
            Site.Stairs=>new Vector3(-3.12f,2.92f,10.24f),
            Site.Corridor=>new Vector3(.21f,5.82f,6.3f),
            Site.Lift=>new Vector3(.38f,0,8.5f),
            _=>new Vector3(.22f,2.91f,5.7f)
        };
        NightTwoScene.PreviewAim(feet,feet+new Vector3(0,1.48f,1.65f));
    }
#endif

    void RunPreview(InteractionScanner scanner)
    {
        var data=preview;
        RawImage screen=null;
        if(!data.full&&phone!=null&&cameraApp!=null&&
            (data.cameraOnly||data.site==Site.Phone&&data.entry.shot is (Shot.Camera or Shot.Gallery)))
        {
            if(!previewPhone)
            {
                previewPhone=true;
                phone.SetOpen(true);
                phone.applications.Open(PhoneApplications.Page.Camera);
                previewAt=Time.time+.45f;
                previewPhoneDeadline=Time.time+1.8f;
                return;
            }
            if(data.entry.shot==Shot.Gallery)
            {
                if(phone.applications.CurrentPage!=PhoneApplications.Page.Gallery)
                {
                    if(story.PhonePhotos.Count==0&&cameraApp.IsLive&&!previewPhotoRequested)
                    {
                        previewPhotoRequested=true;
                        cameraApp.RequestCapture();
                        previewAt=Time.time+.18f;
                        return;
                    }
                    if(story.PhonePhotos.Count==0&&Time.time<previewPhoneDeadline)return;
                    if(story.PhonePhotos.Count>0)phone.applications.Open(PhoneApplications.Page.Gallery);
                }
                if(phone.applications.CurrentPage==PhoneApplications.Page.Gallery)screen=cameraApp.galleryImage;
            }
            else screen=cameraApp.liveImage;
        }
        preview=default;
        if(previewPhone)StartCoroutine(ClosePreviewPhone(data.duration>0?data.duration:data.entry.duration));
        Show(data.entry,scanner.eyes,data.full,null,screen,false,data.duration>0?data.duration:data.entry.duration,
            data.intensity,data.sound,null);
    }

    System.Collections.IEnumerator ClosePreviewPhone(float duration)
    {
        yield return new WaitForSeconds(duration+.3f);
        if(phone!=null)phone.SetOpen(false);
        previewPhone=false;
    }
}
