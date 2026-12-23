using EchoLab.Player;
using UnityEngine;

namespace EchoLab.Gameplay
{
    public sealed class LabCabinet : MonoBehaviour
    {
        public Transform door;
        public bool shelter;
        public LabDevice inside;
        public int roomIndex;
        public bool Open { get; private set; }
        public bool Accessible => Open && slide > .94f;
        private float slide;
        private Vector3 shut;
        private bool flashlightWasOn;
        private FlashlightController torch;
        private Renderer[] hands;
        private bool[] shown;

        private void Awake() => shut = door.localPosition;

        private void Update()
        {
            slide = Mathf.MoveTowards(slide, Open ? 1 : 0, Time.deltaTime * 3);
            float open = Mathf.SmoothStep(0,1,slide);
            door.localPosition = shut + Vector3.up * (2.24f * open);
            door.localScale = new Vector3(1,1 - .97f * open,1);
        }

        public void Toggle()
        {
            Open = !Open;
            EchoAudio.Instance.PlayAt(SoundCue.Door, transform.position);
        }

        public void Enter(EchoGame game)
        {
            Open = false;
            torch = game.Player.GetComponentInChildren<FlashlightController>();
            flashlightWasOn = torch && torch.IsOn;
            if (torch) torch.SetLightEnabled(false);
            hands = game.Player.GetComponentsInChildren<Renderer>();
            shown = new bool[hands.Length];
            for (int i=0; i<hands.Length; i++)
            {
                shown[i] = hands[i].enabled;
                hands[i].enabled = false;
            }
            game.Player.Teleport(transform.position + Vector3.up*.04f, Quaternion.LookRotation(-transform.forward));
            EchoAudio.Instance.PlayAt(SoundCue.Door, transform.position);
        }

        public void Leave(EchoGame game)
        {
            Open = true;
            slide = 1;
            door.localPosition = shut + Vector3.up*2.24f;
            door.localScale = new Vector3(1,.03f,1);
            for(int i=0; i<hands.Length; i++) if (hands[i]) hands[i].enabled = shown[i];
            if (torch) torch.SetLightEnabled(flashlightWasOn);
            game.Player.Teleport(transform.position - transform.forward*1.42f + Vector3.up*.04f,
                Quaternion.LookRotation(-transform.forward));
            EchoAudio.Instance.PlayAt(SoundCue.Door, transform.position);
        }
    }
}
