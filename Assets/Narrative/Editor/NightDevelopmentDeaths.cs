using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class NightDevelopmentWindow
{
    static readonly string[] DeathPlaces={"Alley","Elevator","Stairwell","Corridor","Security Office","Room"};
    static readonly string[] DeathViews={"Authored camera","First person","Third-person cinematic","Fixed","Surveillance","Distant"};
    static readonly string[] DeathTypes={"All types","Collapse or fall","Physical force","Apparition or possession","Environmental trap","Surveillance"};
    static readonly string[] DeathAvailability={"All sequences","Story encounters","Random pool","Preview only"};
    int deathIndex,deathView,deathLocation,deathType,deathAvailability,randomLocation=3;
    int capturePose;
    static readonly string[] CaptureClips={"CaptureAttack","CrawlLunge","CeilingDrop","WallInterception"};
    bool waitingForDeathPreview;
    double deathPreviewExpires;
    string queuedDeath,deathStatus;
    DeathLocation queuedLocation;
    DeathCamera? queuedView;
    InteractionScanner previousPreviewPlayer;

    void DrawDeathTools(StoryDirector director)
    {
        EditorGUILayout.LabelField("Death Sequences",EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        deathLocation=EditorGUILayout.Popup("Location filter",deathLocation,new[]{"All locations"}.Concat(DeathPlaces).ToArray());
        deathType=EditorGUILayout.Popup("Death type",deathType,DeathTypes);
        deathAvailability=EditorGUILayout.Popup("Availability",deathAvailability,DeathAvailability);
        if(EditorGUI.EndChangeCheck())deathIndex=0;
        var location=deathLocation==0?(DeathLocation)0:(DeathLocation)(1<<(deathLocation-1));
        var variants=DeathVariants.All.Where(item=>(location==0||(item.locations&location)!=0)&&
            (deathType==0||SequenceType(item.id)==deathType)&&(deathAvailability switch
            {
                1=>!string.IsNullOrEmpty(item.encounter),
                2=>item.InProductionPool,
                3=>item.reserved||item.needsReview,
                _=>true
            })).ToArray();
        DeathVariant chosen=null;
        if(variants.Length>0)
        {
            deathIndex=EditorGUILayout.Popup("Sequence",Mathf.Clamp(deathIndex,0,variants.Length-1),
                variants.Select(item=>item.id+" · "+item.title).ToArray());
            chosen=variants[deathIndex];
        }
        else EditorGUILayout.HelpBox("No death sequences match these filters.",MessageType.Info);
        if(chosen!=null)
        {
            EditorGUILayout.LabelField("Location",chosen.locations.ToString());
            string availability=chosen.needsReview?"Unfinished · preview only":chosen.reserved?"Preview only":chosen.id=="G06"?"Random pool · Room 000 prototype":
                string.IsNullOrEmpty(chosen.encounter)?"Random pool":chosen.pool?"Story encounter · random pool":"Story encounter";
            EditorGUILayout.LabelField("Availability",availability);
            if(!string.IsNullOrEmpty(chosen.encounter))EditorGUILayout.LabelField("Encounter",chosen.encounter);
            EditorGUILayout.LabelField("Duration",chosen.seconds.ToString("0.0")+" seconds");
        }
        deathView=EditorGUILayout.Popup("Camera",deathView,DeathViews);
        if(chosen?.id=="H01")
            capturePose=EditorGUILayout.Popup("Attack",capturePose,new[]{"Upright","Ground crawl","Ceiling","Wall"});
        if(chosen?.id=="E01")EditorGUILayout.LabelField("Wall slide · rear handrail");
        if(!Application.isPlaying)
        {
            if(GUILayout.Button("Enter Play Mode"))EditorApplication.isPlaying=true;
            return;
        }
        if(director==null)
        {
            if(GUILayout.Button("Load story runtime"))StoryDirector.EnsureRuntime();
            return;
        }

        using(new EditorGUI.DisabledScope(waitingForDeathPreview||GameTransitions.Busy))
        {
            if(chosen!=null)
            {
                if(GUILayout.Button("Preview / replay from start"))QueueDeathPreview(director,chosen,location);
                bool authored=!string.IsNullOrEmpty(chosen.eventPreview)||chosen.id=="G06";
                using(new EditorGUI.DisabledScope(!authored))
                    if(GUILayout.Button("Set up actual rule violation"))PreviewDeathRule(director,chosen);
            }
            randomLocation=EditorGUILayout.Popup("Random death location",randomLocation,DeathPlaces);
            if(GUILayout.Button("Preview random death"))QueueDeathPreview(director,null,0);
            if(GUILayout.Button("Reset preview"))
            {
                var place=chosen!=null?PreviewLocation(chosen,location):(DeathLocation)(1<<randomLocation);
                bool reset=director.StartDevelopmentPreview(PreviewNight(place,chosen),PreviewEvent(place),0,0,
                    place==DeathLocation.Alley?"arrival":"work");
                if(reset)deathStatus="Preview reset.";
            }
        }
        using(new EditorGUI.DisabledScope(!director.IsDevelopmentPreview||!director.DeathSequencePlaying))
            if(GUILayout.Button("Skip cinematic"))director.SkipDeathSequence();
        using(new EditorGUI.DisabledScope(!director.IsDevelopmentPreview||!director.FatalSequenceActive||director.DeathSequencePlaying||GameTransitions.Busy))
            if(GUILayout.Button("Retry from encounter checkpoint"))director.RetryDeathSequence();
        if(!string.IsNullOrEmpty(director.CurrentDeathSequence))
            EditorGUILayout.LabelField("Active sequence",director.CurrentDeathSequence);
        if(!string.IsNullOrEmpty(deathStatus))EditorGUILayout.LabelField(deathStatus,EditorStyles.wordWrappedLabel);
    }

    static int SequenceType(string id)=>id switch
    {
        "G01" or "S01" or "S03"=>1,
        "G02" or "G03" or "G07" or "A02" or "O02"=>2,
        "A01" or "E03" or "C01" or "C02" or "G04" or "H01"=>3,
        "O01" or "O04"=>5,
        _=>4
    };

    static DeathLocation PreviewLocation(DeathVariant variant,DeathLocation filter)
    {
        if(filter!=0)return filter;
        var places=variant.locations;
        if((places&(DeathLocation.Corridor|DeathLocation.Room))==(DeathLocation.Corridor|DeathLocation.Room))return DeathLocation.Corridor;
        for(int i=0;i<DeathPlaces.Length;i++)
            if((places&(DeathLocation)(1<<i))!=0)return (DeathLocation)(1<<i);
        return DeathLocation.Corridor;
    }

    static int PreviewNight(DeathLocation place,DeathVariant chosen=null)=>chosen?.night>0?chosen.night:
        place is DeathLocation.Stairs or DeathLocation.Room?4:3;
    static string PreviewEvent(DeathLocation place)=>place switch
    {
        DeathLocation.Alley=>"N3-02",DeathLocation.Stairs=>"N4-09",DeathLocation.Room=>"N4-402",
        _=>null
    };

    int queuedNight;
    void QueueDeathPreview(StoryDirector director,DeathVariant chosen,DeathLocation location)
    {
        queuedDeath=chosen?.id;
        queuedLocation=chosen!=null?PreviewLocation(chosen,location):(DeathLocation)(1<<randomLocation);
        queuedView=deathView==0?null:(DeathCamera?)(deathView-1);
        previousPreviewPlayer=InteractionScanner.Active;
        queuedNight=PreviewNight(queuedLocation,chosen);
        if(!director.StartDevelopmentPreview(queuedNight,PreviewEvent(queuedLocation),0,0,
            queuedLocation==DeathLocation.Alley?"arrival":"work"))
        {
            deathStatus="The preview scene could not start.";
            return;
        }
        waitingForDeathPreview=true;
        deathPreviewExpires=EditorApplication.timeSinceStartup+45;
        deathStatus="Loading the preview location.";
        EditorApplication.update-=PollDeathPreview;
        EditorApplication.update+=PollDeathPreview;
    }

    void PollDeathPreview()
    {
        var director=StoryDirector.Active;
        var player=InteractionScanner.Active;
        if(!Application.isPlaying||EditorApplication.timeSinceStartup>deathPreviewExpires)
        {
            EndDeathSetup("The preview location did not become available.");
            return;
        }
        string scene=queuedLocation==DeathLocation.Alley?"Alley":"Apartment";
        if(director==null||player==null||player==previousPreviewPlayer||GameTransitions.Busy||director.Opening||
            director.state?.night!=queuedNight||SceneManager.GetActiveScene().name!=scene)return;
        Vector3 position=queuedLocation switch
        {
            DeathLocation.Alley=>new Vector3(5.18f,.04f,58.05f),
            DeathLocation.Stairs=>new Vector3(-2.85f,-.73f,11.54f),
            DeathLocation.Office=>new Vector3(-4.08f,.05f,3.26f),
            DeathLocation.Room=>new Vector3(-2.45f,8.75f,5.7f),
            _=>new Vector3(.02f,queuedDeath=="C02"?11.64f:queuedDeath=="C03"?5.84f:8.74f,7f)
        };
        if(queuedLocation==DeathLocation.Lift)
        {
            var lift=director.Binding("lift")?.elevator;
            if(lift==null){EndDeathSetup("The elevator cabin is unavailable.");return;}
            position=lift.cabin.TransformPoint(new Vector3(.04f,.055f,queuedDeath=="E01"?.48f:.77f));
        }
        else if(queuedLocation==DeathLocation.Room)
        {
            var room=Object.FindObjectsByType<RoomAccessLock>(FindObjectsSortMode.None)
                .FirstOrDefault(item=>item.roomNumber=="402");
            if(room!=null)
            {
                position=room.transform.position+Vector3.right*(Mathf.Sign(room.transform.position.x)*1.12f);
                position.y=8.75f;
            }
        }
        float yaw=queuedLocation==DeathLocation.Alley?90:queuedLocation==DeathLocation.Office?40:0;
        if(queuedLocation==DeathLocation.Lift)yaw=director.Binding("lift").elevator.cabin.eulerAngles.y+(queuedDeath=="E03"?0:180);
        StoryDirector.Warp(position,new Vector3(0,yaw,0),Vector3.zero);
        EndDeathSetup(director.PreviewDeathSequence(queuedDeath,queuedView,queuedDeath=="H01"?CaptureClips[capturePose]:queuedDeath=="E01"?"ElevatorIntrusion":null)?
            "Playing the production death sequence. Use Retry to check the checkpoint.":"This location does not support the selected death.");
    }

    void EndDeathSetup(string status)
    {
        waitingForDeathPreview=false;
        previousPreviewPlayer=null;
        deathStatus=status;
        EditorApplication.update-=PollDeathPreview;
        Repaint();
    }

    void PreviewDeathRule(StoryDirector director,DeathVariant chosen)
    {
        if(chosen.id=="G06")
        {
            if(director.state?.night==1&&SceneManager.GetActiveScene().name=="Apartment")
                deathStatus=HorrorPrototypeSetup.Arm(director,HorrorPrototypeSetup.Load(),"room-000")?
                    "Room 000 is armed. Step across the threshold.":"Move into a clear corridor and try again.";
            else
            {
                director.StartDevelopmentPreview(1,null,0,0,"work");
                deathStatus="Loading Night 1. Use this button again from a clear corridor to arm Room 000.";
            }
            return;
        }
        int stage=chosen.id switch {"C01"=>1,"E03"=>5,"S01"=>3,"C02"=>2,_=>0};
        string beat=chosen.id=="A01"?"arrival":"work";
        float corruption=chosen.id=="O01"?45:0;
        bool started=director.StartDevelopmentPreview(chosen.night,chosen.eventPreview,stage,corruption,beat,true);
        deathStatus=!started?"The encounter could not start.":chosen.id=="O01"?
            "Watch the abnormal office feed until the violation takes Corruption to 100.":
            "Production encounter loaded. Break the active rule to trigger the sequence.";
    }

    void OnDisable()=>EditorApplication.update-=PollDeathPreview;
}
