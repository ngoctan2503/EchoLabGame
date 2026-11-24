using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>Assign a different profile in each future level without changing the shared horror system.</summary>
    [CreateAssetMenu(menuName = "ECHO LAB/Horror audio profile", fileName = "LevelAudio")]
    public sealed class HorrorAudioProfile : ScriptableObject
    {
        public string levelTitle = "Level 01 • Tỉnh thức";
        [Header("Continuous layers")]
        public AudioClip roomTone;
        public AudioClip tensionBed;
        public AudioClip pursuitBed;
        [Header("Creature and one shots")]
        public AudioClip distantImpact;
        public AudioClip breathing;
        public AudioClip creatureCall;
        public AudioClip detectionStinger;
        public AudioClip captureStinger;
        public AudioClip rewindSweep;
        public AudioClip alarmPulse;
        [Tooltip("Public-address call used by Level 03 lure speakers.")] public AudioClip speakerCall;
        [Tooltip("Rising water loop, Level 07.")] public AudioClip waterLoop;
        [Tooltip("Running pump loop, Level 07.")] public AudioClip pumpLoop;
        [Tooltip("Laser beam hum, Level 06.")] public AudioClip beamHum;
        [Tooltip("Sensor alarm siren, Level 06.")] public AudioClip sensorAlarm;
        [Tooltip("Surveillance replay stinger, Level 05.")] public AudioClip cipherStinger;
        [Tooltip("Decontamination steam loop used by Level 04.")] public AudioClip steamHiss;
        [Tooltip("Creature slamming against the isolation glass, Level 04.")] public AudioClip glassSlam;
        [Header("Mix")]
        [Range(0f, 1f)] public float roomVolume = 0.36f;
        [Range(0f, 1f)] public float tensionVolume = 0.33f;
        [Range(0f, 1f)] public float pursuitVolume = 0.48f;
        [Range(0f, 1f)] public float scareVolume = 0.82f;
        [Header("Scare timing")]
        [Range(0.4f, 1.2f)] public float detectionScareDuration = 0.72f;
        [Range(0.9f, 2f)] public float captureScareDuration = 1.35f;
        [Min(5f)] public float detectionCooldown = 14f;
    }
}
