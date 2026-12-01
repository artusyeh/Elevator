using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Narrative/Daily Environment Profile")]
public sealed class DailyEnvironmentProfile : ScriptableObject
{
    public enum Visibility { Unchanged, Show, Hide }

    [Serializable]
    public sealed class PropChange
    {
        public string propId;
        public Visibility visibility;
        [Tooltip("Optional placement marker ID on the apartment's Daily Environment component.")]
        public string placementId;
    }

    [Serializable]
    public sealed class Phase
    {
        [Tooltip("Optional conditions. All specified conditions must be satisfied.")]
        public string afterBeat;
        public string requiredSignal;
        [Tooltip("Optional maintenance request ID handed over by an earlier completed shift report.")]
        public string previousReportRequest;
        public ShiftBoardContent board;
        public PropChange[] props = Array.Empty<PropChange>();

        public bool Matches(NightState state) =>
            (string.IsNullOrWhiteSpace(afterBeat) || state.completedSteps.Contains(afterBeat)) &&
            (string.IsNullOrWhiteSpace(requiredSignal) || state.signals.Contains(requiredSignal)) &&
            (string.IsNullOrWhiteSpace(previousReportRequest) || state.previousReportRequests?.Contains(previousReportRequest) == true);
    }

    [Tooltip("Later matching phases override earlier changes. Unspecified properties keep their previous values.")]
    public Phase[] phases = Array.Empty<Phase>();
}
