using UnityEngine;
using UnityEngine.AI;

namespace EchoLab.Gameplay
{
    public enum MonsterState { Patrol, Investigate, Chase, Search, Dormant }

    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class MonsterBrain : MonoBehaviour
    {
        public Transform[] patrolPoints;
        public Transform home;
        public bool assistMode = true;
        public MonsterState State { get; private set; }
        public float Suspicion { get; private set; }
        public bool IsDistracted => State == MonsterState.Investigate;
        private NavMeshAgent agent;
        private Animator animator;
        private Vector3 lastKnown;
        private int patrolIndex;
        private float lostSight, stateTime, nextPath, nextBreath;
        private float noisePriority, noisePriorityUntil;
        private bool initialized;
        private float smoothSpeed, stepDistance;
        private Light glow;

        public void BeginRelayPursuit()
        {
            lastKnown = EchoGame.Instance.Player.transform.position;
            lostSight = 0;
            ChangeState(MonsterState.Chase);
        }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            CreateDreadGlow();
            initialized = true;
        }

        public void ResetForLoop()
        {
            if (!initialized) Awake();
            if (agent == null || home == null) return;
            agent.enabled = false;
            transform.SetPositionAndRotation(home.position, home.rotation);
            agent.enabled = true;
            if (agent.isOnNavMesh) { agent.Warp(home.position); agent.ResetPath(); agent.isStopped = false; }
            patrolIndex = 0;
            Suspicion = lostSight = stateTime = nextPath = 0f;
            noisePriority = noisePriorityUntil = 0f;
            State = MonsterState.Patrol;
        }

        private void Update()
        {
            var game = EchoGame.Instance;
            if (game == null || !game.IsPlaying || agent == null || !agent.isOnNavMesh) return;
            if (State == MonsterState.Dormant) { agent.isStopped = true; return; }
            agent.isStopped = false;
            stateTime += Time.deltaTime;
            Transform target = game.Player.transform;
            float distance = Vector3.Distance(transform.position, target.position);
            // The containment gate bounds the creature's territory; the teaching areas stay safe.
            bool relayHunt = game.Relays != null && game.Relays.Hunting;
            bool inTerritory = relayHunt || (game.CreatureSealed ? false : game.Calls != null ? game.Calls.InTerritory(target.position)
                : game.Relays == null && target.position.z > 25f && target.position.z < 41f);
            Vector3 toPlayer = target.position + Vector3.up * 1.2f - (transform.position + Vector3.up * 1.5f);
            bool visible = inTerritory && distance < (assistMode ? 8f : 11f)
                && (distance < 2.6f || Vector3.Angle(transform.forward, toPlayer) < 52f)
                && !Physics.Linecast(transform.position + Vector3.up * 1.5f, target.position + Vector3.up * 1.2f,
                    1 << 0, QueryTriggerInteraction.Ignore);
            Suspicion = Mathf.MoveTowards(Suspicion, visible ? 1 : 0, Time.deltaTime / (visible ? (assistMode ? 1.2f : 0.65f) : 2f));
            if (visible)
            {
                lastKnown = target.position;
                lostSight = 0f;
                if (Suspicion >= 0.99f && State != MonsterState.Chase) ChangeState(MonsterState.Chase);
            }
            else lostSight += Time.deltaTime;

            if (State == MonsterState.Chase)
            {
                if (relayHunt) { lastKnown = target.position; lostSight = 0; }
                agent.speed = assistMode ? 3.25f : 4.2f;
                Navigate(lastKnown);
                if (inTerritory && distance < 1.15f) game.Lose(game.Calls != null ? game.Calls.FailureReason(true) : relayHunt
                    ? "Sinh vật đã bắt kịp bạn. Sau khi C sáng xanh, giữ Shift chạy thẳng theo đèn xanh đến thang máy."
                    : "Sinh vật đã bắt được bạn. Đi bộ để giảm tiếng động và dùng báo động để dẫn nó sang trái.");
                if (!inTerritory || lostSight > 3.5f) ChangeState(MonsterState.Search);
            }
            else if (State == MonsterState.Investigate)
            {
                agent.speed = 2.5f;
                Navigate(lastKnown);
                if (stateTime > 5.5f && !agent.pathPending && agent.remainingDistance < 1f) ChangeState(MonsterState.Search);
            }
            else if (State == MonsterState.Search)
            {
                agent.speed = 1.6f;
                if (!agent.pathPending && agent.remainingDistance < 0.6f) transform.Rotate(0, 45f * Time.deltaTime, 0);
                if (stateTime > 5f) ChangeState(MonsterState.Patrol);
            }
            else if (patrolPoints != null && patrolPoints.Length > 0)
            {
                agent.speed = 1.45f;
                Navigate(patrolPoints[patrolIndex].position);
                if (!agent.pathPending && agent.remainingDistance < 0.65f)
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            }
            UpdateLocomotion();
            UpdateGlow(distance);
            if (distance < 13f && Time.time > nextBreath)
            {
                // Breathing comes faster and louder the closer it gets.
                float closeness = Mathf.Clamp01(1f - distance / 13f);
                nextBreath = Time.time + Mathf.Lerp(State == MonsterState.Chase ? 3.4f : 6.5f, State == MonsterState.Chase ? 1.8f : 3.5f, closeness);
                EchoAudio.Instance?.PlayAt(SoundCue.Creature, transform.position,
                    (State == MonsterState.Chase ? 0.38f : 0.25f) + closeness * 0.35f);
            }
        }

