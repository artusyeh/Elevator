using UnityEngine;
public sealed class NarrativeTelephone : MonoBehaviour,IInteractionTarget
{
    public AudioSource ringSource;
    public NarrativeSequence conversation;
    public bool Ringing {get;private set;}
    internal System.Action ChapterAnswer;
    internal void StopRinging(){Ringing=false;if(ringSource!=null)ringSource.Stop();}
    public string InteractionPrompt=>Ringing?"Answer Telephone":"Inspect Telephone";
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
        if(!Ringing){StoryDirector.Active.Publish(StoryEventKind.IncorrectInteraction,"desk.telephone","quiet");return;}
        Ringing=false;if(ringSource!=null)ringSource.Stop();
        OfficeInteractionAudio.Play(this,"Telephone Pickup",.6f);
        StoryDirector.Active.Publish(StoryEventKind.Interaction,"telephone.answered");
        StoryDirector.Signal("telephone.answered");
        if(ChapterAnswer!=null)ChapterAnswer();
        else StoryDirector.Active.TestSequence(conversation);
    }
}
