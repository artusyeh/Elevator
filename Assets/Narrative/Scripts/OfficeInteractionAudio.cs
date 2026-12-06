using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class OfficeInteractionAudio : MonoBehaviour
{
    readonly Dictionary<string,AudioSource> voices = new();

    internal static Vector3 Position(Component item)
    {
        var collider=item.GetComponent<Collider>();
        if(collider!=null)return collider.bounds.center;
        var renderer=item.GetComponent<Renderer>();
        return renderer!=null?renderer.bounds.center:item.transform.position;
    }

    internal static void Play(Component item,string resource,float volume=.55f,Vector3? position=null,bool allowOverlap=false,float maxDistance=9)
    {
        if(!Application.isPlaying||item==null)return;
        var audio=item.GetComponent<OfficeInteractionAudio>();
        if(audio==null)audio=item.gameObject.AddComponent<OfficeInteractionAudio>();
        audio.PlayAt(resource,volume,position??Position(item),allowOverlap,maxDistance);
    }

    void PlayAt(string resource,float volume,Vector3 position,bool allowOverlap,float maxDistance)
    {
        if(!allowOverlap&&voices.TryGetValue(resource,out var existing)&&existing!=null&&existing.isPlaying)return;
        var clip=Resources.Load<AudioClip>("Audio/"+resource);
        if(clip==null)return;
        // Independent of the prop: collecting a key or hiding a book must not cut off its sound.
        var root=new GameObject(resource+" audio");
        root.transform.position=position;
        var source=root.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.clip=clip;
        source.volume=volume;
        source.spatialBlend=1;
        source.spread=0;
        source.dopplerLevel=0;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=.8f;
        source.maxDistance=Mathf.Max(1,maxDistance);
        NarrativeSfx.Route(source);
        voices[resource]=source;
        source.Play();
        Destroy(root,clip.length+.15f);
    }
}