        /// <summary>A faint blood-red glow that lets the player spot the creature in the dark before it spots them.</summary>
        private void CreateDreadGlow()
        {
            var glowObject = new GameObject("Dread glow");
            glowObject.transform.SetParent(transform, false);
            glowObject.transform.localPosition = new Vector3(0f, 1.55f, 0.25f);
            glow = glowObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.1f, 0.04f);
            glow.range = 4f;
            glow.intensity = 0.5f;
            glow.shadows = LightShadows.None;
        }

        private void UpdateGlow(float distance)
        {
            if (glow == null) return;
            bool chasing = State == MonsterState.Chase;
            // Irregular pulse; the flicker quickens while hunting.
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * (chasing ? 11f : 3.2f))
                * (0.7f + 0.3f * Mathf.PerlinNoise(Time.time * 7f, 3f));
            float target = chasing ? 1.9f : 0.8f;
            glow.intensity = target * pulse * (State == MonsterState.Dormant ? 0.3f : 1f);
            glow.range = chasing ? 5.5f : 3.8f;
        }

        /// <summary>Feeds the Idle/Walk/Run blend tree from real speed and plants heavy footfalls along the path.</summary>
        private void UpdateLocomotion()
        {
            float speed = agent.velocity.magnitude;
            smoothSpeed = Mathf.MoveTowards(smoothSpeed, speed, 6f * Time.deltaTime);
            if (animator != null)
            {
                animator.speed = 1f;
                animator.SetFloat("Speed", smoothSpeed);
            }
            if (speed < 0.3f) { stepDistance = 0f; return; }
            stepDistance += speed * Time.deltaTime;
            float stride = speed > 2.8f ? 2.4f : 1.7f;
            if (stepDistance < stride) return;
            stepDistance = 0f;
            float near = Mathf.Clamp01(1f - Vector3.Distance(transform.position, EchoGame.Instance.Player.transform.position) / 24f);
            EchoAudio.Instance?.PlayAt(SoundCue.MonsterStep, transform.position, Mathf.Lerp(0.18f, 0.95f, near) * (speed > 2.8f ? 1f : 0.7f));
        }

        private void Navigate(Vector3 destination)
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + 0.18f;
            if (NavMesh.SamplePosition(destination, out var hit, 2f, agent.areaMask)) agent.SetDestination(hit.position);
        }

        private void ChangeState(MonsterState state)
        {
            State = state;
            stateTime = 0;
            nextPath = 0;
            if (state == MonsterState.Chase) EchoGame.Instance?.OnPlayerDetected();
        }

        public void Hear(Vector3 point, float radius)
        {
            if (State == MonsterState.Chase || State == MonsterState.Dormant) return;
            var level = EchoGame.Instance;
            if (level != null && level.CreatureSealed) return;
            if (level != null && level.Calls != null ? !level.Calls.InTerritory(point) : point.z < 23 || point.z > 41) return;
            if (Vector3.Distance(transform.position, point) > radius) return;
            // A persistent alarm remains more salient than a nearby soft footstep. Visual contact still wins.
            if (Time.time < noisePriorityUntil && radius < noisePriority) return;
            noisePriority = radius;
            noisePriorityUntil = Time.time + (radius >= 20f ? 3.5f : 0.8f);
            lastKnown = point;
            ChangeState(MonsterState.Investigate);
        }

        public void StandDown()
        {
            ChangeState(MonsterState.Dormant);
            if (agent != null && agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = true; }
        }
    }
}
