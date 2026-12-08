using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DailyEnvironment : MonoBehaviour
{
    [Serializable]
    public sealed class Prop
    {
        public string id;
        public GameObject target;
    }

    [Serializable]
    public sealed class Placement
    {
        public string id;
        public Transform marker;
    }

    struct PropState
    {
        public bool visible;
        public Vector3 position;
        public Quaternion rotation;
    }

    public ShiftWhiteboard whiteboard;
    public Prop[] props = Array.Empty<Prop>();
    public Placement[] placements = Array.Empty<Placement>();

    readonly Dictionary<string, Prop> targets = new Dictionary<string, Prop>(StringComparer.Ordinal);
    readonly Dictionary<string, Transform> markers = new Dictionary<string, Transform>(StringComparer.Ordinal);
    readonly Dictionary<string, PropState> defaults = new Dictionary<string, PropState>(StringComparer.Ordinal);
    readonly Dictionary<string, PropState> applied = new Dictionary<string, PropState>(StringComparer.Ordinal);
    readonly List<DailyEnvironmentProfile.Phase> matching = new List<DailyEnvironmentProfile.Phase>();
    readonly List<DailyEnvironmentProfile.Phase> previous = new List<DailyEnvironmentProfile.Phase>();
    DailyEnvironmentProfile appliedProfile;

    void Awake()
    {
        foreach (var prop in props)
        {
            if (prop == null || prop.target == null || string.IsNullOrWhiteSpace(prop.id)) continue;
            targets.Add(prop.id, prop);
            defaults.Add(prop.id, new PropState {
                visible = prop.target.activeSelf,
                position = prop.target.transform.position,
                rotation = prop.target.transform.rotation
            });
        }
        foreach (var placement in placements)
            if (placement != null && placement.marker != null && !string.IsNullOrWhiteSpace(placement.id))
                markers.Add(placement.id, placement.marker);
    }

    void OnEnable()
    {
        StoryDirector.Changed += Refresh;
        Refresh();
    }

    void OnDisable() => StoryDirector.Changed -= Refresh;

    void Refresh()
    {
        var director = StoryDirector.Active;
        Apply(director?.definition?.environment, director?.state);
    }

    public void Apply(DailyEnvironmentProfile profile, NightState state)
    {
        matching.Clear();
        if (profile != null && state != null)
            foreach (var phase in profile.phases)
                if (phase != null && phase.Matches(state)) matching.Add(phase);

        if (profile == appliedProfile && MatchesPrevious()) return;
        appliedProfile = profile;
        previous.Clear();
        previous.AddRange(matching);

        applied.Clear();
        foreach (var item in defaults) applied.Add(item.Key, item.Value);
        ShiftBoardContent board = null;
        foreach (var phase in matching)
        {
            if (phase.board != null) board = phase.board;
            foreach (var change in phase.props)
            {
                if (change == null || string.IsNullOrEmpty(change.propId) || !applied.TryGetValue(change.propId, out var desired)) continue;
                if (change.visibility != DailyEnvironmentProfile.Visibility.Unchanged)
                    desired.visible = change.visibility == DailyEnvironmentProfile.Visibility.Show;
                if (!string.IsNullOrEmpty(change.placementId) && markers.TryGetValue(change.placementId, out var marker))
                {
                    desired.position = marker.position;
                    desired.rotation = marker.rotation;
                }
                applied[change.propId] = desired;
            }
        }
        foreach (var item in applied)
        {
            var target = targets[item.Key].target;
            var desired = item.Value;
            if (target.transform.position != desired.position || target.transform.rotation != desired.rotation)
                target.transform.SetPositionAndRotation(desired.position, desired.rotation);
            if (target.activeSelf != desired.visible) target.SetActive(desired.visible);
        }
        if (whiteboard != null) whiteboard.Display(board,state?.night??0,state?.signals.Contains("n4.board.altered")==true);
    }

    bool MatchesPrevious()
    {
        if (matching.Count != previous.Count) return false;
        for (int i = 0; i < matching.Count; i++)
            if (matching[i] != previous[i]) return false;
        return true;
    }
}
