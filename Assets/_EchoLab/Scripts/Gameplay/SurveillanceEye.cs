using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>A purely cosmetic surveillance camera that slowly turns to follow the player's body and blinks its lamp.</summary>
    public sealed class SurveillanceEye : MonoBehaviour
    {
        public Transform head;
        public Renderer lamp;
        public Material lampOn, lampOff;
        public float turnSpeed = 60f, maxYaw = 80f;
        private Quaternion baseRotation;

        private void Awake() { if (head != null) baseRotation = head.rotation; }

        private void Update()
        {
            var game = EchoGame.Instance;
            if (head == null || game == null || !game.IsPlaying) return;
            Vector3 toPlayer = game.Player.transform.position + Vector3.up * 1.4f - head.position;
            var wanted = Quaternion.LookRotation(toPlayer.sqrMagnitude > 0.01f ? toPlayer : head.forward, Vector3.up);
            // Clamp around the mounting direction so it never spins unnaturally.
            float angle = Quaternion.Angle(baseRotation, wanted);
            if (angle > maxYaw) wanted = Quaternion.Slerp(baseRotation, wanted, maxYaw / angle);
            head.rotation = Quaternion.RotateTowards(head.rotation, wanted, turnSpeed * Time.deltaTime);
            if (lamp != null && lampOn != null && lampOff != null) lamp.sharedMaterial = Mathf.Repeat(Time.time * 0.9f + GetInstanceID() * 0.13f, 1f) < 0.8f ? lampOn : lampOff;
        }
    }
}
