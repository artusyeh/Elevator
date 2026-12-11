using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class LateNightAlley : MonoBehaviour
{
    StoryDirector story;
    AlleySoundscape soundscape;
    Light[] streetLights;
    Color[] lampColors;
    bool[] lampEnabled;
    float[] lampTemperature,lampIntensity;
    bool[] lampTemperatureMode;
    Transform vending;
    Vector3 vendingPosition;
    Quaternion vendingRotation;
    Light[] vendingLights;
    bool[] vendingLightEnabled;
    Renderer[] vendingRenderers;
    MaterialPropertyBlock[] vendingProperties;
    bool cueStarted,vendingEcho,catAppeared;

    internal static LateNightAlley Install(StoryDirector story,Scene scene)
    {
        var root=new GameObject("Late shift alley");
        SceneManager.MoveGameObjectToScene(root,scene);
        var alley=root.AddComponent<LateNightAlley>();
        alley.story=story;
        alley.soundscape=FindFirstObjectByType<AlleySoundscape>();
        alley.streetLights=FindFirstObjectByType<AlleyAtmosphere>()?.streetLights?.Select(fixture=>fixture.light)
            .Where(light=>light!=null).ToArray();
        alley.PrepareLamps();
        alley.RestoreCollapsedMachine(scene);
        if(story.state.night==5&&alley.vending!=null)alley.BindStormInspection();
        if(story.state.night==7)alley.soundscape?.SetEncounterGain(.28f);
        return alley;
    }

    void BindStormInspection()
    {
        var marker=new GameObject("Inspect the fallen vending machine");
        marker.transform.SetParent(transform,false);
        marker.transform.position=vending.position+Vector3.up*.42f;
        var collider=marker.AddComponent<BoxCollider>();
        collider.size=new Vector3(1.35f,.92f,.74f);
        collider.isTrigger=true;
        var target=marker.AddComponent<NightTwoInteraction>();
        target.Prompt="Inspect the fallen vending machine";
        target.Available=()=>story.CurrentId=="arrival"&&!story.Has("n5.storm.checked");
        target.Action=()=>{
            story.AddRecord("Storm damage · Alley","The machine has fallen forward into the roadway. The pavement and the main entrance are passable.");
            story.Emit("n5.storm.checked");
            story.PlayLegacyDialogue("Aki","It's still lying in the road. I’ll put it in the report.",2.7f);
        };
    }

    void PrepareLamps()
    {
        if(streetLights==null)return;
        lampColors=streetLights.Select(lamp=>lamp.color).ToArray();
        lampEnabled=streetLights.Select(lamp=>lamp.enabled).ToArray();
        lampTemperature=streetLights.Select(lamp=>lamp.colorTemperature).ToArray();
        lampIntensity=streetLights.Select(lamp=>lamp.intensity).ToArray();
        lampTemperatureMode=streetLights.Select(lamp=>lamp.useColorTemperature).ToArray();
        for(int i=0;i<streetLights.Length;i+=2)
        {
            streetLights[i].useColorTemperature=true;
            streetLights[i].colorTemperature=4880+story.state.night*95;
            streetLights[i].color=new Color(.86f,1,.92f);
        }
    }

    void RestoreCollapsedMachine(Scene scene)
    {
        vending=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>())
            .Where(item=>item.name=="Vending Machine").OrderBy(item=>Mathf.Abs(item.position.z-12.50f)).FirstOrDefault();
        if(vending==null)return;
        vendingPosition=vending.position;
        vendingRotation=vending.rotation;
        var hinge=vendingPosition+Vector3.left*.38f;
        if(Physics.Raycast(vendingPosition+Vector3.left*.76f+Vector3.up*.55f,Vector3.down,out var street,1.5f,
               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))hinge.y=street.point.y;
        var fall=Quaternion.AngleAxis(90,Vector3.forward);
        vending.SetPositionAndRotation(hinge+fall*(vendingPosition-hinge),fall*vendingRotation);
        vendingLights=vending.GetComponentsInChildren<Light>(true);
        vendingLightEnabled=vendingLights.Select(light=>light.enabled).ToArray();
        foreach(var light in vendingLights)light.enabled=false;
        vendingRenderers=vending.GetComponentsInChildren<Renderer>(true);
        vendingProperties=new MaterialPropertyBlock[vendingRenderers.Length];
        var block=new MaterialPropertyBlock();
        for(int i=0;i<vendingRenderers.Length;i++)
        {
            var renderer=vendingRenderers[i];
            vendingProperties[i]=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(vendingProperties[i]);
            renderer.GetPropertyBlock(block);
            block.SetColor("_EmissionColor",Color.black);
            renderer.SetPropertyBlock(block);
        }
        Physics.SyncTransforms();
    }

    void Update()
    {
        var player=InteractionScanner.Active;
        if(player==null||story.Opening||story.CurrentId!="arrival"||GameTransitions.Busy||GameShell.Paused)return;
        var feet=player.transform.position;
        int night=story.state.night;
        if(night==5&&!vendingEcho&&vending!=null&&Mathf.Abs(feet.z-vending.position.z)<2.0f&&
           Vector3.Distance(feet,vending.position)<6.2f)
        {
            vendingEcho=true;
            StartCoroutine(MachineEcho());
        }
        if(!catAppeared&&feet.z>25.4f)
        {
            catAppeared=true;
            StartCoroutine(CatAtEntrance(night));
        }
        if(cueStarted)return;
        if(feet.z<(night==7?7.2f:night==6?15.4f:19.7f))return;
        BeginCue(feet);
    }

    IEnumerator MachineEcho()
    {
        var spout=vending.position+Vector3.up*.32f+Vector3.left*.47f;
        Emit("Audio/Alley/Passage Metal 1",spout,.33f,6f);
        yield return new WaitForSeconds(.32f);
        Emit("Audio/Alley/Passage Metal 2",spout+Vector3.down*.18f,.25f,5f);
    }

    IEnumerator CatAtEntrance(int night)
    {
        var source=NightTwoScene.ResidentAsset("Cat");
        if(source==null)yield break;
        Vector3 at=new(-.8f,.08f,29.5f);
        if(Physics.Raycast(at+Vector3.up*.4f,Vector3.down,out var floor,1.15f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            at.y=floor.point.y+.015f;
        var model=Instantiate(source,at,Quaternion.LookRotation(Vector3.forward),transform);
        model.name="Cat near the apartment entrance";
        foreach(var item in model.GetComponentsInChildren<Collider>(true))item.enabled=false;
        var renderers=model.GetComponentsInChildren<Renderer>();
        if(renderers.Length>0)
        {
            var bounds=renderers[0].bounds;
            foreach(var item in renderers)bounds.Encapsulate(item.bounds);
            model.transform.localScale*=.67f/Mathf.Max(.02f,bounds.size.y);
            model.transform.position+=Vector3.up*(at.y-renderers.Min(item=>item.bounds.min.y));
        }
        NightTwoScene.PlayClip(model,night==7?"Sit":"Idle","Idle");
        yield return new WaitForSeconds(night==5?.65f:1.42f);
        if(night>=6)Emit(night==7?"Night 2/Cat Hiss":"Night 2/Cat Meow Replacement",model.transform.position,.37f,8);
        Vector3 exit=model.transform.position+new Vector3(-2.9f,0,-.4f);
        var start=model.transform.position;
        model.transform.rotation=Quaternion.LookRotation(exit-start);
        NightTwoScene.PlayClip(model,"Trot","Run","Walk");
        for(float t=0;t<1.3f;t+=Time.deltaTime)
        {
            var p=Vector3.Lerp(start,exit,t/1.3f);
            if(Physics.Raycast(p+Vector3.up*.40f,Vector3.down,out var ground,1.25f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))p.y=ground.point.y+start.y-at.y;
            model.transform.position=p;
            yield return null;
        }
        Destroy(model);
    }

    void BeginCue(Vector3 feet)
    {
        if(cueStarted)return;
        cueStarted=true;
        StartCoroutine(Cue(feet));
    }

    IEnumerator Cue(Vector3 feet)
    {
        if(story.state.night==7)
        {
            var lamps=streetLights?.Where(light=>light.transform.position.z>feet.z-1)
                .OrderBy(light=>light.transform.position.z).Take(4).ToArray();
            if(lamps!=null)
            foreach(var lamp in lamps)
            {
                Emit("Audio/Alley/Passage Metal 2",lamp.transform.position,.59f,18);
                if(GameOptions.Current.reducedFlashing)lamp.intensity*=.42f;
                else lamp.enabled=false;
                yield return new WaitForSeconds(.61f);
            }
            Emit("Audio/Entity/Figure Footstep 03",feet+Vector3.right*2.2f+Vector3.forward*5.8f,.72f,14);
        }
        else
        {
            var passage=feet+Vector3.right*3.4f+Vector3.forward*3.6f;
            Emit("Audio/Alley/Passage Metal 1",passage,.50f,13);
            yield return new WaitForSeconds(1.1f);
            if(story.state.night==6)
            {
                Emit("Audio/Faint Breathing",passage,.44f,10);
                story.PlayDialogue("alley.mimic");
            }
            else Emit("Audio/Entity/Figure Footstep 02",passage+Vector3.right,.56f,12);
        }
        story.Emit("late.alley.cue");
    }

    void Emit(string asset,Vector3 position,float volume,float distance)
    {
        var clip=Resources.Load<AudioClip>(asset);
        if(clip==null)return;
        var source=new GameObject(clip.name).AddComponent<AudioSource>();
        source.transform.SetParent(transform,false);
        source.transform.position=position;
        source.spatialBlend=1;
        source.minDistance=1.2f;
        source.maxDistance=distance;
        GameOptions.Route(source,"Effects");
        source.PlayOneShot(clip,volume);
        Destroy(source.gameObject,clip.length+.2f);
    }

    void OnDisable()
    {
        if(soundscape!=null)soundscape.SetEncounterGain(1);
        if(vending!=null)
        {
            vending.SetPositionAndRotation(vendingPosition,vendingRotation);
            for(int i=0;i<vendingLights.Length;i++)
                if(vendingLights[i]!=null)vendingLights[i].enabled=vendingLightEnabled[i];
            for(int i=0;i<vendingRenderers.Length;i++)
                if(vendingRenderers[i]!=null)vendingRenderers[i].SetPropertyBlock(vendingProperties[i]);
        }
        if(lampColors!=null)for(int i=0;i<streetLights.Length;i++)
        {
            var light=streetLights[i];
            if(light==null)continue;
            light.color=lampColors[i];
            light.enabled=lampEnabled[i];
            light.colorTemperature=lampTemperature[i];
            light.intensity=lampIntensity[i];
            light.useColorTemperature=lampTemperatureMode[i];
        }
    }

#if UNITY_EDITOR
    internal bool PreviewComplete(string id)=>id switch{"late.alley.cat"=>catAppeared,"late.alley.vending"=>vendingEcho,_=>false};

    internal void Preview(string id)
    {
        if(id=="late.alley.cat")
        {
            NightTwoScene.PreviewAim(new Vector3(0,.05f,24.95f),new Vector3(-.8f,.5f,29.5f));
            return;
        }
        if(id=="late.alley.vending"&&vending!=null)
        {
            Vector3 approach=new(0,.05f,vending.position.z-2.35f);
            NightTwoScene.PreviewAim(approach,vending.position+Vector3.up*.4f);
            return;
        }
        var feet=new Vector3(0,.05f,story.state.night==7?7.4f:story.state.night==6?15.7f:20f);
        NightTwoScene.PreviewAim(feet,feet+Vector3.forward*4f+Vector3.up*1.2f);
        BeginCue(feet);
    }
#endif
}
