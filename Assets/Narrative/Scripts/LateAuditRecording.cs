#if UNITY_EDITOR
using System.Collections;
using System.Collections.Concurrent;
using Unity.Collections;
using UnityEditor.Media;
using UnityEngine;

// Opt-in editor evidence capture. Uses wall-clock timestamps, never changes simulation speed.
public sealed class LateAuditRecording : MonoBehaviour
{
    MediaEncoder encoder;
    RenderTexture screen,small;
    Texture2D frame;
    double started,nextFrame;
    LateAuditAudioTap audioTap;
    readonly ConcurrentQueue<float[]> audioBlocks=new();
    int audioRate;
    long audioFrames;
    public static void Begin(string path)
    {
        if(string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("ELEVATOR_EDITOR_CHECKPOINT_DIRECTORY")))return;
        Finish();
        var root=new GameObject("Isolated gameplay recording");
        DontDestroyOnLoad(root);
        var recorder=root.AddComponent<LateAuditRecording>();
        recorder.audioRate=AudioSettings.outputSampleRate;
        recorder.encoder=new MediaEncoder(path,new VideoTrackAttributes{
            width=1280,height=720,frameRate=new MediaRational(15),includeAlpha=false},
            new AudioTrackAttributes{sampleRate=new MediaRational(recorder.audioRate),channelCount=2,language="en"});
        recorder.started=Time.realtimeSinceStartupAsDouble;
        recorder.small=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32);
        recorder.frame=new Texture2D(1280,720,TextureFormat.RGBA32,false);
        recorder.StartCoroutine(recorder.Capture());
    }
    void Update()
    {
        if(encoder==null)return;
        if(audioTap==null)
        {
            var listener=FindFirstObjectByType<AudioListener>();
            if(listener!=null)
            {
                // Fill scene-loading gaps with silence; never drive the audio engine
                // or alter its clock to produce a recording.
                long missing=(long)((Time.realtimeSinceStartupAsDouble-started)*audioRate)-audioFrames;
                while(missing>0)
                {
                    int count=(int)System.Math.Min(missing,4096);
                    WriteAudio(new float[count*2]);missing-=count;
                }
                audioTap=listener.gameObject.AddComponent<LateAuditAudioTap>();
                audioTap.Output=audioBlocks;
            }
        }
        while(audioBlocks.TryDequeue(out var samples))WriteAudio(samples);
    }
    void WriteAudio(float[] samples)
    {
        using var data=new NativeArray<float>(samples,Allocator.Temp);
        encoder.AddSamples(data);audioFrames+=samples.Length/2;
    }
    public static void Finish()
    {
        foreach(var recorder in FindObjectsByType<LateAuditRecording>(FindObjectsSortMode.None))
        {recorder.Close();Destroy(recorder.gameObject);}
    }
    IEnumerator Capture()
    {
        var end=new WaitForEndOfFrame();
        while(encoder!=null)
        {
            yield return end;
            double now=Time.realtimeSinceStartupAsDouble-started;
            if(now<nextFrame)continue;
            nextFrame=now+1.0/15;
            if(screen==null||screen.width!=Screen.width||screen.height!=Screen.height)
            {
                if(screen!=null){screen.Release();Destroy(screen);}
                screen=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32);
            }
            var previous=RenderTexture.active;
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                Graphics.Blit(screen,small,new Vector2(1,-1),new Vector2(0,1));
                RenderTexture.active=small;
                frame.ReadPixels(new Rect(0,0,1280,720),0,0,false);frame.Apply(false);
            }
            finally { RenderTexture.active=previous; }
            encoder.AddFrame(frame,new MediaTime((long)(now*1000),1000,1));
        }
    }
    void Close()
    {
        StopAllCoroutines();
        if(audioTap!=null){audioTap.Output=null;Destroy(audioTap);audioTap=null;}
        if(encoder!=null)while(audioBlocks.TryDequeue(out var samples))WriteAudio(samples);
        encoder?.Dispose();encoder=null;
        if(screen!=null){screen.Release();Destroy(screen);}
        if(small!=null){small.Release();Destroy(small);}
        if(frame!=null)Destroy(frame);
    }
    void OnDisable()=>Close();
}

// Reads the listener mix without changing it. The audio thread only copies data;
// MediaEncoder and all Unity object operations remain on the main thread.
public sealed class LateAuditAudioTap : MonoBehaviour
{
    internal ConcurrentQueue<float[]> Output;
    void OnAudioFilterRead(float[] data,int channels)
    {
        var output=Output;
        if(output==null||channels<=0)return;
        var stereo=new float[data.Length/channels*2];
        for(int i=0;i<stereo.Length/2;i++)
        {stereo[i*2]=data[i*channels];stereo[i*2+1]=data[i*channels+System.Math.Min(1,channels-1)];}
        output.Enqueue(stereo);
    }
}
#endif
