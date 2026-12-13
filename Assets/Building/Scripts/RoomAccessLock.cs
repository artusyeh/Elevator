using System.Linq;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RoomAccessLock : MonoBehaviour,IInteractionTarget
{
    public string roomNumber;
    public string requiredKeyId;
    public bool locked=true;
    [Tooltip("Assign the operable entrance when this room's interior is built.")]
    public StairAccessDoor entrance;
    public Transform foldingGate;
    public RoomGateLatch gate;
    NightTwoInteraction[] chapterKnocks;
    System.Func<string> knockFeedback;
    float gateAmount;
    bool foldingWasOpen;
    string ResidentDialogue=>"resident.knock."+roomNumber;
    bool CanKnock=>locked&&(entrance==null||!entrance.open)&&StoryDirector.Active?.CanStartDialogue(ResidentDialogue)==true;
    public string InteractionPrompt=>CanKnock?"Knock":gate!=null&&!gate.open&&(entrance==null||!entrance.open)?"Open Gate First":locked?(BuildingKeys.Has(requiredKeyId)?"Unlock Door ":"Locked Door ")+roomNumber:entrance!=null?entrance.InteractionPrompt+" Door":"Unlocked "+roomNumber;
    public float InteractionRange=>2.2f;
    internal Renderer GateLockRenderer() => gate?.leaf?.GetComponentsInChildren<Renderer>()
        .FirstOrDefault(renderer=>renderer.name=="Gate Lock");
    internal bool CanKnockOnDoor=>chapterKnocks!=null||entrance==null||!entrance.open||gate!=null&&!gate.open;
    internal void BindKnock(params NightTwoInteraction[] interactions)=>chapterKnocks=interactions;
    internal void SetKnockFeedback(System.Func<string> feedback)=>knockFeedback=feedback;
    internal void Knock(InteractionScanner source)
    {
        if(chapterKnocks!=null)
        {
            bool bound=false;
            foreach(var interaction in chapterKnocks)
            {
                if(interaction==null)continue;
                bound=true;
                if(!interaction.CanInteract(source))continue;
                interaction.Interact(source);
                return;
            }
            if(bound)
            {
                StoryDirector.Active?.Presentation.Notify(knockFeedback?.Invoke()??"No answer. Try again later.");
                return;
            }
        }
        if(CanKnock)StoryDirector.Active.PlayConversation(ResidentDialogue,transform);
    }
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&(locked||entrance!=null);
    public void Interact(InteractionScanner source)
    {
        if(CanKnock&&StoryDirector.Active.PlayConversation(ResidentDialogue,transform))return;
        if(gate!=null&&!gate.open&&(entrance==null||!entrance.open)){StoryDirector.DoorInteraction(this,null,"gate",roomNumber);return;}
        if(locked){if(!BuildingKeys.Has(requiredKeyId)){StoryDirector.DoorInteraction(this,null,"key",roomNumber);return;}locked=false;if(entrance!=null)entrance.SetLocked(false);}
        if(entrance!=null)entrance.Interact(source);
    }
    void Update()
    {
        if(gate!=null||foldingGate==null||entrance==null)return;
        bool opening=entrance.open&&!entrance.locked;
        if(opening&&!foldingWasOpen)DoorInteractionAudio.Play(foldingGate,DoorSound.GateOpen);
        foldingWasOpen=opening;
        float previousGap=gateAmount;
        gateAmount=Mathf.MoveTowards(gateAmount,entrance.open&&!entrance.locked?1:0,Time.deltaTime*1.5f);
        foldingGate.localScale=new Vector3(Mathf.Lerp(1,.10f,gateAmount),1,1);
        if(!opening)DoorInteractionAudio.PlayOnClosed(foldingGate,previousGap,gateAmount);
    }
}
