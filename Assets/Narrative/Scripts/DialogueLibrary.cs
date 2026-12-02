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
public sealed class DialogueResponse
{
    public string id;
    public string label;
    [Tooltip("Publish a continuation event after the player chooses to press the conversation further.")]
    public bool continues;
    public DialogueLine[] lines = Array.Empty<DialogueLine>();
}

[Serializable]
public sealed class DialogueResponsePrompt
{
    [Tooltip("Time before silence is resolved. Zero lets the player wait or walk away.")]
    [Min(0)] public float seconds;
    public DialogueResponse[] choices = Array.Empty<DialogueResponse>();
    public DialogueLine[] onSilence = Array.Empty<DialogueLine>();
    public DialogueLine[] ending = Array.Empty<DialogueLine>();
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
    public DialogueResponsePrompt response;
    [Tooltip("Optional distance from the speaker at which the conversation ends. Zero disables it.")]
    [Min(0)] public float leaveDistance;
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
