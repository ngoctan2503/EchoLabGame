using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// One verification pad of a Level 08 control point. A real pad has a sensor and a steady lamp and opens its gate for an Echo whose code matches
    /// the plaque. A simulated pad shows a plausible plaque but has no sensor: its lamp flickers and nothing ever opens.
    /// </summary>
    public sealed class VerifyPad : MonoBehaviour
    {
        public LoopPlate plate;
        public int checkpoint;              // 0 = first gate, 1 = second gate
        public bool isReal;
        public string requirement;          // code shown on the plaque, without the REC- prefix
        public Renderer lamp;
        public Material lampIdle, lampOk, lampWrong, lampOff;
        public TextMesh plaque;
        public string Occupant { get; set; } = "";     // code of the Echo standing on the pad, empty when none
        public bool Valid { get; set; }
        public bool Mismatch { get; set; }
        public string Name => "ĐIỂM " + (checkpoint + 1) + (transform.position.x < 0 ? " BỆ TRÁI" : " BỆ PHẢI");

        public void RefreshLamp(float time)
        {
            if (lamp == null) return;
            Material wanted;
            if (!isReal)
            {
                // Unstable by design: a random-looking stutter, never a steady light.
                float wave = Mathf.PerlinNoise(time * 9f, checkpoint * 3.7f + (transform.position.x < 0 ? 0f : 11f));
                wanted = wave > 0.55f ? lampIdle : lampOff;
            }
            else wanted = Valid ? lampOk : Mismatch ? lampWrong : lampIdle;
            if (lamp.sharedMaterial != wanted) lamp.sharedMaterial = wanted;
        }
    }
}
