# Editing dialogue

Select **Assets → Narrative → Night 1 Dialogue** in Unity. Each entry has an ID, category, priority, playback options, and an ordered list of lines. A blank Speaker shows only the subtitle. Duration 0 sizes the display time to the text. Pause After leaves the subtitle area empty between lines. An assigned Voice clip can extend the display time. All Night 1 dialogue lines currently leave Voice empty.

Routes connect entries to Story Director events. Set an optional Step ID when the same event should only produce dialogue at one point in the story. The available events include area entry, interactions, items, door changes, CCTV, and completed sounds and animations. Object interactions can publish a signal from the Inspector. Use the same mechanism for an authored incident or a cleaning interaction when that gameplay is added.

For an NPC, attach Dialogue Conversation to the interaction object and assign an entry ID. The component can also be called from a UnityEvent. Use its On Finished event to trigger a follow-up action. For a scripted scene, use a Dialogue narrative action and set its Target to the entry ID. To wait for a line sequence in a story cue, use a mandatory entry and match the action's Completion ID with a Dialogue Completed condition. The existing Silent Call sequence is an example.

Select One Time for an observation that should be recorded in the night's checkpoint after playback. Give a reaction higher priority to interrupt a contextual line. Mandatory entries finish once started. Movement, look, and world interaction can be restricted independently on an entry.

To test, open **Alley**, enter Play Mode, and play through Night 1. The **Horror Game → Narrative → Run Night 1 Acceptance Test** menu runs the scripted route in Play Mode.
