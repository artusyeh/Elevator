using UnityEngine;

public sealed class ProtectiveObject : MonoBehaviour,IInteractionTarget
{
    [Tooltip("Stable ID used by a RemoveProtection rule.")]
    public string bindingId;
    public string InteractionPrompt=>"Remove protection";
    public float InteractionRange=>1.8f;
    public bool CanInteract(InteractionScanner scanner)=>isActiveAndEnabled&&!string.IsNullOrEmpty(bindingId);

    public void Interact(InteractionScanner scanner)
    {
        if(!CanInteract(scanner))return;
        gameObject.SetActive(false);
        StoryDirector.ProtectionRemoved(bindingId);
    }
}
