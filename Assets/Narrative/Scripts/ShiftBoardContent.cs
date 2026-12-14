using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Narrative/Shift Whiteboard Content")]
public sealed class ShiftBoardContent : ScriptableObject
{
    public enum Ink { Black, Blue, Red, Erased }

    [Serializable]
    public sealed class Entry
    {
        [TextArea(1, 5)] public string text;
        [Tooltip("Position and size in the board's 1200 × 780 canvas, measured from the upper-left corner.")]
        public Rect area;
        [Min(12)] public int letteringSize = 46;
        public float tilt;
        public FontStyle letteringStyle;
        public Ink ink;
        public bool paper;
        public bool crossedOut;
        internal bool differentHand;
    }

    public Entry[] entries = Array.Empty<Entry>();
}
