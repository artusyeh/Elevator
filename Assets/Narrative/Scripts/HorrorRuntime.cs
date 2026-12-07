using System;
using UnityEngine;

internal sealed class HorrorRuntime
{
    readonly StoryDirector story;
    readonly HorrorEffects effects;
    HorrorEncounter active;
    HorrorProfile preview;
    NightState boundState;
    RuleProgress[] rules;
    Vector3 startForward, lastPosition;
    float elapsed, cueAt;
    float forwardDistance;
    string checkpoint;
    string pendingRetry;
    Action cleanup;
    PhoneApplications affectedPhone;
    HorrorRule phoneRule;
    public bool Active => active != null;
    public bool Essential => active?.essential == true;
    public bool Dying { get; private set; }

    sealed class RuleProgress
    {
        public HorrorRule rule;
        public int count;
        public float next;
        public bool held;
        public bool nearCharacter;
    }

    internal string ActiveId => active?.id;
    HorrorProfile Profile => preview != null ? preview : story.definition?.horror;
    internal HorrorRuntime(StoryDirector story)
    {
        this.story = story;
        effects = story.gameObject.AddComponent<HorrorEffects>();
    }

    public void Reset()
    {
        EndPresentation();
        active = null;
        preview = null;
        checkpoint = null;
        pendingRetry = null;
        rules = null;
        boundState = null;
        Dying = false;
        effects.ResetEffects();
    }

    internal static float DefaultPenalty(HorrorPenalty penalty) => penalty switch {
        HorrorPenalty.Minor => 8, HorrorPenalty.Moderate => 18, HorrorPenalty.Major => 30, _ => 100
    };

    public bool TryPreview(HorrorProfile profile, string id, Action onEnd)
    {
        if (profile == null || Active || Dying) return false;
        var encounter = Array.Find(profile.encounters, item => item.id == id);
        if (encounter == null || !CanStart(encounter, true)) return false;
        preview = profile;
        if (!Activate(encounter)) return false;
        cleanup = onEnd;
        return true;
    }
    public void SetPreview(HorrorProfile profile)
    {
        if(!Active&&!Dying)preview=profile;
    }

    bool CanStart(HorrorEncounter entry, bool manual = false)
    {
        var scanner = InteractionScanner.Active;
        var state = story.state;
        if (entry == null || string.IsNullOrWhiteSpace(entry.id) || scanner == null || !story.HorrorWindowAvailable ||
            Dying || Active || (!manual && story.Has("horror.complete." + entry.id)) || entry.night != state.night ||
            (!string.IsNullOrEmpty(entry.step) && entry.step != story.CurrentId) ||
            (!string.IsNullOrEmpty(entry.startArea) && !story.IsInArea(entry.startArea)) ||
            (!string.IsNullOrEmpty(entry.previousEncounter) && !story.Has("horror.complete." + entry.previousEncounter)) ||
            (entry.completedJobs > 0 && story.FinishedWorkCount < entry.completedJobs) ||
            (entry.requireFreeHands && (scanner.documentOpen || scanner.phoneOpen || scanner.cutscenePlaying || scanner.menuOpen)))
            return false;
        if (entry.requireElevator)
        {
            var lift = story.Binding("lift")?.elevator;
            if (lift == null || !lift.CanStartUnattendedTrip() || lift.GetComponent<ElevatorPassengerService>()?.HasTrips == true)
                return false;
        }
        return !entry.requireNpcFree || UnityEngine.Object.FindFirstObjectByType<DeskNpcEncounter>()?.Current == null;
    }

