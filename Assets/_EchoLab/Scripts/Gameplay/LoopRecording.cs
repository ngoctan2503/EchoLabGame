using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoLab.Gameplay
{
    [Serializable]
    public struct EchoFrame
    {
        public float time;
        public Vector3 position;
        public Quaternion rotation;
        public float pitch;
        public bool sprinting;
    }

    [Serializable]
    public struct EchoEvent
    {
        public float time;
        public string targetId;
    }

    /// <summary>A recording owns its data; resetting the live recorder never mutates older loops.</summary>
    [Serializable]
    public sealed class LoopRecording
    {
        public List<EchoFrame> frames = new List<EchoFrame>();
        public List<EchoEvent> events = new List<EchoEvent>();
        public float duration;
        public string label;

        public EchoFrame Evaluate(float time, ref int cursor)
        {
            if (frames.Count == 0) return default;
            cursor = Mathf.Clamp(cursor, 0, frames.Count - 1);
            while (cursor + 1 < frames.Count && frames[cursor + 1].time <= time) cursor++;
            if (cursor + 1 == frames.Count) return frames[cursor];
            EchoFrame a = frames[cursor], b = frames[cursor + 1];
            float t = Mathf.InverseLerp(a.time, b.time, time);
            return new EchoFrame { time = time, position = Vector3.Lerp(a.position, b.position, t),
                rotation = Quaternion.Slerp(a.rotation, b.rotation, t), pitch = Mathf.LerpAngle(a.pitch, b.pitch, t),
                sprinting = a.sprinting };
        }
    }
}
