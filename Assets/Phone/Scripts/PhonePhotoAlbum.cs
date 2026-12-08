using System.Collections.Generic;
using UnityEngine;

/// <summary>Bounded, in-memory camera roll. The story session owns the textures.</summary>
public sealed class PhonePhotoAlbum
{
    public const int Width=480;
    public const int Height=640;
    public const int Capacity=12;

    readonly List<Texture2D> photos=new();
    readonly Dictionary<Texture2D,MaintenancePhotography.Evidence> evidence=new();
    readonly Dictionary<Texture2D,string> stamps=new();
    readonly Dictionary<Texture2D,Texture2D> movingPhotos=new();
    readonly HashSet<string> scriptedIds=new();
    readonly Dictionary<Texture2D,int> retryReferences=new();
    Texture2D unknownEvidencePhoto;
    public int Count=>photos.Count;
    public Texture2D PhotoAt(int index)=>index>=0&&index<photos.Count?photos[index]:null;
    internal Texture2D ChangeAt(int index)
    {
        var photo=PhotoAt(index);
        return photo!=null&&movingPhotos.TryGetValue(photo,out var moved)?moved:null;
    }
    internal string CaptionAt(int index)
    {
        var photo=PhotoAt(index);
        if(photo==null)return "";
        string label=evidence.TryGetValue(photo,out var item)?"Evidence · "+item.Label:"";
        if(stamps.TryGetValue(photo,out var stamp))label=label.Length>0?label+" · "+stamp:stamp;
        return label;
    }
    internal string[] EvidenceLabels()
    {
        var result=new List<string>();
        foreach(var item in evidence.Values)result.Add(item.Label);
        return result.ToArray();
    }

    internal void AddCapture(RenderTexture source,MaintenancePhotography.Evidence target=null,string stamp=null)
    {
        var image=ReadCapture(source);
        Append(image);
        if(target!=null)evidence.Add(image,target);
        if(!string.IsNullOrEmpty(stamp))stamps.Add(image,stamp);
    }

    internal void AddMovement(RenderTexture source)
    {
        var image=PhotoAt(Count-1);
        if(image!=null&&!movingPhotos.ContainsKey(image))movingPhotos.Add(image,ReadCapture(source));
    }

    static Texture2D ReadCapture(RenderTexture source)
    {
        var old=RenderTexture.active;
        var image=new Texture2D(Width,Height,TextureFormat.RGB24,false);
        image.name="Phone photograph";
        try
        {
            RenderTexture.active=source;
            image.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
            image.Apply(false,true);
        }
        finally{RenderTexture.active=old;}
        return image;
    }

    /// <summary>Add a narrative image once during this session, even if it later rolls out of the gallery.</summary>
    public bool AddScriptedPhoto(string id,Texture image)
    {
        if(string.IsNullOrEmpty(id)||image==null||scriptedIds.Contains(id))return false;
        if(image is RenderTexture frame&&frame.width==Width&&frame.height==Height)
        {
            AddCapture(frame,stamp:id=="n6.unknown.photograph"?"Unknown photo  ·  02:13 AM":null);
            if(id=="n6.unknown.photograph")unknownEvidencePhoto=PhotoAt(Count-1);
            scriptedIds.Add(id);
            return true;
        }
        var target=RenderTexture.GetTemporary(Width,Height,0,RenderTextureFormat.ARGB32);
        var before=RenderTexture.active;
        try
        {
            Graphics.Blit(image,target);
            AddCapture(target);
            scriptedIds.Add(id);
            return true;
        }
        finally
        {
            RenderTexture.active=before;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    void Append(Texture2D image)
    {
        if(photos.Count>=Capacity)
        {
            int index=photos.FindIndex(photo=>!evidence.ContainsKey(photo));
            if(index>=0)Remove(photos[index]);
        }
        photos.Add(image);
    }

    internal void RestoreEvidence(System.Func<string,bool> hasSignal)
    {
        for(int index=photos.Count-1;index>=0;index--)
            if(evidence.TryGetValue(photos[index],out var target)&&!hasSignal(target.Signal))
                Remove(photos[index]);
        if(!hasSignal("photo.evidence.n6.patrol"))
        {
            if(unknownEvidencePhoto!=null)Remove(unknownEvidencePhoto);
            unknownEvidencePhoto=null;
            scriptedIds.Remove("n6.unknown.photograph");
        }
    }

    internal sealed class RetryState : System.IDisposable
    {
        readonly PhonePhotoAlbum album;
        readonly List<Texture2D> photos;
        readonly Dictionary<Texture2D,MaintenancePhotography.Evidence> evidence;
        readonly Dictionary<Texture2D,string> stamps;
        readonly Dictionary<Texture2D,Texture2D> moving;
        readonly HashSet<string> scripted;
        readonly Texture2D unknown;
        bool released;

        internal RetryState(PhonePhotoAlbum album)
        {
            this.album=album;
            photos=new(album.photos);
            evidence=new(album.evidence);
            stamps=new(album.stamps);
            moving=new(album.movingPhotos);
            scripted=new(album.scriptedIds);
            unknown=album.unknownEvidencePhoto;
            foreach(var photo in photos)album.Retain(photo);
            foreach(var frame in moving.Values)album.Retain(frame);
        }

        internal void Restore()
        {
            if(released)return;
            album.Clear();
            album.photos.AddRange(photos);
            foreach(var pair in evidence)album.evidence.Add(pair.Key,pair.Value);
            foreach(var pair in stamps)album.stamps.Add(pair.Key,pair.Value);
            foreach(var pair in moving)album.movingPhotos.Add(pair.Key,pair.Value);
            album.scriptedIds.UnionWith(scripted);
            album.unknownEvidencePhoto=unknown;
        }

        public void Dispose()
        {
            if(released)return;
            released=true;
            foreach(var photo in photos)album.Release(photo);
            foreach(var frame in moving.Values)album.Release(frame);
        }
    }

    void Retain(Texture2D photo)
    {
        retryReferences.TryGetValue(photo,out int count);
        retryReferences[photo]=count+1;
    }

    void Release(Texture2D photo)
    {
        if(--retryReferences[photo]>0)return;
        retryReferences.Remove(photo);
        if(!photos.Contains(photo)&&!movingPhotos.ContainsValue(photo))DeleteIfUnpinned(photo);
    }

    void DeleteIfUnpinned(Texture2D photo)
    {
        if(photo!=null&&!retryReferences.ContainsKey(photo))Object.Destroy(photo);
    }

    void Remove(Texture2D photo)
    {
        evidence.Remove(photo);
        stamps.Remove(photo);
        if(movingPhotos.Remove(photo,out var moved))DeleteIfUnpinned(moved);
        photos.Remove(photo);
        DeleteIfUnpinned(photo);
    }

    public void Clear()
    {
        foreach(var photo in photos)DeleteIfUnpinned(photo);
        photos.Clear();
        evidence.Clear();
        stamps.Clear();
        foreach(var altered in movingPhotos.Values)DeleteIfUnpinned(altered);
        movingPhotos.Clear();
        scriptedIds.Clear();
        unknownEvidencePhoto=null;
    }
}
