using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>A motionless temporal reflection used as set dressing; it never replays input or touches the game state.</summary>
    public sealed class StaticEcho : MonoBehaviour
    {
        public Material palette;
        private bool applied;

        private void OnEnable()
        {
            if (applied || palette == null) return;
            applied = true;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            gameObject.AddComponent<EchoAppearance>().Apply(palette);
        }
    }
}
