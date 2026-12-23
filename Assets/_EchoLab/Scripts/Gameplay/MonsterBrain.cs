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
        [Range(2, 10)] public float sightRange = 6f;
        [Range(20, 130)] public float fieldOfView = 80f;

        public static float ChaseSpeed(float sprint, Difficulty difficulty)
        {
            float ratio = difficulty == Difficulty.Easy ? .75f : difficulty == Difficulty.Hard ? 1.2f : 1f;
            return sprint * ratio;
        }

        public bool CanSee(Vector3 feet)
        {
            Vector3 offset = feet - transform.position;
            offset.y = 0;
            if (offset.sqrMagnitude > sightRange * sightRange || offset.sqrMagnitude < .0001f) return false;
            if (Vector3.Angle(transform.forward, offset) > fieldOfView * .5f) return false;
            return !Physics.Linecast(transform.position + Vector3.up * 1.55f, feet + Vector3.up * 1.25f,
                1 << 0, QueryTriggerInteraction.Ignore);
        }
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

        public void Pursue()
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
            if (game == null || !game.InControl || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (State == MonsterState.Dormant) { agent.isStopped = true; return; }
            agent.isStopped = false;
            stateTime += Time.deltaTime;
            Transform target = game.Player.transform;
            float distance = Vector3.Distance(transform.position, target.position);
            float chaseSpeed = ChaseSpeed(game.Player.SprintSpeed, EchoGame.Mode);
            bool visible = game.Lab.ActiveCreature && !game.Hideout && CanSee(target.position);
            Suspicion = Mathf.MoveTowards(Suspicion, visible ? 1 : 0, Time.deltaTime / (visible ? 1.05f : 1.5f));
            if (visible)
            {
                lastKnown = target.position;
                lostSight = 0f;
                if (Suspicion >= 0.99f && State != MonsterState.Chase) ChangeState(MonsterState.Chase);
            }
            else lostSight += Time.deltaTime;

            if (State == MonsterState.Chase)
            {
                agent.speed = chaseSpeed;
                Navigate(lastKnown);
                if (visible && distance < 1.15f) game.Lose();
                if (!visible && (lostSight > 2.5f || Vector3.Distance(transform.position,lastKnown) < 1f))
                    ChangeState(MonsterState.Search);
            }
            else if (State == MonsterState.Investigate)
            {
                agent.speed = chaseSpeed * .55f;
                Navigate(lastKnown);
                if (stateTime > 8 || (stateTime > 1 && !agent.pathPending && agent.remainingDistance < 1f))
                    ChangeState(MonsterState.Search);
            }
            else if (State == MonsterState.Search)
            {
                agent.speed = chaseSpeed * .35f;
                if (stateTime < 2 && Vector3.Distance(transform.position,lastKnown) > 1.2f)
                    Navigate(lastKnown);
                else
                {
                    if (agent.hasPath) agent.ResetPath();
                    transform.Rotate(0, 85f * Time.deltaTime, 0);
                }
                if (stateTime > 6) ChangeState(MonsterState.Patrol);
            }
            else if (patrolPoints != null && patrolPoints.Length > 0)
            {
                agent.speed = chaseSpeed * .32f;
                Navigate(patrolPoints[patrolIndex].position);
                if (Vector3.Distance(transform.position,patrolPoints[patrolIndex].position) < .8f)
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
                animator.speed = Mathf.Clamp(smoothSpeed / 3.6f, 1f, 1.6f);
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
            if (State == MonsterState.Chase || State == MonsterState.Dormant || !isActiveAndEnabled) return;
            var level = EchoGame.Instance;
            if (level == null || !level.InControl || !level.Lab.ActiveCreature) return;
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
