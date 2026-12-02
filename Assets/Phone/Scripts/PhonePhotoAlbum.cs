using System.Collections.Generic;
using UnityEngine;

/// <summary>Bounded, in-memory camera roll. The story session owns the textures.</summary>
public sealed class PhonePhotoAlbum
{
    public const int Width=480;
    public const int Height=640;
    public const int Capacity=12;

    readonly List<Texture2D> photos=new();
    readonly HashSet<string> scriptedIds=new();
    public int Count=>photos.Count;
    public Texture2D PhotoAt(int index)=>index>=0&&index<photos.Count?photos[index]:null;

    internal void AddCapture(RenderTexture source)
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
        Append(image);
    }

    /// <summary>Add a narrative image once during this session, even if it later rolls out of the gallery.</summary>
    public bool AddScriptedPhoto(string id,Texture image)
    {
        if(string.IsNullOrEmpty(id)||image==null||scriptedIds.Contains(id))return false;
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
        if(photos.Count==Capacity)
        {
            Object.Destroy(photos[0]);
            photos.RemoveAt(0);
        }
        photos.Add(image);
    }

    public void Clear()
    {
        foreach(var photo in photos)if(photo!=null)Object.Destroy(photo);
        photos.Clear();
        scriptedIds.Clear();
    }
}
