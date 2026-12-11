using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MicroHorror : MonoBehaviour
{
    public enum Site { Alley, Lobby, Corridor, Stairs, Office }
    public enum Effect { Metal, Shadow, Step, Channel, Phone, Ballast, FixtureDrop, SequentialFailure, BacklitShadow, FollowingSteps, Knock }
    public enum Phase { Any, Arrival, Work, AfterTask, Closeout, Return }
    public sealed class Cue
    {
        public readonly string id, title;
        public readonly int night;
        public readonly Site site;
        public readonly Effect effect;
        public readonly Phase phase;
        internal Cue(int night,string id,string title,Site site,Effect effect,Phase phase=Phase.Any)
        {this.night=night;this.id=id;this.title=title;this.site=site;this.effect=effect;this.phase=phase==Phase.Any&&site==Site.Alley?Phase.Arrival:phase;}
    }

    public static readonly Cue[] Cues={
        new(1,"M1-01","Metal shifts in an alley passage",Site.Alley,Effect.Metal),
        new(1,"M1-02","A lobby ballast falters",Site.Lobby,Effect.Ballast),
        new(2,"M2-01","Single step across the street",Site.Alley,Effect.Step),
        new(2,"M2-02","A corridor fixture drops out",Site.Corridor,Effect.FixtureDrop),
        new(2,"M2-03","Metal settles behind a stair door",Site.Stairs,Effect.Metal),
        new(2,"M2-04","CRT drops a frame",Site.Office,Effect.Channel),
        new(3,"M3-01","Metal rolls into a side street",Site.Alley,Effect.Metal),
        new(3,"M3-02","One footfall on the landing",Site.Stairs,Effect.Step),
        new(3,"M3-03","A monitor loses signal",Site.Office,Effect.Channel),
        new(3,"M3-04","One tube lights an impossible shadow",Site.Corridor,Effect.BacklitShadow),
        new(3,"M3-05","Movement behind the lobby doorway",Site.Lobby,Effect.Shadow),
        new(3,"M3-06","Short vibration with no message history",Site.Corridor,Effect.Phone),
        new(4,"M4-01","Impact behind an alley shutter",Site.Alley,Effect.Metal),
        new(4,"M4-02","A step in the flooded street",Site.Alley,Effect.Step),
        new(4,"M4-03","A shadow in the lobby during the storm",Site.Lobby,Effect.Shadow),
        new(4,"M4-04","Echo on the stairs",Site.Stairs,Effect.Metal),
        new(4,"M4-05","Movement just outside the office",Site.Office,Effect.Shadow),
        new(4,"M4-06","Late maintenance ping",Site.Corridor,Effect.Phone),
        new(4,"M4-07","Footstep behind the corridor corner",Site.Corridor,Effect.Step),
        new(4,"M4-08","An isolated fixture fails after power returns",Site.Corridor,Effect.FixtureDrop),
        new(5,"M5-01","The stairwell fluorescent goes dark",Site.Stairs,Effect.FixtureDrop),
        new(5,"M5-02","An empty corridor answers",Site.Corridor,Effect.Step),
        new(5,"M5-03","A cold streetlight starts buzzing",Site.Alley,Effect.Ballast),
        new(6,"M6-01","A fluorescent shadow moves by itself",Site.Corridor,Effect.BacklitShadow),
        new(6,"M6-02","A footstep outside the office",Site.Office,Effect.Step),
        new(6,"M6-03","A side-passage light drops out",Site.Alley,Effect.FixtureDrop),
        new(6,"M6-04","A ballast responds to a presence",Site.Corridor,Effect.Ballast),
        new(7,"M7-01","Movement under an alley streetlight",Site.Alley,Effect.BacklitShadow),
        new(7,"M7-02","An impact beyond the lobby",Site.Lobby,Effect.Metal),
        new(7,"M7-03","A shadow in the residential corridor",Site.Corridor,Effect.Shadow),
        new(7,"M7-04","The office monitor drops a frame",Site.Office,Effect.Channel),
        new(7,"M7-05","Fluorescent lamps fail in sequence",Site.Corridor,Effect.SequentialFailure),
        new(5,"M5-04","A knock inside the empty lobby",Site.Lobby,Effect.Knock,Phase.Arrival),
        new(5,"M5-05","A second set of steps follows the inspection",Site.Corridor,Effect.FollowingSteps,Phase.Work),
        new(5,"M5-06","Someone answers a finished job from behind the wall",Site.Corridor,Effect.Knock,Phase.AfterTask),
        new(5,"M5-07","The monitor drops out after the last job",Site.Office,Effect.Channel,Phase.Closeout),
        new(5,"M5-08","A shadow crosses the lobby on departure",Site.Lobby,Effect.Shadow,Phase.Closeout),
        new(5,"M5-09","Footsteps follow Aki away from the building",Site.Alley,Effect.FollowingSteps,Phase.Return),
        new(6,"M6-05","Metal moves in the lobby before clock-in",Site.Lobby,Effect.Metal,Phase.Arrival),
        new(6,"M6-06","Footsteps descend the next flight",Site.Stairs,Effect.FollowingSteps,Phase.Work),
        new(6,"M6-07","A knock follows a completed corridor check",Site.Corridor,Effect.Knock,Phase.AfterTask),
        new(6,"M6-08","Knocking outside the office after the work is done",Site.Office,Effect.Knock,Phase.Closeout),
        new(6,"M6-09","The lobby light dims during departure",Site.Lobby,Effect.Ballast,Phase.Closeout),
        new(6,"M6-10","The alley footsteps stop just behind Aki",Site.Alley,Effect.FollowingSteps,Phase.Return),
        new(7,"M7-06","A knock from the empty security office",Site.Lobby,Effect.Knock,Phase.Arrival),
        new(7,"M7-07","Heavy steps on the other side of the stair door",Site.Stairs,Effect.FollowingSteps,Phase.Work),
        new(7,"M7-08","The corridor answers the completed inspection",Site.Corridor,Effect.Knock,Phase.AfterTask),
        new(7,"M7-09","The office light sags before the final report",Site.Office,Effect.Ballast,Phase.Closeout),
        new(7,"M7-10","Something follows toward the exit",Site.Lobby,Effect.FollowingSteps,Phase.Closeout)
    };

    // Cooldowns are shared by locations in the chapter. The available cues set its upper budget.
    static readonly Vector2[] Cooldown={new(74,105),new(58,86),new(49,75),new(42,66),new(39,57),new(33,51),new(22,36)};
    StoryDirector story;
    Cue[] candidates;
    float nextCheck, quietUntil,nextProximityCheck;
    bool active,previewOnly,alley;
    Action undo;
    Material shadowMaterial;
    CctvSystem cctv;
    DeskNpcEncounter reception;
    Cue pendingPreview;
    LightCircuit[] fixtures;
    Light[] streetlamps;
    Vector3 previous;
    float motion;

    internal static MicroHorror Install(StoryDirector director,Scene scene)
    {
        var root=new GameObject("Short environmental scares");
        SceneManager.MoveGameObjectToScene(root,scene);
        var timer=root.AddComponent<MicroHorror>();
        timer.story=director;
        timer.alley=scene.name=="Alley";
        timer.candidates=Cues.Where(cue=>cue.night==director.state.night&&(cue.site==Site.Alley)==timer.alley).ToArray();
        timer.cctv=FindFirstObjectByType<CctvSystem>();
        timer.reception=FindFirstObjectByType<DeskNpcEncounter>();
        timer.fixtures=FindObjectsByType<LightCircuit>(FindObjectsSortMode.None).Where(item=>
            item.gameObject.scene==scene&&item.GetComponentInParent<NarrativeLightFault>()==null&&item.lights?.Length>0).ToArray();
        var outside=timer.alley?FindFirstObjectByType<AlleyAtmosphere>():null;
        timer.streetlamps=outside?.streetLights?.Select(fixture=>fixture.light).Where(item=>item!=null).ToArray()
            ??Array.Empty<Light>();
        timer.quietUntil=Time.time+(director.state.night>=5?12:36);
        return timer;
    }

    internal void MonsterProximity(Vector3 presence)
    {
        const string id="fixture.presence";
        var player=InteractionScanner.Active;
        if(alley||active||player==null||player.eyes==null||player.phoneOpen||player.menuOpen||player.cutscenePlaying||
           player.documentOpen||Time.time<quietUntil||Time.time<nextProximityCheck||story.Has(id))return;
        nextProximityCheck=Time.time+.38f;
        var eye=player.eyes.transform;
        if((eye.position-presence).sqrMagnitude>7.5f*7.5f)return;
        var nearby=fixtures.Where(bank=>bank!=null&&bank.Powered&&bank.lights.Any(lamp=>lamp!=null&&lamp.enabled&&
            (lamp.transform.position-presence).sqrMagnitude<3.4f*3.4f)).Take(1).ToArray();
        if(nearby.Length==0)return;
        var eventCue=new Cue(story.state.night,id,"Ballast reacts to a nearby presence",Site.Corridor,Effect.Ballast);
        StartCoroutine(Fluorescent(eventCue,eye,nearby,null));
        Consume(eventCue);
    }

    void OnDisable()
    {
        StopAllCoroutines();
        undo?.Invoke();
        undo=null;
        active=false;
    }

    void OnDestroy(){if(shadowMaterial!=null)Destroy(shadowMaterial);}

    void Update()
    {
        var player=InteractionScanner.Active;
        if(active||player==null||player.eyes==null)return;
        if(previewOnly)
        {
            if(pendingPreview!=null&&!GameShell.Paused&&Play(pendingPreview,player,true))pendingPreview=null;
            return;
        }
        if(!story.MicroHorrorAvailable||reception?.Current!=null||player.phoneOpen||player.documentOpen||
            player.FocusedTarget!=null||!alley&&!story.Working&&
            !(story.state.night>=5&&story.CurrentId is "arrival" or "begin" or "report" or "leave"))
        {
            quietUntil=Mathf.Max(quietUntil,Time.time+7);
            return;
        }
        if(Time.time<nextCheck)return;
        nextCheck=Time.time+.55f;
        var feet=player.transform.position;
        motion=Vector3.Distance(feet,previous);
        previous=feet;
        if(Time.time<quietUntil||player.eyes==null)return;
        var site=alley?Site.Alley:story.IsInArea("office.zone")?Site.Office:
            feet.x< -2.4f&&feet.z>9.6f?Site.Stairs:feet.y>1.6f?Site.Corridor:Site.Lobby;
        if(alley&&(feet.z<5||feet.z>39))return;
        foreach(var cue in candidates.Where(cue=>cue.site==site&&!story.Has(cue.id)&&PhaseAvailable(cue))
            .OrderBy(cue=>cue.phase==Phase.Any?1:0).ThenBy(_=>UnityEngine.Random.value))
            if((motion>.12f||cue.effect==Effect.Channel||cue.phase==Phase.AfterTask)&&Play(cue,player,false))return;
    }

    bool PhaseAvailable(Cue cue)=>cue.phase switch
    {
        Phase.Arrival=>story.CurrentId is "arrival" or "begin",
        Phase.Work=>story.Working,
        Phase.AfterTask=>story.WorkInteractionsAvailable&&story.definition.management.assignments.Any(task=>
            task.requiredForCloseout&&NarrativeWork.Finished(story.state,task.id)),
        Phase.Closeout=>story.CurrentId is "report" or "leave",
        Phase.Return=>story.CurrentId=="home"&&!story.FinalEndingActive,
        _=>true
    };

    bool Play(Cue cue,InteractionScanner player,bool preview)
    {
        var eye=player.eyes.transform;
        Vector3 direction=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
        if(direction==Vector3.zero)direction=player.transform.forward;
        Vector3 point=eye.position-direction*1.3f-Vector3.up*.30f;
        if(cue.effect is Effect.Ballast or Effect.FixtureDrop or Effect.SequentialFailure or Effect.BacklitShadow)
        {
            if(!PlayFluorescent(cue,eye))return false;
        }
        else if(cue.effect==Effect.Shadow)
        {
            if(GameOptions.Current.reducedFlashing)
            {
                Sound("Audio/Alley/Passage Metal 1",point,.32f);
                Consume(cue);
                return true;
            }
            if(!Physics.Raycast(eye.position,(eye.forward+eye.right*.38f).normalized,out var wall,5.2f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||wall.distance<.85f||
                Mathf.Abs(wall.normal.y)>.45f)return false;
            StartCoroutine(CrossShadow(wall,eye.right));
        }
        else if(cue.effect==Effect.Channel)
        {
            var monitor=cctv?.monitors?.Where(m=>m!=null&&m.screen!=null&&m.Powered&&
                (preview||(m.screen.bounds.center-eye.position).sqrMagnitude<8f&&
                 Vector3.Angle(eye.forward,m.screen.bounds.center-eye.position)<32))
                .OrderBy(m=>(m.screen.bounds.center-eye.position).sqrMagnitude).FirstOrDefault();
            var feeds=cctv?.channels;
            if(monitor==null||feeds==null||feeds.Length==0)return false;
            var channel=feeds[Mathf.Clamp(monitor.ChannelIndex,0,feeds.Length-1)];
            if(channel==null||channel.scriptedSignalLoss||!channel.Powered)return false;
            if(!GameOptions.Current.reducedFlashing)StartCoroutine(ChannelDrop(channel));
            Sound("Audio/CCTV Broken",monitor.transform.position,.19f);
        }
        else if(cue.effect==Effect.Phone)
            story.Presentation.NotifyTransientPhone("New message",
                cue.night==3?"Did you hear that?":"Maintenance request updated.",PhoneIcon.Symbol.Chat,true);
        else if(cue.effect==Effect.FollowingSteps)
            StartCoroutine(FollowingSteps(point,direction));
        else if(cue.effect==Effect.Knock)
        {
            // Keep the source in the scene; a knock never creates a new assignment or interaction.
            Vector3 source=story.IsInArea("office.zone")&&story.Binding("office.door")!=null?
                ProtectiveSalt.OutsideOffice(story.Binding("office.door").transform)+Vector3.up:point;
            Sound("Audio/Door Knock",source,.37f);
        }
        else
        {
            if(Physics.Linecast(eye.position,point,out var block,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                point=block.point+block.normal*.16f;
            Sound(cue.effect==Effect.Step?"Audio/Footsteps/Stairs/Stairs 02":"Audio/Alley/Passage Metal 1",
                point,cue.effect==Effect.Step?.48f:.39f);
        }
        Consume(cue);
        return true;
    }

    IEnumerator FollowingSteps(Vector3 start,Vector3 forward)
    {
        active=true;
        for(int i=0;i<3;i++)
        {
            if(!story.HorrorWindowAvailable||story.RuleEncounterActive||story.FatalSequenceActive||
                story.LateEncounterBusy||story.LateCallbackActive||story.Dialogue.HasAny)break;
            Sound("Audio/Entity/Figure Footstep 0"+(i+1),start-forward*(1.4f-i*.45f),.34f+i*.05f);
            yield return new WaitForSeconds(.64f);
        }
        active=false;
    }

    bool PlayFluorescent(Cue cue,Transform eye)
    {
        const float distance=7.5f;
        var banks=fixtures.Where(item=>item!=null&&item.Powered&&item.lights.Any(light=>
            light!=null&&light.enabled&&(light.transform.position-eye.position).sqrMagnitude<distance*distance))
            .OrderBy(item=>(item.transform.position-eye.position).sqrMagnitude).Take(3).ToArray();
        var street=streetlamps.Where(item=>item!=null&&item.enabled&&
            (item.transform.position-eye.position).sqrMagnitude<distance*distance)
            .OrderBy(item=>(item.transform.position-eye.position).sqrMagnitude).FirstOrDefault();
        if(banks.Length==0&&street==null)return false;
        StartCoroutine(Fluorescent(cue,eye,banks,street));
        return true;
    }

    IEnumerator Fluorescent(Cue cue,Transform eye,LightCircuit[] banks,Light street)
    {
        active=true;
        float baseline=street!=null?street.intensity:0;
        int count=cue.effect==Effect.SequentialFailure?banks.Length:Mathf.Min(1,banks.Length);
        undo=()=>
        {
            for(int i=0;i<count;i++)if(banks[i]!=null)banks[i].SetSceneLevel(1);
            if(street!=null)street.intensity=baseline;
        };
        Vector3 point=count>0?banks[0].lights.First(light=>light!=null&&light.enabled).transform.position:street.transform.position;
        Sound("Audio/Alley/Ballast",point,.42f);
        yield return new WaitForSeconds(.28f);
        bool reduced=GameOptions.Current.reducedFlashing;
        float limit=cue.effect==Effect.Ballast?.63f:reduced?.40f:0;
        for(int i=0;i<count;i++)
        {
            if(banks[i]!=null&&banks[i].Powered)banks[i].SetSceneLevel(limit);
            if(i+1<count)
            {
                Sound("Audio/Alley/Ballast",banks[i].transform.position,.32f);
                yield return new WaitForSeconds(.30f);
            }
        }
        if(street!=null)street.intensity=baseline*Mathf.Max(.05f,limit);
        yield return new WaitForSeconds(cue.effect==Effect.Ballast?.42f:1.1f);
        Finish();
        if(cue.effect==Effect.BacklitShadow&&!reduced&&
           Physics.Raycast(eye.position,(eye.forward+eye.right*.25f).normalized,out var surface,
               6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
           surface.distance>1.15f&&Mathf.Abs(surface.normal.y)<.45f)
            yield return CrossShadow(surface,eye.right);
    }

    void Consume(Cue cue)
    {
        var gap=Cooldown[cue.night-1];
        quietUntil=Time.time+UnityEngine.Random.Range(gap.x,gap.y);
        story.Emit(cue.id);
    }

    IEnumerator CrossShadow(RaycastHit surface,Vector3 side)
    {
        var shader=Shader.Find("Elevator/Detached Shadow");
        if(shader==null)yield break;
        shadowMaterial??=new Material(shader);
        var shadow=GameObject.CreatePrimitive(PrimitiveType.Quad);
        shadow.name="Passing wall shadow";
        shadow.transform.SetParent(transform,false);
        shadow.transform.rotation=Quaternion.LookRotation(-surface.normal,Vector3.up);
        shadow.GetComponent<Collider>().enabled=false;
        shadow.GetComponent<MeshRenderer>().sharedMaterial=shadowMaterial;
        shadow.transform.localScale=new Vector3(.55f,1.03f,1);
        Vector3 along=Vector3.ProjectOnPlane(side,surface.normal).normalized;
        Vector3 center=surface.point+surface.normal*.012f;
        active=true;
        undo=()=>{if(shadow!=null)Destroy(shadow);};
        for(float t=0;t<.29f;t+=Time.deltaTime)
        {
            shadow.transform.position=center+along*Mathf.Lerp(-.44f,.44f,t/.29f);
            yield return null;
        }
        Finish();
    }

    IEnumerator ChannelDrop(CctvChannel channel)
    {
        active=true;
        channel.scriptedSignalLoss=true;
        undo=()=>{if(channel!=null)channel.scriptedSignalLoss=false;};
        yield return new WaitForSeconds(.32f);
        Finish();
    }

    void Finish()
    {
        undo?.Invoke();
        undo=null;
        active=false;
    }

    void Sound(string resource,Vector3 at,float volume)
    {
        var clip=Resources.Load<AudioClip>(resource);
        if(clip==null)return;
        var emitter=new GameObject("Brief environmental sound").AddComponent<AudioSource>();
        emitter.transform.SetParent(transform,false);
        emitter.transform.position=at;
        emitter.spatialBlend=1;
        emitter.minDistance=.85f;
        emitter.maxDistance=8;
        GameOptions.Route(emitter,"Effects");
        emitter.PlayOneShot(clip,volume);
        Destroy(emitter.gameObject,clip.length+.1f);
    }

#if UNITY_EDITOR
    internal bool Preview(string id)
    {
        var cue=candidates.FirstOrDefault(candidate=>candidate.id==id);
        var player=InteractionScanner.Active;
        if(cue==null||player==null||player.eyes==null)return false;
        previewOnly=true;
        Vector3 feet=cue.site switch{
            Site.Alley=>new Vector3(0,.05f,12),Site.Stairs=>new Vector3(-2.95f,.05f,9.4f),
            Site.Office=>new Vector3(-4.08f,.05f,3.26f),Site.Corridor=>new Vector3(.04f,5.84f,7.0f),
            _=>new Vector3(0,.045f,3.65f)};
        var direction=cue.site is Site.Corridor or Site.Lobby?Vector3.right:cue.site==Site.Office?Vector3.right:Vector3.forward;
        NightTwoScene.PreviewAim(feet,feet+direction*2+Vector3.up*1.5f);
        Physics.SyncTransforms();
        if(!Play(cue,player,true))pendingPreview=cue;
        return true;
    }
#endif
}
