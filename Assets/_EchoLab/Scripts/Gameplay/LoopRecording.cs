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
        public bool sprinting, hidden;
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
            while (cursor > 0 && frames[cursor].time > time) cursor--;
            if (cursor + 1 == frames.Count) return frames[cursor];
            EchoFrame a = frames[cursor], b = frames[cursor + 1];
            if (a.hidden != b.hidden) return a;
            float t = Mathf.InverseLerp(a.time, b.time, time);
            return new EchoFrame { time = time, position = SmoothPosition(cursor, t),
                rotation = Quaternion.Slerp(a.rotation, b.rotation, t), pitch = Mathf.LerpAngle(a.pitch, b.pitch, t),
                sprinting = a.sprinting, hidden = a.hidden };
        }

        // Hermite theo thời gian thật. Giới hạn tiếp tuyến để không trượt khi dừng trên bệ.
        private Vector3 SmoothPosition(int i, float t)
        {
            EchoFrame a = frames[i], b = frames[i+1];
            Vector3 delta = b.position - a.position;
            float duration = b.time - a.time;
            if (duration <= 0 || delta.sqrMagnitude < .000001f || delta.sqrMagnitude > .49f)
                return Vector3.Lerp(a.position, b.position, t);

            Vector3 start = delta, end = delta;
            if (i > 0 && frames[i-1].hidden == a.hidden)
            {
                EchoFrame prev = frames[i-1];
                start = (b.position - prev.position) * (duration / (b.time - prev.time));
            }
            if (i+2 < frames.Count && frames[i+2].hidden == b.hidden)
            {
                EchoFrame next = frames[i+2];
                end = (next.position - a.position) * (duration / (next.time - a.time));
            }
            float limit = delta.magnitude * 1.5f;
            float u = 1 - t;
            return a.position + delta * (t*t*(3-2*t))
                + Vector3.ClampMagnitude(start,limit) * (u*u*t)
                - Vector3.ClampMagnitude(end,limit) * (t*t*u);
        }
    }
}
