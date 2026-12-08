using System;
using UnityEngine;

public enum HorrorRuleTest
{
    TurnFromStart, MoveBackwards, MoveTooFast, EnterArea, OpenDoor, UsePhone,
    SwitchCctv, ZoomCctv, Interact, RemoveProtection,
    DialogueResponse, DialogueContinued, DialogueSilence, DialogueLeft, ApproachCharacter, LeaveCharacter, MoveTooSlow
}

public enum HorrorPenalty { Minor, Moderate, Major, Fatal }
public enum HorrorSensoryStyle { Breath, Tinnitus, Footsteps, Distortion, PeripheralShadow }

[Serializable] public sealed class HorrorRule
{
    public string id;
    public HorrorRuleTest test;
    [Tooltip("Binding, monitor ID, room number, or removal signal. Leave empty to match any target.")]
    public string target;
    [Tooltip("Optional response ID. Leave blank to match any answer in the targeted dialogue.")]
    public string response;
    [Tooltip("Degrees for turning, metres per second for movement, or metres for character proximity.")]
    [Min(0)] public float threshold = 110;
    [Min(0)] public float holdSeconds;
    [Min(0)] public float graceSeconds;
    public HorrorPenalty penalty;
    [Tooltip("Use -1 for the default consequence strength.")]
    [Range(-1,100)] public float corruption = -1;
    [Tooltip("Optional death sequence ID for a lethal result, for example C01.")]
    public string deathVariant;
    [Tooltip("Zero applies once. Positive values allow another violation after this cooldown and a new action.")]
    [Min(0)] public float repeatAfter;
    public HorrorSensoryStyle effect;
    [Range(0,1)] public float intensity = .35f;
    [Min(0)] public float effectSeconds = 1.4f;
    public NarrativeAction[] onSuccess = Array.Empty<NarrativeAction>();
    public NarrativeAction[] onViolation = Array.Empty<NarrativeAction>();
    [Tooltip("Optional phone clock override for a Use Phone violation.")]
    public string phoneTime;
    public bool freezePhoneUntilEnd;
    [Tooltip("Optional response prompt during which holding up the phone violates this rule.")]
    public string phoneChoiceDialogue;
    public NarrativeAction[] onPhoneLowered = Array.Empty<NarrativeAction>();
}

[Serializable] public sealed class HorrorEncounter
{
    public string id;
    [Range(1,7)] public int night = 1;
    public string startArea, step, previousEncounter, safeSpawn;
    [Tooltip("Bindings for additional objects, room entrances, gates or doors to restore on retry.")]
    public string[] restoreBindings = Array.Empty<string>();
    [Min(0)] public int completedJobs;
    public bool essential, requireElevator, requireNpcFree;
    public bool requireFreeHands = true;
    [Tooltip("Empty target means auto-start when the other requirements are met.")]
    public StoryCondition trigger;
    public StoryCondition completion;
    [Tooltip("Allow completion only through the configured story event.")]
    public bool requireAuthoredEnding;
    [Tooltip("On retry, wait for the authored gameplay trigger to happen again.")]
    public bool retryOnTrigger;
    [Min(0)] public float minimumForwardDistance;
    public bool followingFootsteps;
    public bool footstepsAheadOnReturn;
    [Min(1)] public float duration = 10;
    public HorrorRule[] rules = Array.Empty<HorrorRule>();
    public NarrativeAction[] introduction = Array.Empty<NarrativeAction>();
    public NarrativeAction[] ending = Array.Empty<NarrativeAction>();
    public bool openingCue;
    public HorrorSensoryStyle openingEffect;
    public float deathIntroSeconds = .7f;
    public AudioClip deathIntro;
    public NarrativeAction[] deathOpeningActions = Array.Empty<NarrativeAction>();
}

[Serializable] public sealed class CorruptionBand
{
    [Range(0,99)] public int minimum;
    public Vector2 interval = new Vector2(12,25);
    [Range(0,1)] public float intensity = .25f;
    [Min(.1f)] public float seconds = 1.8f;
    public HorrorSensoryStyle[] effects = { HorrorSensoryStyle.Breath };
}

[Serializable] public sealed class OfficeRecovery
{
    public string area = "office.zone";
    public string[] steps = { "work", "return", "returnkey", "telephone", "report" };
    public string unsafeSignal;
    [Min(0)] public float pointsPerMinute = 6;
}

[CreateAssetMenu(menuName="Narrative/Horror Encounter Profile")]
public sealed class HorrorProfile : ScriptableObject
{
    public HorrorEncounter[] encounters = Array.Empty<HorrorEncounter>();
    public OfficeRecovery recovery = new OfficeRecovery();
    public AudioClip breathing;
    public AudioClip distantVocalization;
    [Range(0,100)] public float minorCorruption = 25;
    [Range(0,100)] public float moderateCorruption = 60;
    public DeathVariant[] deathOverrides = Array.Empty<DeathVariant>();
    [Range(8,10)] public float deathSeconds = 9;
    [Tooltip("Normalized time window for the camera collapse after the encounter-specific introduction.")]
    public Vector2 collapseWindow = new Vector2(.14f,.58f);
    [Tooltip("Normalized time window for the final darkness.")]
    public Vector2 darknessWindow = new Vector2(.84f,.995f);
    public CorruptionBand[] bands = {
        new CorruptionBand { minimum=30, interval=new Vector2(18,32), intensity=.24f,
            effects=new[] { HorrorSensoryStyle.Breath,HorrorSensoryStyle.Tinnitus } },
        new CorruptionBand { minimum=60, interval=new Vector2(12,24), intensity=.48f,
            effects=new[] { HorrorSensoryStyle.Footsteps,HorrorSensoryStyle.PeripheralShadow } },
        new CorruptionBand { minimum=80, interval=new Vector2(8,16), intensity=.68f, seconds=2.6f,
            effects=new[] { HorrorSensoryStyle.PeripheralShadow,HorrorSensoryStyle.Breath,HorrorSensoryStyle.Footsteps } }
    };
}
