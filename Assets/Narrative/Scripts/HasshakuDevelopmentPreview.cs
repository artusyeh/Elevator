#if UNITY_EDITOR
using System.Linq;
using UnityEngine;

public sealed class HasshakuDevelopmentPreview : MonoBehaviour
{
    public const string EventId="MONSTER-MOTION";
    public const string PursuitEventId="MONSTER-PURSUIT";
    public static string[] Clips=>new[]{"Idle","SlowWalk","BendDown","StraightenUp","HeadTilt"}
        .Concat(HasshakuMotion.AuthoredNames).Distinct().ToArray();
    public static string[] Routes=>HasshakuSurfaceRoute.Lanes.Select(lane=>lane.Label)
        .Append("1F elevator").ToArray();
    public static string Status {get;private set;}
    static string clipName="FrenziedSprint",state="Clip";
    static int routeIndex;
    static float playback=1,moveSpeed=1,angle;
    static bool loop=true,capture;
    HallwayEntity figure;
    HasshakuSurfaceRoute traversal;
    EntityPatrol pursuit;
    internal EntityPatrol Pursuit=>pursuit;
    StoryDirector pursuitStory;
    string pursuitCheckpoint;
    bool pursuitStarted;
    Vector3 pursuitPlayerStart;
    Vector3 start,end,direction;
    float elapsed;
    bool returning,reverseSurface;

    public static bool Launch(string clip,int route,string animationState,float animationSpeed,float worldSpeed,
        float cameraAngle,bool repeat,bool playCapture)
    {
        var story=StoryDirector.EnsureRuntime();
        if(story==null||GameTransitions.Busy)return false;
        if(story.FatalSequenceActive&&story.DeathSequencePlaying)
        {
            story.SkipDeathSequence();
            return false;
        }
        clipName=clip;
        routeIndex=Mathf.Clamp(route,0,Routes.Length-1);
        state=animationState;
        playback=Mathf.Clamp(animationSpeed,.15f,2);
        moveSpeed=Mathf.Clamp(worldSpeed,.25f,4.6f);
        angle=cameraAngle;
        loop=repeat;
        capture=playCapture;
        Status="Loading the Apartment";
        return story.StartDevelopmentPreview(6,EventId,0,0,"work");
    }

    public static bool LaunchPursuit(bool descending=false)
    {
        var story=StoryDirector.EnsureRuntime();
        if(story==null||GameTransitions.Busy||story.FatalSequenceActive)return false;
        Status="Loading the 4F corridor";
        return story.StartDevelopmentPreview(6,PursuitEventId,descending?1:0,0,"work");
    }

    internal static void Bind(StoryDirector story,int stage)
    {
        var root=new GameObject("Monster animation preview");
        var runner=root.AddComponent<HasshakuDevelopmentPreview>();
        if(story.DevelopmentEvent==PursuitEventId&&stage is 2 or 3 or 4)runner.PlaceIntrusion(story,stage);
        else if(story.DevelopmentEvent==PursuitEventId)runner.PlacePursuit(story,stage==1);
        else runner.Place(story);
    }

    public static bool LaunchIntrusion(int stage)
    {
        var story=StoryDirector.EnsureRuntime();
        return story!=null&&!GameTransitions.Busy&&!story.FatalSequenceActive&&
            story.StartDevelopmentPreview(7,PursuitEventId,stage,0,"work");
    }

