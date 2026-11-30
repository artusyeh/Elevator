using System;
using UnityEngine;

public enum DialogueCategory { Context, Reminder, Narrative, Reaction }

[Flags]
public enum DialogueControls { None = 0, Movement = 1, Look = 2, Interaction = 4 }

[Serializable]
public sealed class DialogueLine
{
    public string speaker;
    [TextArea(2, 4)] public string text;
    [Tooltip("Seconds on screen. Zero sizes the duration to the text or voice clip.")]
    [Min(0)] public float seconds;
    [Min(0)] public float pauseAfter;
    public AudioClip voice;
}

[Serializable]
public sealed class DialogueEntry
{
    public string id;
    public DialogueCategory category;
    [Tooltip("Higher values play first. Mandatory sequences finish once started.")]
    public int priority;
    [Tooltip("Keep this sequence until it plays and allow narrative actions to wait for it.")]
    public bool mandatory;
    public bool oneTime;
    public DialogueControls restrict;
    public DialogueLine[] lines = Array.Empty<DialogueLine>();
}

[Serializable]
public sealed class DialogueRoute
{
    [Tooltip("Matches an existing Story Director event. Blank Target or Value matches any.")]
    public StoryCondition trigger;
    [Tooltip("Leave blank to accept this event at any step.")]
    public string step;
    public string dialogueId;
}

[CreateAssetMenu(menuName = "Narrative/Dialogue Library")]
public sealed class DialogueLibrary : ScriptableObject
{
    public DialogueEntry[] entries = Array.Empty<DialogueEntry>();
    public DialogueRoute[] routes = Array.Empty<DialogueRoute>();

    public DialogueEntry Find(string id) =>
        Array.Find(entries, entry => entry != null && entry.id == id);
}
