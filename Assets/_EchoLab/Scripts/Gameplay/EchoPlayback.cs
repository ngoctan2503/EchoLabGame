using UnityEngine;

namespace EchoLab.Gameplay
{
    public sealed class EchoPlayback : MonoBehaviour
    {
        public LoopRecording Recording { get; private set; }
        public int Slot { get; private set; }
        private int frameCursor, eventCursor;
        private Vector3 lastStep;
        private Animator animator;
        private Transform head;
        private bool hasSpeedParameter;
        private float lookPitch;
        private Renderer[] meshParts;
        private bool hidden;
        private static readonly int Speed = Animator.StringToHash("Speed");

        public void Initialize(LoopRecording recording, int slot)
        {
            Recording = recording;
            Slot = slot;
            meshParts = GetComponentsInChildren<Renderer>();
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.Normal;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var parameter in animator.parameters)
                    if (parameter.nameHash == Speed && parameter.type == AnimatorControllerParameterType.Float) hasSpeedParameter = true;
            }
            foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name == "Head" || t.name.EndsWith(":Head")) { head = t; break; }
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            Restart();
        }

        public void Restart()
        {
            frameCursor = eventCursor = 0;
            SetHidden(false);
            if (Recording == null || Recording.frames.Count == 0) return;
            transform.SetPositionAndRotation(Recording.frames[0].position, Recording.frames[0].rotation);
            lastStep = transform.position;
            lookPitch = Recording.frames[0].pitch;
            if (animator != null)
            {
                animator.Rebind();
                animator.speed = 1;
                if (hasSpeedParameter) animator.SetFloat(Speed, 0);
                animator.Update(0);
            }
        }

        private void Update()
        {
            var game = EchoGame.Instance;
            if (game == null || !game.IsPlaying || Recording == null || Recording.frames.Count == 0) return;
            Tick(game.Elapsed);
        }

        public void Tick(float elapsed)
        {
            EchoFrame frame = Recording.Evaluate(elapsed, ref frameCursor);
            SetHidden(frame.hidden);
            transform.SetPositionAndRotation(frame.position, frame.rotation);
            float speed = EchoGame.Instance.EscapeUnlocked ? 0f : RecordedSpeed(elapsed);
            if (animator != null && hasSpeedParameter)
                animator.SetFloat(Speed, speed, .12f, Time.deltaTime);
            lookPitch = frame.pitch;
            while (eventCursor < Recording.events.Count && Recording.events[eventCursor].time <= elapsed)
            {
                EchoEvent action = Recording.events[eventCursor++];
                EchoGame.Instance.ReplayEvent(action.targetId);
            }
            if (!hidden && Vector3.Distance(transform.position, lastStep) > (frame.sprinting ? 1.7f : 1.3f))
            {
                lastStep = transform.position;
                EchoGame.Instance.EmitNoise(transform.position, frame.sprinting ? 13 : 4);
                EchoAudio.Instance?.PlayAt(SoundCue.EchoStep, transform.position, 0.15f);
            }
        }

        private void SetHidden(bool value)
        {
            if (hidden == value) return;
            hidden = value;
            foreach (var mesh in meshParts) mesh.enabled = !value;
            lastStep = transform.position;
        }

        // Tính tốc độ trên một khoảng ngắn thay cho chênh lệch của đúng hai mẫu.
        public float RecordedSpeed(float elapsed)
        {
            if (hidden || Recording == null || Recording.frames.Count < 2 || elapsed >= Recording.duration) return 0;
            float start = Mathf.Max(0, elapsed - .055f);
            float end = Mathf.Min(Recording.duration, elapsed + .055f);
            int cursor = frameCursor;
            EchoFrame a = Recording.Evaluate(start, ref cursor);
            EchoFrame b = Recording.Evaluate(end, ref cursor);
            if (a.hidden || b.hidden || end <= start) return 0;
            Vector3 delta = b.position - a.position;
            delta.y = 0;
            return Mathf.Min(delta.magnitude / (end-start), 5.5f);
        }

        private void LateUpdate()
        {
            if (head != null && Time.timeScale > 0)
                head.localRotation *= Quaternion.Euler(Mathf.Clamp(lookPitch, -55, 55) * .55f, 0, 0);
        }
    }
}
