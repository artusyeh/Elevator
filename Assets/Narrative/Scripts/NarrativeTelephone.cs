using UnityEngine;
public sealed class NarrativeTelephone : MonoBehaviour,IInteractionTarget
{
    public AudioSource ringSource;
    public NarrativeSequence conversation;
    public bool Ringing {get;private set;}
    internal const string CallbackSignal="n1.telephone.callback.available";
    internal System.Action ChapterAnswer;
    bool silentReceiver;
    float silentElapsed;
    string silentRetry;
    bool CanCallBack => StoryDirector.Active is { } story&&!story.FatalSequenceActive&&
        (story.state?.night==1&&story.CurrentId is "report" or "leave"&&story.Has(CallbackSignal)||
         story.state?.night==4&&story.Has("n4.call.done")&&!story.Has("n4.yuri.gone"));
    internal void StopRinging(){Ringing=false;if(ringSource!=null)ringSource.Stop();}
    public string InteractionPrompt=>silentReceiver?"Hang up":Ringing?"Answer Telephone":CanCallBack?"Call back unknown number":"Inspect Telephone";
    public float InteractionRange=>2.2f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&StoryDirector.Active!=null&&!StoryDirector.Active.Opening;
    public void Ring()
    {
        if(Ringing)return;
        Ringing=true;
        if(ringSource!=null){NarrativeSfx.RouteIfSpatial(ringSource);ringSource.Play();}
        StoryDirector.Active?.Publish(StoryEventKind.Signal,"telephone.ringing");
    }
    public void Interact(InteractionScanner source)
    {
        if(!CanInteract(source))return;
        if(silentReceiver){DisconnectSilentCall(false);return;}
        if(!Ringing&&CanCallBack)
        {
            var story=StoryDirector.Active;
            const string reason="Before returning the office call";
            var retry=story.CaptureHorrorCheckpoint("spawn.office",System.Array.Empty<string>(),reason)??
                story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),reason,new Vector3(-4.10f,.055f,4.03f),transform.position)??
                story.CaptureHorrorCheckpoint(null,System.Array.Empty<string>(),reason);
            OfficeInteractionAudio.Play(this,"Telephone Pickup",.6f);
            story.LethalViolation("O03",retry);
            return;
        }
        if(!Ringing){StoryDirector.Active.Publish(StoryEventKind.IncorrectInteraction,"desk.telephone","quiet");return;}
        Ringing=false;if(ringSource!=null)ringSource.Stop();
        OfficeInteractionAudio.Play(this,"Telephone Pickup",.6f);
        StoryDirector.Active.Publish(StoryEventKind.Interaction,"telephone.answered");
        StoryDirector.Signal("telephone.answered");
        if(ChapterAnswer!=null)ChapterAnswer();
        else if(StoryDirector.Active.state.night==1&&StoryDirector.Active.CurrentId=="telephone")
        {
            silentRetry=StoryDirector.Active.CaptureHorrorCheckpoint("spawn.office",System.Array.Empty<string>(),"Before the silent office call");
            silentReceiver=true;
            silentElapsed=0;
            StoryDirector.Active.PlayLegacyDialogue("Aki","Hello? Security office.",1.5f);
        }
        else StoryDirector.Active.TestSequence(conversation);
    }

    void Update()
    {
        if(!silentReceiver||GameShell.Paused||StoryDirector.Active==null||StoryDirector.Active.FatalSequenceActive)return;
        silentElapsed+=Time.deltaTime;
        var player=InteractionScanner.Active;
        if(silentElapsed>=4.4f||player!=null&&Vector3.Distance(transform.position,player.transform.position)>3.1f)
            DisconnectSilentCall(true);
    }

    void DisconnectSilentCall(bool late)
    {
        silentReceiver=false;
        OfficeInteractionAudio.Play(this,"Telephone Pickup",.6f);
        var story=StoryDirector.Active;
        if(late)story.ModerateViolation("O03",silentRetry);
        if(!story.FatalSequenceActive)story.Publish(StoryEventKind.SequenceCompleted,"silent-call");
    }
}
