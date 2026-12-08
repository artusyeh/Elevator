using System;
using UnityEngine;

internal sealed class NightTwoInteraction : MonoBehaviour, IInteractionTarget
{
    internal Func<bool> Available;
    internal Action Action;
    internal BoxCollider Hitbox;
    internal string Prompt;
    internal Func<string> ContextPrompt;
    public string InteractionPrompt=>ContextPrompt?.Invoke()??Prompt;
    public float InteractionRange=>2.35f;
    public bool CanInteract(InteractionScanner source)=>isActiveAndEnabled&&(Available?.Invoke()??true);
    public void Interact(InteractionScanner source){if(CanInteract(source))Action?.Invoke();}
    void Awake()
    {
        Hitbox=GetComponent<BoxCollider>();
        if(Hitbox!=null)Hitbox.isTrigger=true;
    }
    void Update(){if(Hitbox!=null)Hitbox.enabled=CanInteract(InteractionScanner.Active);}
}
