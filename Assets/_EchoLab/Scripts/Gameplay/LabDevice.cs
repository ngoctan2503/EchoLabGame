using UnityEngine;

namespace EchoLab.Gameplay
{
    public enum LabDeviceType { Note, Button, Item, Recorder, Speaker, Valve, Release, Cabinet, Hide, Supply, Instrument }

    public sealed class LabDevice : MonoBehaviour
    {
        public LabDeviceType kind;
        public int index;
        public string label;
    }
}
