using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// A simulated "Echo" projection. It deliberately copies the Echo colours; its tells are stable: a stuttering outline, no authentication tag, and
    /// no sensor contact. If <see cref="watchPlayer"/> is set it turns to look at a nearby player, and glitches harder the closer they get.
    /// </summary>
    public sealed class FakeProjection : MonoBehaviour
    {
        public bool watchPlayer;
        public float watchRange = 10f, glitchRange = 4f;
        private Renderer[] renderers;
        private float nextToggle;
        private bool visible = true;
        private AudioSource voice;
        private bool wasGlitching;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void Update()
        {
            var game = EchoGame.Instance;
            if (renderers == null || game == null) return;
            float distance = game.Player != null ? Vector3.Distance(transform.position, game.Player.transform.position) : 999f;
            bool near = watchPlayer && distance < glitchRange;
            if (watchPlayer && game.IsPlaying && distance < watchRange)
            {
                Vector3 toPlayer = game.Player.transform.position - transform.position; toPlayer.y = 0;
                if (toPlayer.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer), 70f * Time.deltaTime);
            }
            if (near != wasGlitching)
            {
                wasGlitching = near;
                if (near) EchoAudio.Instance?.PlayAt(SoundCue.Danger, transform.position, 0.45f);
            }
            if (Time.unscaledTime < nextToggle) return;
            // Mostly visible with irregular drop-outs; more drop-outs when the player is close.
            float dropout = near ? 0.55f : 0.18f;
            visible = Random.value > dropout;
            nextToggle = Time.unscaledTime + Random.Range(0.05f, near ? 0.18f : 0.45f);
            foreach (var renderer in renderers) if (renderer != null) renderer.enabled = visible;
        }
    }
}
