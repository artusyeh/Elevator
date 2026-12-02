using System;
using UnityEngine;

internal sealed class NightTwoInteraction : MonoBehaviour, IInteractionTarget
{
    internal Func<bool> Available;
    internal Action Action;
    internal BoxCollider Hitbox;
    internal string Prompt;
    public string InteractionPrompt=>Prompt;
    public float InteractionRange=>2.35f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&(Available?.Invoke()??true);
    public void Interact(InteractionScanner source){if(CanInteract(source))Action?.Invoke();}
    void Update(){if(Hitbox!=null)Hitbox.enabled=CanInteract(InteractionScanner.Active);}
}
