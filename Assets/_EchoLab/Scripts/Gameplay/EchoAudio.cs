using System.Collections.Generic;
using UnityEngine;

namespace EchoLab.Gameplay
{
    public enum SoundCue { Footstep, EchoStep, Switch, Door, Alarm, Confirm, Rewind, Danger, Caught, Success, Creature, Impact, MonsterStep }

    /// <summary>Layered horror mix shared by all levels; each scene supplies its own audio profile.</summary>
    public sealed class EchoAudio : MonoBehaviour
    {
        public static EchoAudio Instance { get; private set; }
        private readonly Dictionary<SoundCue, AudioClip> clips = new Dictionary<SoundCue, AudioClip>();
        private AudioSource[] pool;
        private AudioSource ui, ambience, tension, pursuit;
        private HorrorAudioProfile profile;
        private readonly List<AudioClip> ownedClips = new List<AudioClip>();
        private float nextAccent;
        public HorrorAudioProfile Profile => profile;
        public float PursuitMix => pursuit != null ? pursuit.volume : 0f;
        private int next;
        private static readonly float[] SuccessNotes = { 261.63f, 329.63f, 392f, 523.25f };

        private void Awake()
        {
            Instance = this;
            foreach (SoundCue cue in System.Enum.GetValues(typeof(SoundCue)))
            {
                var clip = MakeClip(cue);
                clips[cue] = clip;
                ownedClips.Add(clip);
            }
            pool = new AudioSource[16];
            for (int i = 0; i < pool.Length; i++)
            {
                var source = new GameObject("Spatial voice " + i);
                source.transform.SetParent(transform);
                pool[i] = source.AddComponent<AudioSource>();
                pool[i].spatialBlend = 1;
                pool[i].minDistance = 1.5f;
                pool[i].maxDistance = 27;
                pool[i].rolloffMode = AudioRolloffMode.Linear;
                pool[i].playOnAwake = false;
            }
            ui = gameObject.AddComponent<AudioSource>();
            ui.ignoreListenerPause = true;
            ui.playOnAwake = false;
            ambience = ContinuousSource();
            tension = ContinuousSource();
            pursuit = ContinuousSource();
        }

        private AudioSource ContinuousSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.loop = true; source.volume = 0; source.playOnAwake = false;
            source.ignoreListenerPause = true;
            return source;
        }

        public void Initialize(HorrorAudioProfile levelProfile)
        {
            profile = levelProfile;
            if (profile != null)
            {
                Assign(SoundCue.Creature, profile.creatureCall);
                Assign(SoundCue.Danger, profile.detectionStinger);
                Assign(SoundCue.Caught, profile.captureStinger);
                Assign(SoundCue.Rewind, profile.rewindSweep);
                Assign(SoundCue.Alarm, profile.alarmPulse);
                Assign(SoundCue.Impact, profile.distantImpact);
            }
            ambience.clip = profile != null ? profile.roomTone : null;
            if (ambience.clip == null)
            {
                ambience.clip = MakeAmbience();
                ownedClips.Add(ambience.clip);
            }
            tension.clip = profile != null ? profile.tensionBed : null;
            pursuit.clip = profile != null ? profile.pursuitBed : null;
            ambience.Play();
            if (tension.clip != null) tension.Play();
            if (pursuit.clip != null) pursuit.Play();
            nextAccent = Time.unscaledTime + 12f;
        }

        private void Assign(SoundCue cue, AudioClip clip) { if (clip != null) clips[cue] = clip; }

        public void PlayScare(bool fatal)
        {
            if (ui == null) return;
            ui.Stop();
            pursuit.volume = 0;
            tension.volume = 0;
            ambience.volume *= 0.1f;
            ui.PlayOneShot(clips[fatal ? SoundCue.Caught : SoundCue.Danger], profile != null ? profile.scareVolume : 0.8f);
        }

        public void ResetForLoop()
        {
            if (pool != null) foreach (var source in pool) source.Stop();
            if (ui != null) ui.Stop();
            if (tension != null) tension.volume = 0;
            if (pursuit != null) pursuit.volume = 0;
            nextAccent = Time.unscaledTime + 12f;
        }

        public void PlayAt(SoundCue cue, Vector3 position, float volume = 0.55f)
        {
            if (pool == null) return;
            var source = pool[next++ % pool.Length];
            source.transform.position = position;
            source.pitch = cue == SoundCue.Footstep || cue == SoundCue.MonsterStep ? Random.Range(0.88f, 1.13f) : 1;
            source.clip = clips[cue];
            // Relay branches are over 60m apart along the corridors; the sealed-door impact must carry across the station.
            source.maxDistance = cue == SoundCue.Impact ? 75f : 27f;
            source.volume = volume;
            source.Play();
        }

        public void PlayUIClip(AudioClip clip, float volume = 0.8f) { if (ui != null && clip != null) ui.PlayOneShot(clip, volume); }

        public void PlayUI(SoundCue cue) { if (ui != null) ui.PlayOneShot(clips[cue], 0.6f); }

