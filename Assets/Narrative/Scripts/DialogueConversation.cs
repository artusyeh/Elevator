using UnityEngine;
using UnityEngine.Events;

// Put this on a physical NPC or connect Play to a UnityEvent on another scene component.
public sealed class DialogueConversation : MonoBehaviour, IInteractionTarget
{
    public string dialogueId;
    public string prompt = "Talk";
    [Min(.1f)] public float range = 2.2f;
    public UnityEvent onFinished = new UnityEvent();
    public string InteractionPrompt => prompt;
    public float InteractionRange => range;
    public bool CanInteract(InteractionScanner scanner) =>
        isActiveAndEnabled && StoryDirector.Active != null && StoryDirector.Active.Running &&
        !StoryDirector.Active.Opening && StoryDirector.Active.CanStartDialogue(dialogueId);
    public void Interact(InteractionScanner scanner) => Play();
    public void Play() => StoryDirector.Active?.PlayDialogue(dialogueId, onFinished.Invoke);
}
