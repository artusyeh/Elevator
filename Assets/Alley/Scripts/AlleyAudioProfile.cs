using System;
using UnityEngine;

public sealed class AlleyAudioProfile : ScriptableObject
{
    public enum Layer { Traffic, Wind, Residential, Machinery, Passage, LowTexture }

    [Serializable]
    public struct Point
    {
        public string name;
        public string objectName;
        public Vector3 position;
        public Vector3 offset;
        public Layer layer;
        public AudioClip[] recordings;
        [Range(0, 1)] public float gain;
        [Min(.1f)] public float nearDistance, farDistance;
        public bool occlusion, loop;
        public Vector2 repeatInterval;
    }

    [Serializable]
    public struct Night
    {
        public float traffic, wind, residential, machinery, passage, lowTexture;

        public float Gain(Layer layer) => layer switch
        {
            Layer.Traffic => traffic,
            Layer.Wind => wind,
            Layer.Residential => residential,
            Layer.Machinery => machinery,
            Layer.Passage => passage,
            _ => lowTexture
        };
    }

    public Point[] points;
    public Night[] nights;
}
