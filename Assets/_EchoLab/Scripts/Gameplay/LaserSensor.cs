using UnityEngine;

namespace EchoLab.Gameplay
{
    public sealed class LaserSensor : MonoBehaviour
    {
        public Renderer lamp;
        public Material idle, tripped;
        public float Dwell { get; set; }
        public void SetTripped(bool value) { if (lamp != null && idle != null && tripped != null) lamp.sharedMaterial = value ? tripped : idle; }
    }
}
