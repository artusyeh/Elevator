using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class LateNightCallbacks : MonoBehaviour
{
    const string  Metal="Audio/Alley/Passage Metal 2";
    const string Room601Request="601-119";
    StoryDirector story;
    int night;
    string running;
    DeskNpcEncounter reception;
    NarrativeActor restoredFalseIto;
#if UNITY_EDITOR
    bool previewFalseItoArrival;
#endif
    InteractionScanner Player=>InteractionScanner.Active;
    Vector3 Feet=>Player.transform.position;
    internal bool Active=>running!=null;
    internal bool BlocksOtherEncounters=>running is "n6.ito.false" or "n6.404.reveal" or "n7.room601.voice";
    bool Ready=>Player!=null&&(story.WorkInteractionsAvailable||night==7&&story.CurrentId=="emergency")&&
        !story.FatalSequenceActive&&!story.RuleEncounterActive&&
        !story.LateEncounterBusy&&!story.Dialogue.HasMandatory&&!GameShell.Paused&&!GameTransitions.Busy;
    bool Available=>Ready&&!Active&&!Player.phoneOpen&&!Player.documentOpen;
    internal static LateNightCallbacks Install(StoryDirector director,Scene scene)
    {
        var root=new GameObject("Late-night narrative callbacks");
        SceneManager.MoveGameObjectToScene(root,scene);
        var callback=root.AddComponent<LateNightCallbacks>();
        callback.story=director;
        callback.night=director.state.night;
        callback.reception=FindFirstObjectByType<DeskNpcEncounter>();
        callback.BindRoomPayoffs();
        if(callback.night==6&&callback.Done(DeskNpcEncounter.FalseItoArrival)&&!callback.Done("n6.ito.false"))
            callback.restoredFalseIto=callback.PlaceFalseItoAtLanding();
        if(callback.night==7&&callback.reception?.HomeOf("nakamura") is { } door)
            door.BindKnock(
                ()=>callback.Available&&callback.Done("n7.601.request")&&!callback.Done("n7.room601.voice"),
                ()=>callback.Begin("n7.room601.voice",callback.Room601Voice()));
        if(callback.night==6)callback.BindVisitorInvestigation();
        if(callback.night==7)callback.BindVacancyChecks();
        return callback;
    }

    bool Done(string id)=>story.Has(id);
    void Mark(string id)=>story.Emit(id);
    static Vector3 Ground(Vector3 p)
    {
        if(Physics.Raycast(p+Vector3.up*.38f,Vector3.down,out var hit,.8f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))p.y=hit.point.y+.035f;
        return p;
    }

    void Update()
    {
#if UNITY_EDITOR
        if(story.IsDevelopmentPreview&&!story.DevelopmentContinuesStory&&!previewFalseItoArrival)return;
#endif
        if(!Ready||Active||Player.documentOpen)return;
        if(night==5&&!Player.cutscenePlaying&&BeginNightFivePhotoEncounter())return;
        if(Player.phoneOpen)return;
        UpdateRoomPayoffs();
        if(Active)return;
        if(night==6&&!Done("n6.ito.false")&&FalseItoOnLanding!=null&&
           Feet.y is >8.46f and <9.13f&&Mathf.Abs(Feet.x)<1.35f&&Feet.z is >6.20f and <8.85f)
            Begin("n6.ito.false",FalseIto(FalseItoOnLanding));
        else if(night==7)
        {
            if(!Done("n7.occupancy.601"))
            {
                story.AddRecord("Room 601 · Vacant",story.state.previousReportRequests.Contains("n6.nakamura.killed")?
                    "Room 601 has been empty since the attack last night.": "Nakamura has moved out. The unit is empty.");
                Mark("n7.occupancy.601");
            }
            if(!Done("n7.601.request")&&!Done("n7.escape.started")&&story.FinishedWorkCount>=1)
                PostRoom601Request();
            if(!Done("n7.yuri.final")&&!Done("n7.escape.started")&&story.FinishedWorkCount>=1)
                Begin("n7.yuri.final",YuriMessages());
            else if(!Done("n7.sato.echo")&&Done("n7.escape.started")&&Done("n7.sato.done"))
                Begin("n7.sato.echo",SatoEcho());
        }
    }

    bool Near(Transform item,float radius)=>item!=null&&Mathf.Abs(item.position.y-Feet.y)<1.20f&&
        Vector3.ProjectOnPlane(item.position-Feet,Vector3.up).sqrMagnitude<radius*radius;
    Transform Room601()=>reception?.HomeOf("nakamura")?.transform;
    NarrativeActor FalseItoOnLanding=>restoredFalseIto!=null?restoredFalseIto:reception?.FalseItoAtLanding;

    void BindVisitorInvestigation()
    {
        Interaction("Check for the unregistered visitor",new Vector3(.79f,9.88f,7.66f),new Vector3(.44f,.58f,.58f),
            ()=>Player!=null&&story.Working&&FalseItoOnLanding!=null&&!Done("n6.ito.false")&&!Active&&
                !story.FatalSequenceActive&&!story.RuleEncounterActive&&!story.Dialogue.HasMandatory,
            ()=>Begin("n6.ito.false",FalseIto(FalseItoOnLanding)));
    }

    void BindVacancyChecks()
    {
        Add(Room502Mark,"502");
        Add(Room601()??GameObject.Find("601 Doorway - Nakamura")?.transform,"601");

        void Add(Transform door,string room)
        {
            if(door==null)return;
            var point=door.position;
            point.x-=Mathf.Sign(point.x)*.22f;
            point.y=Mathf.Round(point.y/2.9f)*2.9f+1.22f;
            string signal="n7."+room+".checked";
            Interaction("Check vacant Room "+room,point,new Vector3(.42f,.62f,.74f),
                ()=>story.Working&&!Done(signal)&&!Player.cutscenePlaying,()=>{
                    story.AddRecord("Room "+room+" · Vacancy check","The gate was closed. Management's occupancy list shows the room as vacant.");
                    Mark(signal);
                    if(room=="601"&&Done("n7.601.request")&&!Done("n7.room601.voice")&&Available)
                        Begin("n7.room601.voice",Room601Voice());
                });
        }
    }
    void Begin(string id,IEnumerator action)
    {
        if(Active||Done(id))return;
        running=id;
        StartCoroutine(Sequence());
        IEnumerator Sequence()
        {
            yield return action;
            running=null;
        }
    }

    NarrativeActor PlaceFalseItoAtLanding()
    {
        var source=reception?.ModelOf("ito");
        if(source==null)return null;
        var actor=Instantiate(source,Ground(DeskNpcEncounter.FalseItoLanding),Quaternion.LookRotation(Vector3.forward),transform);
        actor.name="False Ito";
        actor.arrivedSignal="";
        actor.gameObject.SetActive(true);
        if(actor.model!=null)actor.model.SetActive(true);
        return actor;
    }

    IEnumerator FalseIto(NarrativeActor actor,int stage=0,bool review=false)
    {
        var source=reception?.ModelOf("ito");
        if(actor==null||source==null)yield break;
        Vector3 at=actor.transform.position;
        actor.speed=.68f;
        var neck=actor.gameObject.AddComponent<FalseItoNeck>();
        if(!neck.Bind(actor)){Destroy(actor.gameObject);yield break;}
        var light=new GameObject("Lift fluorescent spill").AddComponent<Light>();
        light.transform.SetParent(transform);
        light.transform.position=at+new Vector3(-.44f,1.95f,-.74f);
        light.type=LightType.Point;
        light.range=review?5f:3.25f;
        light.intensity=review?1.85f:1.32f;
        light.color=new Color(.82f,.90f,.78f);
        var practical=FindObjectsByType<LightCircuit>(FindObjectsSortMode.None)
            .Where(item=>Mathf.Abs(item.transform.position.y-at.y)<3f&&Vector3.Distance(item.transform.position,at)<3.9f)
            .OrderBy(item=>Vector3.Distance(item.transform.position,at)).FirstOrDefault();
        string retry=story.CaptureHorrorCheckpoint(null,Array.Empty<string>(),"Before discovering the false delivery worker",
            new Vector3(.18f,8.74f,6.15f),at);
        while(GameTransitions.Busy||story.Opening)yield return null;
        if(review)yield return new WaitForSeconds(.38f);
        if(stage==0)
        {
            story.PlayOfficeDialogue(LateNpcDialogue.Scene("n6.ito.recognize",
                ("Aki","Ito? I thought you weren't coming back."),("Ito","Delivery for Room 000.")),null,actor.transform);
            while(story.Dialogue.Has("n6.ito.recognize"))yield return null;
            yield return new WaitForSeconds(.75f);
        }
        Sound("Audio/Alley/Vending Compressor",at+Vector3.up*2.1f,.28f,5f);
        var slow=AnimationCurve.EaseInOut(0,0,1,90);
        float t0=stage<=1?0:stage==2?2.06f:2.53f;
        for(float t=t0;t<2.54f;t+=Time.deltaTime)
        {
            neck.Angle=t<1.6f?slow.Evaluate(t/1.6f):t<2.24f?90:Mathf.Lerp(90,180,Mathf.SmoothStep(0,1,(t-2.24f)/.29f));
            if(t>=2.24f&&t-Time.deltaTime<2.24f)
            {
                Sound(Metal,at+Vector3.up*1.56f,.54f,8f);
                Sound("Audio/Entity/Window Pressure",at,.65f,11);
            }
            yield return null;
        }
        neck.Angle=180;
        if(stage<3)
        {
            yield return new WaitForSeconds(.64f);
            Sound(Metal,at+Vector3.up*1.62f,.43f,7f);
            for(float t=0;t<.40f;t+=Time.deltaTime)
            {
                neck.SideTilt=t<.17f?
                    Mathf.Lerp(0,28,Mathf.SmoothStep(0,1,t/.17f)):
                    Mathf.Lerp(28,24,Mathf.SmoothStep(0,1,(t-.17f)/.23f));
                yield return null;
            }
        }
        neck.SideTilt=24;
        yield return new WaitForSeconds(.6f);
        story.PlayOfficeDialogue(LateNpcDialogue.Scene("n6.ito.ask",("Ito","Could you show me the way?")),null,actor.transform);
        while(story.Dialogue.Has("n6.ito.ask"))yield return null;
        actor.speed=14;
        actor.Follow(new[]{Feet});
        NightTwoScene.PlayClip(actor.gameObject,"Run","Walk");
        for(float t=0;t<.22f;t+=Time.deltaTime)
        {
            var toward=Vector3.ProjectOnPlane(Feet-actor.transform.position,Vector3.up);
            if(toward.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(toward),1100*Time.deltaTime);
            neck.Angle=Mathf.Lerp(180,0,t/.22f);
            neck.SideTilt=Mathf.Lerp(24,0,t/.22f);
            yield return null;
        }
        actor.StopWalking();
        var impact=gameObject.AddComponent<CloseScareView>();
        impact.Play(CloseRangeScares.Entries[(int)CloseRangeScares.Shot.Ito],Player.eyes,
            6,true,true,null,null,false,.34f,1.2f,2,source.gameObject);
        PlayerFearAudio.React(PlayerFearAudio.Reaction.Terror,PlayerFearAudio.Context.Ito);
        story.PlayLegacyDialogue("Aki","FUCK!",1);
        yield return new WaitForSeconds(.31f);
        bool wasCinematic=Player.cutscenePlaying;
        Player.cutscenePlaying=true;
        try
        {
            yield return story.Presentation.Fade(1,.06f);
            impact.Clear(stopSound:false);
            Destroy(actor.gameObject);
            Destroy(light.gameObject);
            if(practical!=null)practical.SetSceneLevel(1);
            yield return new WaitForSeconds(.55f);
            yield return story.Presentation.Fade(0,.22f);
        }
        finally
        {
            if(Player!=null)Player.cutscenePlaying=wasCinematic;
            if(actor!=null)Destroy(actor.gameObject);
            if(light!=null)Destroy(light.gameObject);
            if(practical!=null)practical.SetSceneLevel(1);
            Destroy(impact);
        }
        story.PlayOfficeDialogue(LateNpcDialogue.Scene("n6.ito.after",
            ("Aki","...What the fuck was that?"),("Aki","He wasn't even here...")),null);
        Mark("n6.ito.false");
    }

    void PostRoom601Request()
    {
        story.SetMaintenance(Room601Request,"New");
        story.Presentation.NotifyTransientPhone("Maintenance · Room 601","Someone is standing outside my door. Please come upstairs.",PhoneIcon.Symbol.Building);
        Mark("n7.601.request");
    }

    IEnumerator Room601Voice()
    {
        var door=Room601();
        if(door==null)yield break;
        if(!Done("n7.601.request"))PostRoom601Request();
        Vector3 point=door.position;
        var model=reception.ModelOf("nakamura");
        GameObject image=null;
        if(model!=null)
        {
            var actor=Instantiate(model,Ground(point+Vector3.right*.25f),Quaternion.LookRotation(Vector3.right),transform);
            image=actor.gameObject;
            image.name="Room 601 impossible occupancy";
            if(actor.model!=null)actor.model.SetActive(true);
            actor.enabled=false;
            image.AddComponent<PhoneCameraSubject>().appearance=PhoneCameraSubject.Appearance.PhotographOnly;
        }
        Sound(Metal,point+Vector3.up*.75f,.28f,6f);
        yield return new WaitForSeconds(.85f);
        bool heard=false;
        story.PlayOfficeDialogue(LateNpcDialogue.Scene("n7.601.voice",
            ("Behind 601","Aki? Thank God."),("Behind 601","Could you open the door?"),
            ("Behind 601","I've been stuck in here since yesterday."),("Behind 601",LateNpcDialogue.NakamuraWarning)),()=>heard=true,door);
        while(story.Dialogue.Has("n7.601.voice"))yield return null;
        if(!heard){if(image!=null)Destroy(image);yield break;}
        Sound("Audio/Entity/Window Pressure",point+Vector3.up*.95f,.96f,13);
        var leaf=reception.HomeOf("nakamura")?.door;
        if(leaf!=null)
        {
            var rest=leaf.localPosition;
            for(float t=0;t<.34f;t+=Time.deltaTime)
            {
                leaf.localPosition=rest+Vector3.forward*(Mathf.Sin(t*74)*.018f*Mathf.Exp(-t*13));
                yield return null;
            }
            leaf.localPosition=rest;
        }
        if(image!=null)Destroy(image);
        Mark("n7.room601.voice");
    }

    IEnumerator YuriMessages()
    {
        story.Send("Yuri","Aki, please don't come looking for me.\nIf you can get out, just go.\nI'm sorry.",messageId:"n7.yuri.goodbye");
        yield return new WaitForSeconds(4f);
        story.Send("Yuri","I'm still waiting for you in Room 000.\nPlease come inside.",messageId:"n7.yuri.000");
        Mark("n7.yuri.final");
    }

    IEnumerator SatoEcho()
    {
        Mark("n7.sato.echo");
        Vector3 point=new(-4.65f,Feet.y+3.15f,11.1f);
        Sound("Audio/Faint Breathing",point,.40f,10);
        yield return new WaitForSeconds(.5f);
        story.PlayLegacyDialogue("From upstairs","Aki, wait. Come back for me.",3.3f);
    }

    bool Visible(NarrativeActor actor)
    {
        var player=Player;
        var eyes=player.eyes.transform.position;
        var ray=actor.transform.position+Vector3.up*1.15f-eyes;
        return Physics.RaycastAll(eyes,ray.normalized,ray.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
            .All(hit=>hit.transform.IsChildOf(player.transform)||hit.transform.IsChildOf(actor.transform));
    }

    void Sound(string asset,Vector3 point,float volume,float range)
    {
        var clip=Resources.Load<AudioClip>(asset);
        if(clip==null)return;
        var emitter=new GameObject(clip.name).AddComponent<AudioSource>();
        emitter.transform.SetPositionAndRotation(point,Quaternion.identity);
        emitter.transform.SetParent(transform,true);
        emitter.spatialBlend=1;
        emitter.minDistance=1.65f;
        emitter.maxDistance=range;
        GameOptions.Route(emitter,"Effects");
        emitter.PlayOneShot(clip,volume);
        Destroy(emitter.gameObject,clip.length+.2f);
    }

#if UNITY_EDITOR
    internal void Preview(string id,int stage)
    {
        switch(id)
        {
            case "N5-ITO":
                if(stage==0)reception?.Queue("ito");
                else reception?.PreviewFarewellAtDesk("ito");
                break;
            case "N6-ITO-FALSE":
                if(stage==0)
                {
                    previewFalseItoArrival=true;
                    NightTwoScene.PreviewAim(new Vector3(-.45f,.05f,3.55f),new Vector3(0,1.40f,.5f));
                    Mark("n6.window.seen");
                    break;
                }
                NightTwoScene.PreviewAim(new Vector3(.20f,8.74f,stage==1?7.25f:6.34f),new Vector3(.34f,10.20f,8.51f));
                Begin("n6.ito.false",FalseIto(PlaceFalseItoAtLanding(),stage,review:stage==1));break;
            case "N6-NAKAMURA":
                if(stage==0)reception?.Queue("nakamura");
                else reception?.PreviewFarewellAtDesk("nakamura");
                break;
            case "N7-601" when Room601()!=null:
                var point=Room601().position;
                NightTwoScene.PreviewAim(Ground(new Vector3(0,14.54f,point.z)),point+Vector3.up);
                Begin("n7.room601.voice",Room601Voice());break;
            case "N7-YURI": Begin("n7.yuri.final",YuriMessages());break;
            case "N7-SATO-VOICE": Begin("n7.sato.echo",SatoEcho());break;
            default: PreviewRoomPayoff(id,stage);break;
        }
    }
#endif
}

internal sealed class FalseItoNeck : MonoBehaviour
{
    Transform neck,head;
    Quaternion neckBase,headBase;
    internal float Angle,SideTilt;

    internal bool Bind(NarrativeActor actor)
    {
        var bones=actor.GetComponentsInChildren<Transform>(true);
        head=bones.FirstOrDefault(bone=>bone.name=="Head");
        neck=bones.FirstOrDefault(bone=>bone.name=="Neck");
        if(head==null)return false;
        headBase=head.localRotation;
        if(neck!=null)neckBase=neck.localRotation;
        return true;
    }

    void LateUpdate()
    {
        if(head==null)return;
        float share=neck==null?0:Angle*.22f;
        if(neck!=null)neck.localRotation=Quaternion.AngleAxis(share,neck.parent.InverseTransformDirection(transform.up))*neckBase;
        head.localRotation=Quaternion.AngleAxis(Angle-share,head.parent.InverseTransformDirection(transform.up))*headBase;
        if(Mathf.Abs(SideTilt)<.01f)return;
        Vector3 tiltAxis=-(Quaternion.AngleAxis(Angle,transform.up)*transform.forward);
        float neckTilt=neck==null?0:SideTilt*.18f;
        if(neck!=null)neck.rotation=Quaternion.AngleAxis(neckTilt,tiltAxis)*neck.rotation;
        head.rotation=Quaternion.AngleAxis(SideTilt-neckTilt,tiltAxis)*head.rotation;
    }
}
