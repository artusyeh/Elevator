#if UNITY_EDITOR || ELEVATOR_APARTMENT_SHOWCASE
using System;
using System.Linq;
using UnityEngine;

public static class ApartmentShowcase
{
    public const string BuildDefine = "ELEVATOR_APARTMENT_SHOWCASE";

    public static NightDefinition Create(NightDefinition fullNight)
    {
        if (fullNight == null) throw new InvalidOperationException("Night 1 is missing.");
        var preview = UnityEngine.Object.Instantiate(fullNight);
        preview.hideFlags = HideFlags.DontSave;
        int first = Array.FindIndex(preview.beats, beat => beat.scene == "Apartment");
        int last = Array.FindIndex(preview.beats, beat => beat.id == "leave");
        if (first < 0 || last <= first) throw new InvalidOperationException("Night 1 apartment beats are missing.");
        var selected = preview.beats.Skip(first).Take(last - first + 1).ToList();
        if (selected.Any(beat => beat.scene != "Apartment"))
            throw new InvalidOperationException("The apartment preview contains an exterior beat.");
        // The lobby opening still gets the app text when the alley introduction is skipped.
        var appCheck = preview.beats.Take(first).SelectMany(beat => beat.enter)
            .FirstOrDefault(action => action.kind == NarrativeActionKind.Message && action.completionId == "intro.app");
        if (appCheck != null)
            selected[0].enter = new[] { appCheck }.Concat(selected[0].enter).ToArray();
        selected[selected.Count - 1].conditions = new[]
        {
            new StoryCondition { kind = StoryEventKind.Signal, target = "preview.depart" }
        };
        selected.Add(new NarrativeBeat
        {
            id = "preview.fade",
            conditions = new[] { new StoryCondition { kind = StoryEventKind.Signal, target = "preview.fade.done" } },
            enter = new[]
            {
                new NarrativeAction
                {
                    kind = NarrativeActionKind.Fade, number = 1.8f, value = true, completionId = "preview.fade.done"
                }
            }
        });
        for (int i = 0; i < selected.Count; i++)
            selected[i].nextStepId = i + 1 < selected.Count ? selected[i + 1].id : "";
        preview.beats = selected.ToArray();
        return preview;
    }
}
#endif
