using UnityEngine;
using UnityEngine.AI;

namespace EchoLab.Gameplay
{
    public enum DoorRule { Access, EchoPlate, Escape, Breach, Chamber, Verified, Branch, Core }

    public sealed class LoopDoor : MonoBehaviour
    {
        public DoorRule rule;
        public Transform leftPanel;
        public Transform rightPanel;
        public Collider barrier;
        public LoopPlate plate;
        public int chamberIndex;
        public float slideDistance = 1.65f;
        public bool IsOpen { get; private set; }
        private Vector3 leftClosed, rightClosed;
        private float amount;

        private void Awake()
        {
            leftClosed = leftPanel.localPosition;
            rightClosed = rightPanel.localPosition;
        }

        private void Update()
        {
            var game = EchoGame.Instance;
            bool open = game != null && (rule == DoorRule.Access ? game.AccessGranted
                : rule == DoorRule.EchoPlate ? game.Powered && plate != null && plate.Occupied
                : rule == DoorRule.Breach ? game.Relays != null && game.Relays.Hunting
                : rule == DoorRule.Chamber ? game.Chamber != null && game.Chamber.DoorOpen(chamberIndex)
                : rule == DoorRule.Verified ? game.Verify != null && game.Verify.GateOpen(chamberIndex)
                : rule == DoorRule.Branch ? game.Breakers != null && game.Breakers.DoorOpen(chamberIndex)
                : rule == DoorRule.Core ? game.Core != null && game.Core.DoorOpen(chamberIndex) : game.EscapeUnlocked);
            if (open != IsOpen)
            {
                IsOpen = open;
                EchoAudio.Instance?.PlayAt(SoundCue.Door, transform.position, 0.45f);
            }
            amount = Mathf.MoveTowards(amount, open ? 1f : 0f, Time.deltaTime * 1.65f);
            leftPanel.localPosition = leftClosed + Vector3.left * (slideDistance * amount);
            rightPanel.localPosition = rightClosed + Vector3.right * (slideDistance * amount);
            // Keep the barrier until the opening is wide enough for the controller.
            if (barrier != null) barrier.enabled = amount < 0.8f;
        }

        public void ResetForLoop()
        {
            amount = 0;
            IsOpen = false;
            if (leftPanel != null) leftPanel.localPosition = leftClosed;
            if (rightPanel != null) rightPanel.localPosition = rightClosed;
            if (barrier != null) barrier.enabled = true;
        }
    }
}
