using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// A rotating mirror. Angles are the direction of the mirror's line in the XZ plane, in degrees counter-clockwise from +X.
    /// A station-driven mirror holds its correct angle only while its control station is occupied; the player mirror steps through preset angles.
    /// </summary>
    public sealed class LaserMirror : MonoBehaviour
    {
        public static readonly float[] PlayerAngles = { 22.5f, 45f, 67.5f, 90f, 112.5f, 135f, 157.5f };
        public enum Mode { Station, Player }
        public Mode mode;
        public int station;                 // 1 or 2 for station-driven mirrors
        public float restAngle = 90f;       // where a station mirror drifts when its station is empty
        public float correctAngle = 45f;
        public bool practice;               // the safe low-power bench mirror
        public Renderer frame;
        public Material frameLit, frameDim;
        public TextMesh angleLabel;
        public float rotateSpeed = 150f;
        public float Angle { get; private set; }
        public float TargetAngle { get; private set; }
        public int StepIndex { get; private set; } = 3;

        private void Awake() { SnapTo(mode == Mode.Player ? PlayerAngles[StepIndex] : restAngle); }

        public void SnapTo(float angle) { TargetAngle = Angle = angle; Apply(); }
        public void SetTarget(float angle) { TargetAngle = angle; }
        public void ResetToRest(int defaultStep)
        {
            StepIndex = defaultStep;
            SnapTo(mode == Mode.Player ? PlayerAngles[StepIndex] : restAngle);
        }
        public float Step() { StepIndex = (StepIndex + 1) % PlayerAngles.Length; TargetAngle = PlayerAngles[StepIndex]; return TargetAngle; }
        public bool AtTarget => Mathf.Abs(Mathf.DeltaAngle(Angle, TargetAngle)) < 0.5f;
        public bool IsCorrect => Mathf.Abs(Mathf.DeltaAngle(Angle, correctAngle)) < 1f;

        private void Update()
        {
            if (!AtTarget)
            {
                Angle = Mathf.MoveTowardsAngle(Angle, TargetAngle, rotateSpeed * Time.deltaTime);
                Apply();
            }
            if (angleLabel != null)
            {
                string text = "ANGLE " + Mathf.Round(Mathf.Repeat(TargetAngle, 180f)).ToString("0") + "°";
                if (angleLabel.text != text) angleLabel.text = text;
            }
        }

        private void Apply()
        {
            // Rotating about +Y by -theta turns the panel's local X axis into (cos theta, 0, sin theta).
            transform.rotation = Quaternion.Euler(0f, -Angle, 0f);
        }

        public void SetFrameLit(bool lit)
        {
            if (frame != null && frameLit != null && frameDim != null) frame.sharedMaterial = lit ? frameLit : frameDim;
        }
    }
}
