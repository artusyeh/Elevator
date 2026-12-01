using UnityEngine;

public sealed class RadioControl : MonoBehaviour,IInteractionTarget
{
    public enum Action { Power, Tune, Volume }
    public OfficeRadio radio;
    public Action control;
    public float InteractionRange=>2.1f;
    public string InteractionPrompt=>control switch
    {
        Action.Power=>radio.IsOn?"Turn radio off":"Turn radio on",
        Action.Tune=>"Tune radio · "+radio.StationLabel,
        _=>"Radio volume · "+radio.Volume+"/4"
    };
    public bool CanInteract(InteractionScanner scanner)=>radio!=null&&StoryDirector.Active?.state!=null;
    public void Interact(InteractionScanner scanner)=>radio.Operate(control);
}