        private static AudioClip MakeClip(SoundCue cue)
        {
            const int rate = 22050;
            float duration = cue == SoundCue.Rewind ? 1.3f : cue == SoundCue.Success ? 2.4f
                : cue == SoundCue.Creature ? 1.3f : cue == SoundCue.MonsterStep ? 0.55f : cue == SoundCue.Door ? 0.8f : cue == SoundCue.Alarm ? 0.65f : 0.24f;
            float[] data = new float[(int)(duration * rate)];
            var random = new System.Random(51 + (int)cue);
            float filtered = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, p = t / duration;
                float noise = (float)random.NextDouble() * 2 - 1;
                filtered = Mathf.Lerp(filtered, noise, 0.1f);
                float fade = Mathf.Min(t * 80, 1f) * Mathf.Pow(1 - p, 1.8f);
                float tone;
                switch (cue)
                {
                    case SoundCue.Footstep: tone = filtered * 2.8f + Mathf.Sin(t * 260) * Mathf.Exp(-t * 35); break;
                    case SoundCue.MonsterStep:
                        // Heavy wet thud: low body drop plus a short slap of filtered noise and a faint dragged scrape.
                        tone = Mathf.Sin(2 * Mathf.PI * (62f - 30f * t) * t) * 2.2f * Mathf.Exp(-t * 9f)
                            + filtered * 1.6f * Mathf.Exp(-t * 22f)
                            + filtered * 0.35f * Mathf.Exp(-Mathf.Abs(t - 0.28f) * 14f);
                        break;
                    case SoundCue.EchoStep: tone = filtered + Mathf.Sin(t * 1300) * 0.12f; break;
                    case SoundCue.Door: tone = filtered * 2 + Mathf.Sin(t * 320) * 0.15f; break;
                    case SoundCue.Alarm: tone = Mathf.Sin(2 * Mathf.PI * (600 * t + 160 * t * t)) * 0.6f; break;
                    case SoundCue.Rewind: tone = filtered * 1.5f + Mathf.Sin(2 * Mathf.PI * (700 * t - 200 * t * t)) * 0.4f; break;
                    case SoundCue.Creature: tone = filtered * 2 + Mathf.Sin(t * 160 + Mathf.Sin(t * 34) * 2) * 0.3f; break;
                    case SoundCue.Danger: case SoundCue.Caught: tone = Mathf.Sin(t * 420) * 0.5f + filtered * 2; break;
                    case SoundCue.Success:
                        int note = Mathf.Min((int)(t / 0.3f), 3);
                        float hz = SuccessNotes[note];
                        tone = Mathf.Sin(2 * Mathf.PI * hz * t) * 0.35f;
                        break;
                    default: tone = Mathf.Sin(t * (cue == SoundCue.Switch ? 2400 : 4200)) * 0.35f + filtered * 0.15f; break;
                }
                data[i] = Mathf.Clamp(tone * fade * 0.55f, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("EchoLab " + cue, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeAmbience()
        {
            const int rate = 22050;
            var data = new float[rate * 8];
            var random = new System.Random(161);
            float filtered = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                filtered = Mathf.Lerp(filtered, (float)random.NextDouble() * 2 - 1, 0.015f);
                float fade = Mathf.Min(Mathf.Min(t, 8 - t), 1);
                data[i] = (Mathf.Sin(t * Mathf.PI * 2 * 48) * 0.18f + Mathf.Sin(t * Mathf.PI * 2 * 72) * 0.08f + filtered * 0.5f) * fade;
            }
            var clip = AudioClip.Create("Ventilation and temporal resonance", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Update()
        {
            var game = EchoGame.Instance;
            bool playing = game != null && game.IsPlaying;
            bool paused = !playing;
            foreach (var source in pool) if (paused) source.Pause(); else source.UnPause();
            float suspense = playing ? Mathf.Clamp01(game.monster.Suspicion * 0.9f
                + (game.Player.transform.position.z > 22 ? 0.4f : 0.08f)
                + (game.Relays != null ? game.Relays.SequenceStep * 0.12f : 0)
                + (game.Remaining < 20 ? 0.3f : 0f)) : 0;
            bool chasing = playing && game.monster.State == MonsterState.Chase;
            bool scare = game != null && game.Phase == GamePhase.Scare;
            float fade = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3.5f);
            float roomGain = (profile != null ? profile.roomVolume : 0.2f) * (playing ? 1f : scare ? 0.08f : 0.38f);
            ambience.volume = Mathf.Lerp(ambience.volume, roomGain, fade);
            tension.volume = Mathf.Lerp(tension.volume, (profile != null ? profile.tensionVolume : 0f) * suspense, fade);
            pursuit.volume = Mathf.Lerp(pursuit.volume, chasing ? (profile != null ? profile.pursuitVolume : 0.45f) : 0f, fade);
            if (playing && profile != null && Time.unscaledTime > nextAccent && !game.EscapeUnlocked)
            {
                nextAccent = Time.unscaledTime + Random.Range(14f, 23f);
                var clip = suspense > 0.4f && Random.value > 0.45f ? profile.breathing : profile.distantImpact;
                if (clip != null)
                {
                    var voice = pool[next++ % pool.Length];
                    voice.transform.position = game.Player.transform.position + game.Player.transform.forward * 5f
                        + game.Player.transform.right * (Random.value > 0.5f ? 4f : -4f);
                    voice.clip = clip; voice.pitch = Random.Range(0.91f, 1.04f);
                    voice.maxDistance = 27f;
                    voice.volume = 0.25f; voice.Play();
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // Profile clips are project assets shared across scenes. Only destroy clips synthesized at runtime.
            foreach (var clip in ownedClips) if (clip != null) Destroy(clip);
        }
    }
}