    bool Activate(HorrorEncounter entry)
    {
        var scanner = InteractionScanner.Active;
        if (boundState != story.state) { boundState = story.state; cueAt = -1; }
        checkpoint = story.CaptureHorrorCheckpoint(entry.safeSpawn,entry.restoreBindings);
        if (string.IsNullOrEmpty(checkpoint)) return false;
        pendingRetry = null;
        active = entry;
        elapsed = 0;
        forwardDistance = 0;
        startForward = Vector3.ProjectOnPlane(scanner.eyes.transform.forward, Vector3.up).normalized;
        if (startForward == Vector3.zero) startForward = scanner.transform.forward;
        lastPosition = scanner.transform.position;
        rules = Array.ConvertAll(entry.rules, item => new RuleProgress { rule = item });
        foreach(var item in rules)
            if(item.rule!=null && item.rule.test is HorrorRuleTest.ApproachCharacter or HorrorRuleTest.LeaveCharacter)
                TryCharacterProximity(item.rule,scanner.transform.position,out item.nearCharacter);
        if(entry.id is "n3.infant" or "n4.candle")effects.StopPulse();
        story.Run(entry.introduction);
        if(entry.followingFootsteps) effects.BeginFollowing(scanner);
        if(entry.openingCue)effects.Pulse(entry.openingEffect,.55f,2.6f,Profile.breathing);
        return true;
    }

    static bool HasTrigger(HorrorEncounter entry) => entry.trigger != null && !string.IsNullOrEmpty(entry.trigger.target);

    public void Observe(StoryEventKind kind, string target, string value)
    {
        if (Dying || Profile == null) return;
        if (active == null)
        {
            foreach (var entry in Profile.encounters)
                if (entry != null && HasTrigger(entry) && entry.trigger.Matches(kind, target, value) && CanStart(entry))
                {
                    Activate(entry);
                    return;
                }
            return;
        }
        if (active.completion?.Matches(kind,target,value)==true)
        {
            Complete();
            return;
        }
        bool dialogueAction=kind is StoryEventKind.DialogueResponse or StoryEventKind.DialogueContinued or
            StoryEventKind.DialogueSilence or StoryEventKind.DialogueLeft;
        if(story.HorrorEffectsSuspended && !dialogueAction && kind!=StoryEventKind.AreaEntered)return;
        foreach (var item in rules)
        {
            if (item.rule == null || (!string.IsNullOrEmpty(item.rule.target) && item.rule.target != target)) continue;
            bool applies = item.rule.test switch {
                HorrorRuleTest.EnterArea => kind == StoryEventKind.AreaEntered,
                HorrorRuleTest.OpenDoor => kind == StoryEventKind.DoorOpened,
                HorrorRuleTest.SwitchCctv => kind == StoryEventKind.CctvSwitched,
                HorrorRuleTest.ZoomCctv => kind == StoryEventKind.CctvZoomed,
                HorrorRuleTest.Interact => kind == StoryEventKind.Interaction,
                HorrorRuleTest.RemoveProtection => kind == StoryEventKind.ProtectionRemoved,
                HorrorRuleTest.DialogueResponse => kind==StoryEventKind.DialogueResponse && MatchesResponse(item.rule,value),
                HorrorRuleTest.DialogueContinued => kind==StoryEventKind.DialogueContinued && MatchesResponse(item.rule,value),
                HorrorRuleTest.DialogueSilence => kind==StoryEventKind.DialogueSilence,
                HorrorRuleTest.DialogueLeft => kind==StoryEventKind.DialogueLeft,
                _ => false
            };
            if (applies) Violate(item);
            if (Dying) break;
        }
    }

    public void LeaveScene()
    {
        if(active!=null&&!story.Has("horror.complete."+active.id))
            story.state.signals.Add("horror.complete."+active.id);
        Reset();
    }

