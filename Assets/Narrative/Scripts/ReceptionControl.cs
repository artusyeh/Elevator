using UnityEngine;

public sealed class ReceptionControl : MonoBehaviour,IInteractionTarget
{
    public OfficeDeskDuty duty;
    public bool visitorSide;
    public string InteractionPrompt => visitorSide?"Ring reception bell":
        duty.Waiting?.RequiresSignIn==true?"Speak to visitor":"Speak to resident";
    public float InteractionRange => visitorSide?1.5f:2.45f;

    public bool CanInteract(InteractionScanner scanner) =>
        duty!=null&&(visitorSide||duty.CanAnswer);

    public void Interact(InteractionScanner scanner)
    {
        if(visitorSide)duty.Ring();
        else duty.Answer();
    }
}
