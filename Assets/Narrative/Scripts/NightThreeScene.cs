using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class NightThreeScene : MonoBehaviour
{
    StoryDirector story;
    NightThreeAssets media;
    InteractionScanner scan;
    ElevatorController lift;
    ElevatorPassengerService transport;
    bool alley;
    Vector3 previousPosition;
    bool walking;
    float quietUntil,beatTime;
    string beat;
    Coroutine sequence;
    HorrorScore entityScore;
    readonly List<Action> restore=new();
    internal bool RunningSequence=>sequence!=null;
    internal string EventId {get;private set;}
    internal string Stage {get;private set;}
    Vector3 Position=>scan.transform.position;
    Transform Eye=>scan.eyes.transform;
    bool Idle=>scan!=null&&!scan.menuOpen&&!scan.cutscenePlaying&&!scan.documentOpen&&!scan.phoneOpen&&
        !story.Presentation.Busy&&story.Dialogue.CurrentId==null&&!story.Dialogue.HasMandatory;
    bool Ready=>Idle&&Time.time>=quietUntil&&!RunningSequence&&!story.RuleEncounterActive;
    bool Has(string id)=>story.Has(id);

    internal static NightThreeScene Install(StoryDirector director,Scene scene)
    {
        var root=new GameObject("Night III · Scene events");
        SceneManager.MoveGameObjectToScene(root,scene);
        var runtime=root.AddComponent<NightThreeScene>();
        runtime.story=director;
        runtime.media=Resources.Load<NightThreeAssets>("Night 3/Media");
        runtime.alley=scene.name=="Alley";
        runtime.entityScore=root.AddComponent<HorrorScore>();
        if(runtime.alley)runtime.entityScore.BindAlley(FindFirstObjectByType<AlleySoundscape>());
        runtime.quietUntil=Time.time+3;
        if(runtime.alley)runtime.BindAlley();
        else runtime.BindApartment();
        return runtime;
    }

    void Update()
    {
        if(!story.Running||story.Opening||GameShell.Paused||GameTransitions.Busy||story.FatalSequenceActive)return;
        scan=InteractionScanner.Active;
        if(scan==null||scan.eyes==null)return;
        if(beat!=story.CurrentId){beat=story.CurrentId;beatTime=Time.time;}
        var move=Vector3.ProjectOnPlane(Position-previousPosition,Vector3.up);
        previousPosition=Position;
        walking=move.sqrMagnitude<.65f&&move.magnitude>Time.deltaTime*.32f;
        if(alley){if(beat=="arrival")AlleyTick();return;}
        UpdateStorage();
        UpdateResidentMotion();
        UpdatePhoneScares();
        if(story.Working)
        {
            UpdatePatrol();
            UpdateLiftEvents();
            UpdateSurveillance();
            UpdateRecords();
        }
        if(beat=="closeout")UpdateCloseout();
    }

    void BindApartment()
    {
        lift=FindFirstObjectByType<ElevatorController>();
        transport=lift?.GetComponent<ElevatorPassengerService>();
        BindResidents();
        BindStorage();
        BindPatrol();
        BindSurveillance();
        BindRecords();
        InteractionScanner.Interacted+=OnInteracted;
    }

    void OnDisable()
    {
        InteractionScanner.Interacted-=OnInteracted;
        if(transport!=null)
        {
            if(passenger!=null)transport.Cancel(passenger);
            if(yuri!=null)transport.Cancel(yuri);
        }
        foreach(var undo in restore)undo();
        CleanCamera();
        ClearMuffle();
    }

    T[] SceneObjects<T>() where T : Component=>FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None)
        .Where(item=>item.gameObject.scene==gameObject.scene).ToArray();
    bool Near(Vector3 pos,float radius)=>Vector3.Distance(Position,pos)<radius;
    bool See(Vector3 at,float distance,float angle=33)
    {
        if(Eye==null)return false;
        var v=at-Eye.position;
        if(v.magnitude>distance||Vector3.Angle(Eye.forward,v)>angle)return false;
        foreach(var hit in Physics.RaycastAll(Eye.position,v.normalized,Mathf.Max(.01f,v.magnitude-.14f),~0,QueryTriggerInteraction.Ignore))
            if(!hit.collider.transform.IsChildOf(scan.transform))return false;
        return true;
    }

    void Mark(string id)=>story.Emit(id);
    bool StartRule(string id)
    {
        if(story.RuleEncounterActive||Has("horror.complete."+id))return false;
        Mark(id+".arm");
        return story.ActiveRuleId==id;
    }

    bool StartEvent(string id,IEnumerator routine)
    {
        if(sequence!=null)return false;
        EventId=id;
        Stage="Armed";
        sequence=StartCoroutine(Run(routine));
        return true;
    }

    IEnumerator Run(IEnumerator routine)
    {
        yield return null;
        yield return routine;
        Stage="Complete";
        sequence=null;
        quietUntil=Time.time+5;
    }

    NightTwoInteraction AddTarget(string prompt,Vector3 position,Vector3 size,Func<bool> available,Action interaction)
    {
        var root=new GameObject(prompt);
        root.transform.SetParent(transform,false);root.transform.position=position;
        var hit=root.AddComponent<BoxCollider>();
        hit.size=size;hit.enabled=false;
        var target=root.AddComponent<NightTwoInteraction>();
        target.Hitbox=hit;target.Prompt=prompt;target.Available=available;target.Action=interaction;
        return target;
    }
    static void Face(Transform item,Vector3 point)
    {
        var front=Vector3.ProjectOnPlane(point-item.position,Vector3.up);
        if(front.sqrMagnitude>.001f)item.rotation=Quaternion.LookRotation(front);
    }
    static Bounds BoundsOf(GameObject model)
    {
        var renderers=model.GetComponentsInChildren<Renderer>(true);
        var bounds=new Bounds(model.transform.position,Vector3.zero);
        if(renderers.Length==0)return bounds;
        bounds=renderers[0].bounds;
        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    static Vector3 AtFloor(Vector3 position,int floor) => new Vector3(position.x,(floor-1)*2.9f+.04f,position.z);
    int Floor=>1+Mathf.RoundToInt(Position.y/2.9f);
    bool AtWork=>story.Working&&scan!=null;
    bool InOffice=>story.IsInArea("office.zone");

    AudioSource Sound(string name,Vector3 pos,AudioClip clip,float volume,float range=12,bool loop=false)
    {
        if(clip==null)return null;
        PlayerFearAudio.ReactToCue(name);
        Transform root=new GameObject(name).transform;
        root.SetParent(transform,false);root.position=pos;
        var source=root.gameObject.AddComponent<AudioSource>();
        source.playOnAwake=false;source.spatialBlend=1;source.minDistance=1.7f;source.maxDistance=range;
        source.dopplerLevel=0;source.clip=clip;source.volume=NarrativeSfx.Level(volume);source.loop=loop;
        NarrativeSfx.Route(source);
        source.Play();
        if(!loop)Destroy(root.gameObject,clip.length+.15f);
        return source;
    }

    static bool ClearNpc=>FindFirstObjectByType<DeskNpcEncounter>()?.Current==null;
    void UpdateCloseout()
    {
        if(!InOffice||!Idle)return;
        if(!Has("n3.window.done"))
        {
            if(FindFirstObjectByType<OfficeDeskDuty>()?.Waiting==null&&!RunningSequence&&
                (Ready||EventId=="N3-17")&&Time.time-beatTime>2.5f&&lift!=null&&
                lift.CanStartUnattendedTrip()&&transport?.HasTrips!=true)
                StartEvent("N3-17",OfficeWindow());
            return;
        }
        if(RunningSequence)return;
        bool keys=story.BorrowedKeys().Length>0;
        bool signed=story.state.officeDesk.signedIn.Any(row=>row.RequiresSignIn&&!row.left);
        if(!keys&&!signed)Mark("n3.closeout.ready");
    }
}
