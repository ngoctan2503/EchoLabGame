using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>Tests actor feet directly, including non-physical replays. No trigger callback ordering dependency.</summary>
    public sealed class LoopPlate : MonoBehaviour
    {
        public string plateId;
        public Vector2 halfSize = new Vector2(0.85f, 0.85f);
        public Renderer surface;
        public Material idleMaterial;
        public Material activeMaterial;
        public bool Occupied { get; private set; }

        public bool Contains(Vector3 feet)
        {
            Vector3 local = transform.InverseTransformPoint(feet);
            return Mathf.Abs(local.x) <= halfSize.x && Mathf.Abs(local.z) <= halfSize.y
                && local.y >= -0.4f && local.y < 1.1f;
        }

        private void LateUpdate()
        {
            var game = EchoGame.Instance;
            bool occupied = game != null && game.IsPlaying && Contains(game.Player.transform.position);
            if (game != null && game.IsPlaying)
                foreach (var echo in game.Echoes)
                    if (echo != null && echo.gameObject.activeSelf && Contains(echo.transform.position)) occupied = true;
            SetOccupied(occupied);
        }

        public void SetOccupied(bool value)
        {
            if (Occupied == value) return;
            Occupied = value;
            if (surface != null) surface.sharedMaterial = value ? activeMaterial : idleMaterial;
            if (value) EchoAudio.Instance?.PlayAt(SoundCue.Confirm, transform.position, 0.3f);
        }
    }
}
