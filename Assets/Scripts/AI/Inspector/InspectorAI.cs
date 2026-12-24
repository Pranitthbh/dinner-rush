using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Health Inspector AI = Finite State Machine + sight perception + memory.
    ///
    ///   FSM:  Patrol -> Inspect -> Penalise -> (back to Patrol), and Distracted when the player presses F.
    ///
    ///   SIGHT: a problem (rat, spill, dirty plate) is seen when it is
    ///            1. within viewDistance,
    ///            2. inside the view cone (viewHalfAngle either side of the facing direction), and
    ///            3. not hidden behind a wall or tall furniture (Physics.Linecast at eye height).
    ///
    ///   MEMORY: the inspector remembers every problem it has penalised and when. The same problem is
    ///           only penalised again if it is still there RatingConfig.repenaliseDelay (10) seconds later.
    ///           It also remembers WHERE problems were and walks back to check those places.
    ///
    /// The states live in InspectorStates.cs.
    /// </summary>
    [RequireComponent(typeof(PathAgent))]
    public class InspectorAI : AICharacter
    {
        public static InspectorAI Instance { get; private set; }

        /// <summary>What the inspector remembers about one problem.</summary>
        public class ProblemMemory
        {
            public IInspectable problem;
            public ProblemType type;
            public Vector3 position;
            public float lastPenaltyTime;
            public float lastCheckedTime;
        }

        public GameConfig config;

        [Header("Sight")]
        public float viewDistance = 6.5f;
        [Tooltip("Half of the view cone angle in degrees.")]
        public float viewHalfAngle = 40f;
        public float eyeHeight = 1.4f;
        [Tooltip("Layers that block the line of sight (walls, tall furniture).")]
        public LayerMask sightBlockers;

        [Header("Timing")]
        [Tooltip("Seconds the inspector looks at a problem before writing it up. The player can still fix it in this time.")]
        public float inspectSeconds = 2f;
        public float penaliseSeconds = 0.9f;
        public float lookAroundSeconds = 1.2f;
        [Tooltip("How long a place where a problem was seen stays on the inspector's revisit list.")]
        public float memorySeconds = 60f;

        [Header("Visual")]
        public GameObject visualRoot;
        public ViewConeVisual coneVisual;

        // ---- components / state ----
        public PathAgent Agent { get; private set; }
        public CharacterAnimator Anim { get; private set; }
        public WorldIndicator Indicator { get; private set; }

        readonly StateMachine fsm = new StateMachine();
        public State PatrolState, InspectState, PenaliseState, DistractedState;

        /// <summary>Problem currently being looked at.</summary>
        public IInspectable Target;
        public readonly List<ProblemMemory> Memory = new List<ProblemMemory>();
        float[] patrolLastVisit;

        float arrivalTimer;
        float distractCooldown;
        public bool HasArrived { get; private set; }
        public bool IsDistracted => fsm.Current == DistractedState;
        /// <summary>Seconds until the player can distract the inspector again.</summary>
        public float DistractCooldownRemaining => distractCooldown;

        public override string DebugState =>
            !HasArrived ? "Inspector: arriving soon" :
            "FSM: " + fsm.CurrentName + " | remembers " + Memory.Count;
        public override Color DebugColor => new Color(1f, 0.4f, 0.4f);

        void Awake()
        {
            Instance = this;
            Agent = GetComponent<PathAgent>();
            Anim = GetComponent<CharacterAnimator>();
            PatrolState = new InspectorPatrolState(this);
            InspectState = new InspectorInspectState(this);
            PenaliseState = new InspectorPenaliseState(this);
            DistractedState = new InspectorDistractedState(this);
        }

        void Start()
        {
            if (UIManager.Instance != null)
            {
                Indicator = UIManager.Instance.CreateIndicator(transform, new Vector3(0f, 2.2f, 0f));
                Indicator.Show(false);
            }
            SetVisible(false);
        }

        /// <summary>Start of a night: the inspector walks in through the front door a few seconds later.</summary>
        public void ResetForNight()
        {
            fsm.ChangeState(null);
            Memory.Clear();
            Target = null;
            distractCooldown = 0f;
            arrivalTimer = config.inspectorArrivalDelay;
            HasArrived = false;
            int n = Restaurant.Instance.patrolPoints.Length;
            patrolLastVisit = new float[n];
            // The waypoints form a loop through the whole restaurant. Start the loop at a random waypoint
            // each night; "least recently visited first" then keeps the inspector going round the loop.
            int first = Random.Range(0, n);
            for (int i = 0; i < n; i++) patrolLastVisit[(first + i) % n] = -1000f + i;
            Transform start = Restaurant.Instance.inspectorStart;
            Agent.Warp(start.position, start.rotation);
            if (Indicator != null) Indicator.Show(false);
            SetVisible(false);
        }

        void SetVisible(bool visible)
        {
            if (visualRoot != null) visualRoot.SetActive(visible);
            if (coneVisual != null) coneVisual.gameObject.SetActive(visible);
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            float dt = Time.deltaTime;

            if (!HasArrived)
            {
                arrivalTimer -= dt;
                if (arrivalTimer > 0f) return;
                HasArrived = true;
                SetVisible(true);
                if (UIManager.Instance != null)
                    UIManager.Instance.ShowTextPopup("Inspector!", new Color(1f, 0.4f, 0.4f), transform.position + Vector3.up * 2f);
                fsm.ChangeState(PatrolState);
            }

            if (distractCooldown > 0f) distractCooldown -= dt;
            ForgetOldMemories();
            fsm.Tick(dt);
        }

        public void ChangeState(State s) { fsm.ChangeState(s); }
        public float TimeInState => fsm.TimeInState;

        // =====================================================================
        //  PERCEPTION
        // =====================================================================

        /// <summary>View cone + line-of-sight test.</summary>
        public bool CanSee(Vector3 point)
        {
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 to = point - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > viewDistance) return false;                                           // 1. distance
            if (dist > 0.6f && Vector3.Angle(transform.forward, to) > viewHalfAngle) return false;   // 2. cone
            // 3. line of sight: a ray at eye height, so low furniture (tables, counters) does not block the view.
            Vector3 targetAtEye = new Vector3(point.x, eye.y, point.z);
            return !Physics.Linecast(eye, targetAtEye, sightBlockers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Looks for a visible problem that may be penalised now
        /// (never penalised, or penalised more than repenaliseDelay seconds ago).
        /// </summary>
        public IInspectable ScanForProblem()
        {
            float delay = RatingManager.Instance.config.repenaliseDelay;
            IInspectable best = null;
            float bestDist = float.MaxValue;

            foreach (IInspectable p in ProblemRegistry.All)
            {
                if (!p.IsProblemActive || !CanSee(p.Position)) continue;

                ProblemMemory m = Recall(p);
                if (m != null)
                {
                    m.position = p.Position;                              // keep the remembered place up to date
                    m.lastCheckedTime = Time.time;
                    if (Time.time - m.lastPenaltyTime < delay) continue;  // already written up recently
                }

                float d = (p.Position - transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        // =====================================================================
        //  MEMORY
        // =====================================================================

        public ProblemMemory Recall(IInspectable p)
        {
            foreach (var m in Memory) if (m.problem == p) return m;
            return null;
        }

        /// <summary>Write the problem up: apply the rating penalty and remember it.</summary>
        public void Penalise(IInspectable p)
        {
            ProblemMemory m = Recall(p);
            if (m == null)
            {
                m = new ProblemMemory { problem = p, type = p.ProblemType };
                Memory.Add(m);
            }
            m.position = p.Position;
            m.lastPenaltyTime = Time.time;
            m.lastCheckedTime = Time.time;
            RatingManager.Instance.ApplyInspectorPenalty(p.ProblemType, p.Position);
        }

        void ForgetOldMemories()
        {
            Memory.RemoveAll(m => Time.time - m.lastPenaltyTime > memorySeconds);
        }

        /// <summary>A remembered problem spot that is worth walking back to (not checked for a while).</summary>
        public ProblemMemory FindSpotToRecheck()
        {
            float delay = RatingManager.Instance.config.repenaliseDelay;
            ProblemMemory best = null;
            foreach (var m in Memory)
            {
                if (Time.time - m.lastCheckedTime < delay) continue;
                if (m.type == ProblemType.Rat && !m.problem.IsProblemActive) continue;   // the rat is gone: nothing to see
                if (best == null || m.lastCheckedTime < best.lastCheckedTime) best = m;
            }
            return best;
        }

        // =====================================================================
        //  PATROL ROUTE: always go to the waypoint that has not been visited for the longest time,
        //  so every area of the restaurant keeps getting checked.
        // =====================================================================

        public Vector3 NextPatrolPoint()
        {
            Transform[] pts = Restaurant.Instance.patrolPoints;
            int best = 0;
            for (int i = 1; i < pts.Length; i++)
                if (patrolLastVisit[i] < patrolLastVisit[best]) best = i;
            patrolLastVisit[best] = Time.time;
            return pts[best].position;
        }

        // =====================================================================
        //  PLAYER INTERACTION
        // =====================================================================

        public bool CanBeDistracted => HasArrived && distractCooldown <= 0f && !IsDistracted;

        /// <summary>Player pressed F next to the inspector. Returns true when the distraction worked.</summary>
        public bool TryDistract()
        {
            if (!CanBeDistracted) return false;
            distractCooldown = config.distractCooldown + config.distractDuration;   // cooldown starts after the chat ends
            fsm.ChangeState(DistractedState);
            return true;
        }

        protected override void OnDrawGizmos()
        {
            base.OnDrawGizmos();
            if (!Application.isPlaying || !HasArrived) return;

            // Debug gizmo: view cone (yellow normally, red while looking at a problem).
            Color c = Target != null ? Color.red : Color.yellow;
            DebugDraw.Cone(transform.position + Vector3.up * 0.1f, transform.forward, viewHalfAngle, viewDistance, c);

            // Line of sight to the current target.
            if (Target != null && Target.IsProblemActive)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position + Vector3.up * eyeHeight, Target.Position);
            }

            // Remembered problems: a marker where each one was seen.
            foreach (var m in Memory)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.8f);
                Gizmos.DrawWireCube(m.position + Vector3.up * 0.15f, Vector3.one * 0.3f);
                DebugDraw.Label(m.position + Vector3.up * 0.6f,
                    "remembered " + m.type + " (" + (Time.time - m.lastPenaltyTime).ToString("0") + "s ago)", Gizmos.color);
            }
        }
    }
}