    public void Tick(float dt)
    {
        var profile = Profile;
        if (profile==null || Dying) return;
        if(!story.Running || story.Opening || GameTransitions.Busy || GameShell.Paused)
        {
            effects.UpdateSuspension(true);
            effects.SuspendFollowing(true);
            return;
        }
        var scanner = InteractionScanner.Active;
        if (scanner == null || scanner.eyes == null || dt <= 0) return;
        if (boundState != story.state) { boundState = story.state; cueAt = -1; }

        if (active == null)
        {
            foreach (var entry in profile.encounters)
                if (entry != null && (entry.id==pendingRetry&&!entry.retryOnTrigger || !HasTrigger(entry)) && CanStart(entry)) { Activate(entry); break; }
        }
        if (active != null)
        {
            var position = scanner.transform.position;
            var movement = Vector3.ProjectOnPlane(position - lastPosition,Vector3.up);
            lastPosition = position;
            if (affectedPhone != null && phoneRule!=null && !scanner.phoneOpen)
            {
                var lowered=phoneRule;
                if(lowered.freezePhoneUntilEnd)phoneRule=null;
                else RestorePhone();
                story.Run(lowered.onPhoneLowered);
            }
            effects.SuspendFollowing(story.HorrorEffectsSuspended);
            if (!story.HorrorEffectsSuspended)
            {
                elapsed += dt;
                var velocity = movement.sqrMagnitude < 1 ? movement / dt : Vector3.zero;
                var forward=Vector3.ProjectOnPlane(scanner.eyes.transform.forward,Vector3.up).normalized;
                forwardDistance=Mathf.Max(0,forwardDistance+Vector3.Dot(velocity,forward)*dt);
                if (active.followingFootsteps)
                    effects.TickFollowing(scanner,velocity,forwardDistance,dt);
                foreach (var item in rules)
                {
                    var rule = item.rule;
                    if (rule == null) continue;
                    if(rule.test is HorrorRuleTest.ApproachCharacter or HorrorRuleTest.LeaveCharacter)
                    {
                        if(!TryCharacterProximity(rule,position,out bool near))continue;
                        bool crossed=near!=item.nearCharacter && (rule.test==HorrorRuleTest.ApproachCharacter)==near;
                        item.nearCharacter=near;
                        if(crossed)Violate(item);
                        if(Dying)return;
                        continue;
                    }
                    bool held = rule.test switch {
                        HorrorRuleTest.TurnFromStart => Vector3.Angle(startForward,
                            Vector3.ProjectOnPlane(scanner.eyes.transform.forward,Vector3.up)) >= rule.threshold,
                        HorrorRuleTest.MoveBackwards => Vector3.Dot(velocity,startForward) < -rule.threshold,
                        HorrorRuleTest.MoveTooFast => velocity.magnitude > rule.threshold,
                        HorrorRuleTest.UsePhone => scanner.phoneOpen&&(string.IsNullOrEmpty(rule.phoneChoiceDialogue)||
                            story.Dialogue.CurrentId==rule.phoneChoiceDialogue&&story.Dialogue.HasChoices),
                        _ => false
                    };
                    if (held && !item.held) Violate(item);
                    item.held = held;
                    if (Dying) return;
                }
                if (!active.requireAuthoredEnding && elapsed>=active.duration &&
                    forwardDistance>=active.minimumForwardDistance) Complete();
            }
        }
        if (Dying) return;
        bool suspended = story.HorrorEffectsSuspended;
        effects.UpdateSuspension(suspended);
        if (suspended) return;
        if (story.state.corruption >= 100)
        {
            if (string.IsNullOrEmpty(checkpoint)) checkpoint = story.CaptureHorrorCheckpoint(null,Array.Empty<string>());
            Die();
            return;
        }
        if (active != null) return;
        var office = profile.recovery;
        if (office != null && story.state.corruption > 0 && office.pointsPerMinute > 0 &&
            (office.steps.Length == 0 || Array.IndexOf(office.steps,story.CurrentId) >= 0) &&
            !story.Has(office.unsafeSignal) && story.IsInArea(office.area))
        {
            story.state.corruption = Mathf.MoveTowards(story.state.corruption,0,office.pointsPerMinute*dt/60);
            cueAt = -1;
            return;
        }
        CorruptionBand band = null;
        foreach(var candidate in profile.bands)
            if(candidate!=null&&candidate.minimum<=story.state.corruption&&(band==null||candidate.minimum>band.minimum))
                band=candidate;
        if (band == null || band.effects.Length == 0) { cueAt = -1; return; }
        if (cueAt < 0) cueAt = Mathf.Max(.5f,UnityEngine.Random.Range(band.interval.x,band.interval.y));
        if ((cueAt -= dt) > 0) return;
        cueAt = -1;
        effects.Pulse(band.effects[UnityEngine.Random.Range(0,band.effects.Length)],band.intensity,band.seconds,profile.breathing);
    }

