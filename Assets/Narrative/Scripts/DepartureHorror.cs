using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Departure beats use the real walk-home route. They never advance work or the chapter.
internal sealed class DepartureHorror : MonoBehaviour
{
    StoryDirector story;
    Light[] lamps;
    float[] levels;
    bool[] enabledLamps;
    AlleySoundscape soundscape;
    internal bool Active {get;private set;}
    float quietUntil;

    internal static DepartureHorror Install(StoryDirector story,Scene scene)
    {
        var root=new GameObject("Walk-home encounters");
        SceneManager.MoveGameObjectToScene(root,scene);
        var runtime=root.AddComponent<DepartureHorror>();
        runtime.story=story;
        runtime.soundscape=FindFirstObjectByType<AlleySoundscape>();
        runtime.lamps=FindFirstObjectByType<AlleyAtmosphere>()?.streetLights?.Select(item=>item.light).Where(item=>item!=null).ToArray()??System.Array.Empty<Light>();
        runtime.levels=runtime.lamps.Select(item=>item.intensity).ToArray();
        runtime.enabledLamps=runtime.lamps.Select(item=>item.enabled).ToArray();
        runtime.quietUntil=Time.time+3;
        return runtime;
    }

    void Update()
    {
        var player=InteractionScanner.Active;
        if(Active||player==null||story.TravelPhase!=StoryDirector.CampaignPhase.Departing||
            !story.MicroHorrorAvailable||Time.time<quietUntil||player.phoneOpen||player.documentOpen)return;
        float z=player.transform.position.z;
        int stage=z>35?0:z>18?1:2;
        if(z<5)return;
        string id=$"n{story.state.night}.departure.{stage}";
        if(story.Has(id))return;
        StartCoroutine(Play(stage,id));
    }

    IEnumerator Play(int stage,string id)
    {
        Active=true;
        var player=InteractionScanner.Active;
        var at=player.transform.position;
        var behind=-Vector3.ProjectOnPlane(player.eyes.transform.forward,Vector3.up).normalized;
        int night=story.state.night;
        if(stage==0)
        {
            if(night==6)soundscape?.SetEncounterGain(.08f);
            for(int i=0;i<3;i++)
            {
                Sound("Audio/Entity/Figure Footstep 0"+(i+1),at+behind*(4-i*.6f),.42f+i*.08f);
                yield return new WaitForSeconds(.65f);
            }
            if(night==4)story.PlayLegacyDialogue("From the passage","Aki? Wait...",2.5f);
        }
        else if(stage==1)
        {
            var nearby=lamps.Where(lamp=>lamp.enabled).OrderBy(lamp=>(lamp.transform.position-at).sqrMagnitude).Take(night==6?3:1);
            foreach(var lamp in nearby)
            {
                Sound("Audio/Alley/Ballast",lamp.transform.position,.55f);
                lamp.intensity*=GameOptions.Current.reducedFlashing?.5f:.07f;
                yield return new WaitForSeconds(.65f);
            }
            if(night==6)
            {
                Sound("Audio/Entity/Window Pressure",at+Vector3.right*2.3f+Vector3.up*2.6f,.74f);
                story.PlayLegacyDialogue("Aki's voice behind her","I just need to get through tonight.",3);
            }
            else Sound("Audio/Alley/Passage Metal 1",at+Vector3.left*2.5f,.58f);
        }
        else
        {
            if(night==5)
            {
                var machine=GameObject.Find("Vending Machine");
                var origin=machine!=null?machine.transform.position:at+Vector3.left*2;
                Sound("Audio/Alley/Passage Metal 1",origin,.48f);
                yield return new WaitForSeconds(.32f);
                Sound("Audio/Alley/Passage Metal 2",origin,.44f);
            }
            story.CloseScare(night==6&&story.Has("n6.window.seen")?CloseRangeScares.Shot.Overhead:CloseRangeScares.Shot.Corner,
                at+behind*1.7f+Vector3.up*1.4f);
            PlayerFearAudio.React(PlayerFearAudio.Reaction.Startle);
        }
        story.Emit(id);
        yield return new WaitForSeconds(.6f);
        Restore();
        Active=false;
        quietUntil=Time.time+8;
    }

    void Sound(string path,Vector3 point,float volume)
    {
        var clip=Resources.Load<AudioClip>(path);
        if(clip==null)return;
        var source=new GameObject("Departure sound").AddComponent<AudioSource>();
        source.transform.SetParent(transform,false);source.transform.position=point;
        source.spatialBlend=1;source.minDistance=1;source.maxDistance=14;
        GameOptions.Route(source,"Effects");source.PlayOneShot(clip,volume);
        Destroy(source.gameObject,clip.length+.2f);
    }

    void Restore()
    {
        soundscape?.SetEncounterGain(1);
        if(lamps==null)return;
        for(int i=0;i<lamps.Length;i++)if(lamps[i]!=null){lamps[i].intensity=levels[i];lamps[i].enabled=enabledLamps[i];}
    }
    void OnDisable(){StopAllCoroutines();Restore();Active=false;}
}
