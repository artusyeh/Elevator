using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class ChapterProgress
{
    public int version=1,currentNight=1,highestCompletedNight;
    public bool gameCompleted;
    public List<string> storyFlags=new List<string>();
    public List<PhoneStoryMessage> phoneHistory=new List<PhoneStoryMessage>();
}

public static class GameProgress
{
    static string PathName=>Path.Combine(Path.GetDirectoryName(StoryDirector.CheckpointPath),"Chapters.json");
    public static bool TryRead(out ChapterProgress progress)=>
        TryRead(PathName,out progress)||TryRead(PathName+".bak",out progress);

    static bool TryRead(string path,out ChapterProgress progress)
    {
        progress=null;
        try
        {
            if(!File.Exists(path))return false;
            string json=File.ReadAllText(path);
            if(!json.Contains("\"version\"")||!json.Contains("\"currentNight\""))return false;
            var save=JsonUtility.FromJson<ChapterProgress>(json);
            if(save==null||save.version!=1||save.currentNight<1||save.currentNight>7||
                save.highestCompletedNight<0||save.highestCompletedNight>7||
                save.currentNight!=Mathf.Min(7,save.highestCompletedNight+1)||save.gameCompleted!=(save.highestCompletedNight==7))return false;
            save.storyFlags??=new List<string>();
            save.phoneHistory??=new List<PhoneStoryMessage>();
            progress=save;
            return true;
        }
        catch(Exception error) when(error is IOException||error is UnauthorizedAccessException||error is ArgumentException)
        {return false;}
    }
    public static bool NewGame()=>Write(new ChapterProgress());
    public static bool Finish(int night,IEnumerable<string> flags,IEnumerable<PhoneStoryMessage> messages=null)
    {
        if(!TryRead(out var progress))progress=new ChapterProgress();
        if(night!=progress.currentNight)return false;
        progress.highestCompletedNight=night;
        progress.currentNight=Mathf.Min(night+1,7);
        progress.gameCompleted=night==7;
        foreach(var flag in flags)if(!progress.storyFlags.Contains(flag))progress.storyFlags.Add(flag);
        if(messages!=null)progress.phoneHistory=new List<PhoneStoryMessage>(messages);
        return Write(progress);
    }
    static bool Write(ChapterProgress progress)
    {
        try
        {
            string path=PathName;
            WriteAtomic(path,JsonUtility.ToJson(progress,true),TryRead(path,out _)?path+".bak":null);
            return true;
        }
        catch(Exception error) when(error is IOException||error is UnauthorizedAccessException)
        {
            Debug.LogWarning("Chapter progress could not be saved. "+error.Message);
            return false;
        }
    }
    internal static void WriteAtomic(string path,string json,string backup=null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary=path+".tmp";
        using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            using(var writer=new StreamWriter(stream,System.Text.Encoding.UTF8,4096,true))
            {
                writer.Write(json);
                writer.Flush();
            }
            stream.Flush(true);
        }
        if(File.Exists(path))File.Replace(temporary,path,backup);
        else File.Move(temporary,path);
    }
}