    void Violate(RuleProgress item)
    {
        var rule = item.rule;
        if (item.count > 0 && (rule.repeatAfter <= 0 || elapsed < item.next)) return;
        item.count++;
        item.next = elapsed + rule.repeatAfter;
        float points = rule.corruption < 0 ? DefaultPenalty(rule.penalty) : rule.corruption;
        story.state.corruption = Mathf.Clamp(story.state.corruption + points,0,rule.nonFatal?99:100);
#if UNITY_EDITOR
        if(story.IsDevelopmentPreview&&!story.Has("development.rule.violation"))
            story.state.signals.Add("development.rule.violation");
#endif
        if (rule.penalty == HorrorPenalty.Fatal) story.state.corruption = 100;
        story.Run(rule.onViolation);
        if (story.state.corruption >= 100) { Die(); return; }
        if (rule.test==HorrorRuleTest.UsePhone && !string.IsNullOrEmpty(rule.phoneTime))
        {
            affectedPhone=InteractionScanner.Active.GetComponentInChildren<PhoneApplications>(true);
            if(affectedPhone!=null)
            {
                phoneRule=rule;
                affectedPhone.SetHorrorTime(rule.phoneTime);
            }
        }
        if(active.footstepsAheadOnReturn)return;
        if(active.followingFootsteps)effects.FollowingScare();
        else effects.Pulse(rule.effect,rule.intensity,rule.effectSeconds,Profile.breathing,
            playAudio:active.id is not ("n3.infant" or "n4.candle"));
    }

    static bool MatchesResponse(HorrorRule rule,string response)=>
        string.IsNullOrEmpty(rule.response)||response==rule.response;

    bool TryCharacterProximity(HorrorRule rule,Vector3 player,out bool near)
    {
        var binding=story.Binding(rule.target);
        var character=binding==null ? null : binding.target!=null ? binding.target : binding.gameObject;
        near=false;
        if(character==null||!character.activeInHierarchy)return false;
        near=(player-character.transform.position).sqrMagnitude<rule.threshold*rule.threshold;
        return true;
    }

    void Complete()
    {
        var completed = active;
        var results = rules;
        active = null;
        checkpoint = null;
        EndPresentation();
        if (!story.Has("horror.complete." + completed.id)) story.state.signals.Add("horror.complete." + completed.id);
        foreach (var result in results)
            if (result.count == 0 && result.rule != null) story.Run(result.rule.onSuccess);
        story.Run(completed.ending);
        story.Emit("horror.finished." + completed.id);
        if (completed.essential) story.SaveCheckpoint();
    }

    void Die()
    {
        if (Dying) return;
        Dying = true;
        RestorePhone();
        effects.StopFollowing();
        story.Run(active?.deathOpeningActions);
        effects.PlayDeath(story,Profile,active,() => {
            GameShell.Active?.ShowDeath(story.state.night, string.IsNullOrEmpty(checkpoint) ? null : (Action)Retry);
        });
    }

    void Retry()
    {
        var developmentProfile=preview;
        var encounterId=active?.id;
        if(story.LoadHorrorCheckpoint(checkpoint))
        {
            preview=developmentProfile;
            if(developmentProfile==null)pendingRetry=encounterId;
        }
    }

    void RestorePhone()
    {
        if(affectedPhone!=null)affectedPhone.SetHorrorTime(null);
        affectedPhone=null;
        phoneRule=null;
    }

    void EndPresentation()
    {
        RestorePhone();
        effects.StopFollowing();
        var ended=cleanup;
        cleanup=null;
        ended?.Invoke();
    }
}
