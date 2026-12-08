using UnityEngine;
public sealed class NarrativeTelephone : MonoBehaviour,IInteractionTarget
{
    public AudioSource ringSource;
    public NarrativeSequence conversation;
    public bool Ringing {get;private set;}
    internal const string CallbackSignal="n1.telephone.callback.available";
    internal System.Action ChapterAnswer;
    bool CanCallBack => StoryDirector.Active is { } story && story.state?.night==1&&
        story.CurrentId is "report" or "leave"&&story.Has(CallbackSignal)&&!story.FatalSequenceActive;
    internal void StopRinging(){Ringing=false;if(ringSource!=null)ringSource.Stop();}
    public string InteractionPrompt=>Ringing?"Answer Telephone":CanCallBack?"Call back unknown number":"Inspect Telephone";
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
        else StoryDirector.Active.TestSequence(conversation);
    }
}
