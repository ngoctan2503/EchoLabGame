using UnityEngine;

namespace EchoLab.Gameplay
{
    public sealed class LaserReceiver : MonoBehaviour
    {
        public Renderer ring;
        public Material idle, charging, full;
        public TextMesh label;
        public bool practice;
    }
}