    void PlaceIntrusion(StoryDirector story,int stage)
    {
        var lift=FindFirstObjectByType<ElevatorController>();
        if(lift==null)return;
        lift.RestoreAtFloor(4);
        var cabin=lift.cabin;
        start=cabin.TransformPoint(new Vector3(0,.04f,stage==4?.24f:-3.65f));
        end=cabin.TransformPoint(new Vector3(.06f,.05f,1.16f));
        NightTwoScene.PreviewAim(end,cabin.TransformPoint(new Vector3(0,1.29f,-1)));
        figure=HallwayEntity.Spawn(transform,start,cabin.forward,true);
        if(figure==null)return;
        pursuit=new EntityPatrol(figure,new[]{start,end},7,lift,allowSurface:stage==3);
        pursuit.PreviewState(EntityPatrol.Mode.Chasing,end);
        if(stage==3)pursuit.PreviewCeilingApproach(end);
        pursuitStory=story;
        pursuitStarted=true;
        pursuitCheckpoint=story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),"Before elevator entry");
        Status="Night 7 · cabin pursuit";
    }

    void PlacePursuit(StoryDirector story,bool descending)
    {
        foreach(var door in FindObjectsByType<StairAccessDoor>(FindObjectsSortMode.None))
        {
            int floor=Mathf.RoundToInt(door.transform.position.y/2.9f)+1;
            if(door.name!="Stairwell Door"||door.basementAccess!=null||floor<3)continue;
            door.SetLocked(false);
            door.open=true;
            door.Tick(2);
        }
        Physics.SyncTransforms();
        float level=descending?11.645f:8.745f;
        start=new Vector3(0,level,5.80f);
        end=new Vector3(0,level,8.55f);
        NightTwoScene.PreviewAim(end,start+Vector3.up*1.04f);
        pursuitPlayerStart=InteractionScanner.Active.transform.position;
        figure=HallwayEntity.Spawn(transform,start,Vector3.forward);
        if(figure==null){Status="Character rig unavailable";return;}
        int night=story.state.night;
        pursuit=new EntityPatrol(figure,new[]{start,new Vector3(0,level,8.5f)},night,allowSurface:night==7)
        {FinalHunt=night==7};
        pursuit.PreviewState(EntityPatrol.Mode.Chasing,end);
        pursuitStory=story;
        pursuitCheckpoint=story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),"Before the multi-floor pursuit preview");
        Status=level>10?"5F corridor · descending route":"4F corridor · ascending route";
    }

    void UpdatePursuit(float dt)
    {
        var player=InteractionScanner.Active;
        if(player==null)return;
        if(!pursuitStarted)
        {
            if((player.transform.position-pursuitPlayerStart).sqrMagnitude<.025f)
            {figure.PlayPose("ThreatenedPosture",dt);return;}
            pursuitStarted=true;
        }
        pursuit.Tick(player,pursuitStory.IsInArea("office.zone"),dt);
        Status=$"{pursuit.State} · {pursuit.ActiveTraversal??figure.CurrentMotion}";
        if(!pursuit.Captured)return;
        var attack=pursuit.CaptureMotion;
        var point=pursuit.PresencePosition;
        if(pursuit.CabinCapture)figure.transform.SetParent(null,true);
        else Destroy(figure.gameObject);
        figure=null;
        pursuitStory.LethalViolation(pursuit.CabinCapture?"E01":"H01",pursuitCheckpoint,attack,point);
    }

    void Place(StoryDirector story)
    {
        var lift=FindFirstObjectByType<ElevatorController>();
        bool cabin=routeIndex>=HasshakuSurfaceRoute.Lanes.Length&&lift!=null;
        var lane=HasshakuSurfaceRoute.Lanes[Mathf.Min(routeIndex,HasshakuSurfaceRoute.Lanes.Length-1)];
        start=lane.A;
        end=lane.B;
        if(clipName=="StaircaseTraversal"&&lane.Label=="Stairwell landing")
        {
            start=new Vector3(-4.68f,8.74f,9.54f);
            end=new Vector3(-4.68f,10.15f,13.10f);
        }
        if(cabin)
        {
            lift.RestoreAtFloor(1);
            start=lift.cabin.TransformPoint(new Vector3(0,.035f,-1.24f));
            end=lift.cabin.TransformPoint(new Vector3(0,.035f,.86f));
            if(clipName is "ConfinedElevator" or "OverheadGrab" or "ElevatorIntrusion")start=end;
        }
        direction=Vector3.ProjectOnPlane(end-start,Vector3.up).normalized;
        if(direction.sqrMagnitude<.04f)direction=cabin?-lift.cabin.forward:Vector3.forward;
        bool ceiling=clipName is "CeilingCrawl" or "WallToCeiling" or "CeilingToGround" or "CeilingDrop" or "GroundToWall";
        if(!cabin&&(ceiling||clipName=="WallStraddle"))
        {
            var form=ceiling?HasshakuSurfaceRoute.Form.Ceiling:HasshakuSurfaceRoute.Form.WallStraddle;
            if(!HasshakuSurfaceRoute.TryBuild(lane,form,moveSpeed,out traversal,preview:true))
            {
                Status="This route has insufficient surface clearance for "+clipName;
                return;
            }
        }
        bool wallRoute=clipName=="WallStraddle"&&!cabin;
        Vector3 subject=Vector3.Lerp(start,end,.42f);
        var cameraDirection=Quaternion.AngleAxis(wallRoute?Mathf.Clamp(angle,-18,18):angle,Vector3.up)*direction;
        float viewingDistance=cabin?1.58f:wallRoute?1.85f:3.2f;
        var view=subject+cameraDirection*viewingDistance;
        if(!cabin)
        {
            var eyeLine=subject+Vector3.up*1.56f;
            if(Physics.SphereCast(eyeLine,.14f,cameraDirection,out var wall,viewingDistance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(wallRoute&&wall.distance<.9f&&
                   !Physics.SphereCast(eyeLine,.14f,-direction,out _,viewingDistance,
                       Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    view=subject-direction*viewingDistance;
                else view=subject+cameraDirection*Mathf.Max(.20f,wall.distance-.16f);
            }
        }
        if(Physics.Raycast(view+Vector3.up*.39f,Vector3.down,out var floor,.86f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            view.y=floor.point.y+.045f;
        NightTwoScene.PreviewAim(view,subject+Vector3.up*(ceiling?2.08f:wallRoute?1.68f:1.16f));
        if(capture)
        {
            string motion=clipName is "ReachingAttack" or "CaptureAttack" or "CrawlLunge" or "CeilingDrop" or
                "OverheadGrab" or "ElevatorIntrusion" or "WallInterception"?clipName:"CaptureAttack";
            story.LethalViolation(cabin?"E01":"H01",attackMotion:motion);
            Status=motion+" capture";
            return;
        }
        figure=HallwayEntity.Spawn(transform,start,direction,revealFace:true,openFace:clipName=="WindowBend");
        if(figure!=null)
        {
            var fill=new GameObject("Animation review lighting").AddComponent<Light>();
            fill.transform.SetParent(transform,false);
            fill.transform.position=view+Vector3.up*1.65f;
            fill.color=new Color(.79f,.87f,.82f);
            fill.range=5.2f;
            fill.intensity=1.26f;
        }
        Status=figure!=null?clipName:"Character rig unavailable";
    }

    void Update()
    {
        if(figure==null||GameTransitions.Busy||GameShell.Paused)return;
        float dt=Time.deltaTime;
        if(pursuit!=null){UpdatePursuit(dt);return;}
        elapsed+=dt;
        if(traversal!=null)
        {
            if(!traversal.Tick(figure,dt*playback))
            {
                var form=traversal.Kind;
                reverseSurface=!reverseSurface;
                if(loop&&HasshakuSurfaceRoute.TryBuild(HasshakuSurfaceRoute.Lanes[routeIndex],form,moveSpeed,
                    out traversal,reverseSurface,preview:true))return;
                traversal=null;
                Status="Grounded at the end of the route";
                enabled=false;
            }
            else Status=traversal.Stage;
            return;
        }
        var mode=clipName switch
        {
            "SlowWalk"=>HasshakuMove.Upright,
            "HunchedWalk"=>HasshakuMove.Hunched,
            _=>System.Enum.TryParse<HasshakuMove>(clipName,out var parsed)?parsed:HasshakuMove.Automatic
        };
        if(state=="Searching")
        {
            figure.PlayPose("SlowHeadTurn",dt*playback,loop);
            return;
        }
        if(clipName=="OverheadGrab"&&routeIndex==Routes.Length-1)
        {
            figure.SurfacePose(clipName,start+Vector3.up*2.13f,Vector3.down,direction,0,dt*playback,
                progress:loop?Mathf.Repeat(elapsed*playback*.68f,1):Mathf.Clamp01(elapsed*playback*.68f));
            return;
        }
        if(mode is HasshakuMove.Automatic or HasshakuMove.ConfinedElevator)
        {
            figure.PlayPose(state=="Threatened"?"ThreatenedPosture":clipName,dt*playback,loop);
            return;
        }
        if(state=="Anticipation"&&elapsed<.83f)
        {
            figure.PlayPose("ChaseAnticipation",dt*playback);
            return;
        }
        var target=returning?start:end;
        if(Vector3.Distance(figure.Floor,target)<.13f)
        {
            if(loop)returning=!returning;
            else{enabled=false;return;}
        }
        figure.Step(returning?start:end,moveSpeed,dt,bend:mode==HasshakuMove.Upright?0:1,
            onStairs:mode==HasshakuMove.StaircaseTraversal,move:mode,playbackSpeed:playback);
    }
}
#endif
