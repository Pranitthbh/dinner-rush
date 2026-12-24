using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Rat AI = steering behaviours + flocking + two senses.
    ///
    /// MOVEMENT (steering): every frame several forces are added together and the rat accelerates
    /// in the resulting direction:
    ///   seek        - towards the next waypoint of an A* path to the current goal
    ///   separation  - away from rats that are too close
    ///   alignment   - match the heading of pack mates
    ///   cohesion    - stay near the centre of the pack
    ///   flee        - away from the player
    ///
    /// SENSES:
    ///   smell - a rat smells food when it is inside the food's smell radius (which grows over time)
    ///   sight - a short view cone in front of the rat (needs a clear line over the floor)
    /// Spills have a much higher "strength" than dirty plates, so they pull rats in strongly.
    ///
    /// STATES: Wander -> SeekFood -> Eat -> ReturnToHole, and Flee whenever the player is close.
    /// A rat that has eaten leaves through the nearest hole on its own.
    /// </summary>
    public class RatAI : AICharacter, IInspectable
    {
        public static readonly List<RatAI> Rats = new List<RatAI>();

        public enum RatState { Wander, SeekFood, Eat, Flee, ReturnToHole }

        [Header("Movement")]
        public float wanderSpeed = 2.2f;
        public float seekSpeed = 3.0f;
        public float fleeSpeed = 4.6f;
        public float acceleration = 14f;

        [Header("Flocking weights")]
        public float seekWeight = 1.0f;
        public float separationWeight = 1.6f;
        public float alignmentWeight = 0.5f;
        public float cohesionWeight = 0.7f;
        public float fleeWeight = 2.5f;
        public float separationRadius = 0.7f;
        public float neighbourRadius = 3f;

        [Header("Senses")]
        public float sightRange = 4f;
        [Tooltip("Half of the view cone angle in degrees.")]
        public float sightHalfAngle = 50f;

        [Header("Eating")]
        public float eatSeconds = 2.5f;
        [Tooltip("A rat that finds no food for this long gives up and goes home.")]
        public float maxWanderSeconds = 16f;

        [Header("Visual")]
        public Transform model;

        public RatState State { get; private set; } = RatState.Wander;
        public RatPack Pack { get; private set; }

        float fleeRadius = 2.6f;
        Vector3 velocity;
        SmellSource food;       // what this rat is going for / eating
        float eatTimer;
        float calmTimer;        // how long the player has been far away while fleeing
        float wanderTimer;      // how long this rat has been exploring without finding food
        bool removed;

        // A* path towards the current goal (re-planned when the goal moves).
        List<Vector3> path;
        int pathIndex;
        Vector3 pathGoal;
        float repathTimer;

        public ProblemType ProblemType => ProblemType.Rat;
        public Vector3 Position => transform.position;
        public bool IsProblemActive => !removed && this != null;

        public override string DebugState => "Rat: " + State + (food != null ? " (food)" : "");
        public override Color DebugColor => State == RatState.Flee ? Color.red : new Color(0.8f, 0.8f, 0.8f);

        protected override void OnEnable() { base.OnEnable(); Rats.Add(this); ProblemRegistry.Register(this); }
        protected override void OnDisable() { base.OnDisable(); Rats.Remove(this); ProblemRegistry.Unregister(this); }

        public void Init(RatPack pack, float fleeRadius)
        {
            Pack = pack;
            pack.Members.Add(this);
            this.fleeRadius = fleeRadius;
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            float dt = Time.deltaTime;

            Vector3 playerPos = PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.one * 999f;
            float playerDist = Flat(playerPos - transform.position).magnitude;

            // ----- state transitions -----
            if (playerDist < fleeRadius && State != RatState.Flee)
            {
                // The player is close: drop everything and run.
                ReleaseFood();
                State = RatState.Flee;
                calmTimer = 0f;
                if (UIManager.Instance != null)
                    UIManager.Instance.ShowTextPopup("Running!", new Color(0.9f, 0.9f, 0.9f), transform.position + Vector3.up * 0.5f);
            }

            Vector3 goal = transform.position;
            float speed = wanderSpeed;

            switch (State)
            {
                case RatState.Wander:
                    goal = Pack.WanderTarget;
                    food = SenseFood();
                    if (food == null && Pack.SharedFood != null) food = Pack.SharedFood;   // follow a pack mate's nose
                    if (food != null)
                    {
                        Pack.SharedFood = food;
                        State = RatState.SeekFood;
                    }
                    // Nothing to eat here: after a while the rat gives up and leaves by itself.
                    wanderTimer += dt;
                    if (wanderTimer > maxWanderSeconds) State = RatState.ReturnToHole;
                    break;

                case RatState.SeekFood:
                    if (food == null) { State = RatState.Wander; break; }   // cleaned up or eaten
                    goal = food.Position;
                    speed = seekSpeed;
                    if (Flat(food.Position - transform.position).magnitude <= food.eatRange)
                    {
                        State = RatState.Eat;
                        eatTimer = 0f;
                    }
                    break;

                case RatState.Eat:
                    velocity = Vector3.zero;
                    if (food == null) { State = RatState.ReturnToHole; break; }
                    eatTimer += dt;
                    Face(food.Position - transform.position, dt);
                    Spill spill = food.GetComponent<Spill>();
                    bool finished = spill != null && spill.Eat(dt);   // rats really remove spills
                    if (finished || eatTimer >= eatSeconds)
                    {
                        food = null;
                        State = RatState.ReturnToHole;   // full: go home alone
                    }
                    Bob(dt, 14f);
                    return;

                case RatState.Flee:
                    {
                        RatHole hole = RatHole.Nearest(transform.position, playerPos, fleeRadius);
                        goal = hole != null ? hole.MouthPosition : transform.position;
                        speed = fleeSpeed;
                        if (hole != null && Flat(goal - transform.position).magnitude < 0.5f) { Despawn(); return; }

                        // If the player gives up the chase the rat calms down and goes back to exploring.
                        calmTimer = playerDist > fleeRadius * 2f ? calmTimer + dt : 0f;
                        if (calmTimer > 1.5f) State = RatState.Wander;
                    }
                    break;

                case RatState.ReturnToHole:
                    {
                        RatHole hole = RatHole.Nearest(transform.position);
                        goal = hole != null ? hole.MouthPosition : transform.position;
                        speed = seekSpeed;
                        if (hole == null || Flat(goal - transform.position).magnitude < 0.5f) { Despawn(); return; }
                    }
                    break;
            }

            // ----- steering -----
            Vector3 steer = SeekAlongPath(goal, dt) * seekWeight;
            bool flocking = State == RatState.Wander || State == RatState.SeekFood;
            steer += Separation() * separationWeight;
            if (flocking)
            {
                steer += Alignment() * alignmentWeight;
                steer += Cohesion() * cohesionWeight;
            }
            if (playerDist < fleeRadius * 1.5f)
                steer += Flat(transform.position - playerPos).normalized * fleeWeight * (State == RatState.Flee ? 1f : 0.5f);

            Vector3 desired = steer.sqrMagnitude > 0.0001f ? steer.normalized * speed : Vector3.zero;
            velocity = Vector3.MoveTowards(velocity, desired, acceleration * dt);
            Move(velocity * dt);
            Face(velocity, dt);
            Bob(dt, velocity.magnitude * 6f);
        }

        // =====================================================================
        //  SENSES
        // =====================================================================

        /// <summary>Returns the most attractive food this rat can smell or see, or null.</summary>
        SmellSource SenseFood()
        {
            SmellSource best = null;
            float bestScore = 0f;
            foreach (var s in SmellSource.All)
            {
                float dist = Flat(s.Position - transform.position).magnitude;
                bool smelled = dist <= s.Radius;      // SMELL: inside the growing smell radius
                bool seen = CanSee(s.Position, dist); // SIGHT: inside the short view cone
                if (!smelled && !seen) continue;

                // Stronger food and closer food is more attractive.
                float score = s.strength / (1f + dist);
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }

        bool CanSee(Vector3 target, float dist)
        {
            if (dist > sightRange) return false;
            Vector3 to = Flat(target - transform.position);
            if (Vector3.Angle(transform.forward, to) > sightHalfAngle) return false;
            // Rats are low: furniture and walls block their view, so test the line over the floor grid.
            return PathGrid.Instance.HasClearLine(transform.position, PathGrid.Instance.NearestWalkablePoint(target));
        }

        // =====================================================================
        //  STEERING BEHAVIOURS
        // =====================================================================

        /// <summary>SEEK: direction towards the next waypoint of an A* path to the goal.</summary>
        Vector3 SeekAlongPath(Vector3 goal, float dt)
        {
            repathTimer -= dt;
            if (path == null || repathTimer <= 0f || (goal - pathGoal).sqrMagnitude > 1f)
            {
                path = AStarPathfinder.FindPath(PathGrid.Instance, transform.position, goal);
                pathIndex = 0;
                pathGoal = goal;
                repathTimer = 1.5f;
            }
            if (path == null) return Vector3.zero;

            // Skip waypoints we have reached.
            while (pathIndex < path.Count && Flat(path[pathIndex] - transform.position).magnitude < 0.35f) pathIndex++;
            if (pathIndex >= path.Count) return Vector3.zero;
            return Flat(path[pathIndex] - transform.position).normalized;
        }

        /// <summary>SEPARATION: push away from every rat that is too close (stronger the closer it is).</summary>
        Vector3 Separation()
        {
            Vector3 force = Vector3.zero;
            foreach (var other in Rats)
            {
                if (other == this) continue;
                Vector3 away = Flat(transform.position - other.transform.position);
                float d = away.magnitude;
                if (d > 0.001f && d < separationRadius) force += away.normalized * (1f - d / separationRadius);
            }
            return force;
        }

        /// <summary>ALIGNMENT: steer towards the average heading of nearby pack mates.</summary>
        Vector3 Alignment()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var other in Pack.Members)
            {
                if (other == this || other == null) continue;
                if ((other.transform.position - transform.position).sqrMagnitude > neighbourRadius * neighbourRadius) continue;
                sum += other.velocity;
                n++;
            }
            return n == 0 ? Vector3.zero : Flat(sum / n).normalized;
        }

        /// <summary>COHESION: steer towards the centre of the pack so the group stays together.</summary>
        Vector3 Cohesion()
        {
            if (Pack.Members.Count <= 1) return Vector3.zero;
            Vector3 toCentre = Flat(Pack.Centre - transform.position);
            return toCentre.magnitude < 0.5f ? Vector3.zero : toCentre.normalized;
        }

        // =====================================================================
        //  MOVEMENT HELPERS
        // =====================================================================

        /// <summary>Moves on the walkable grid; slides along obstacles instead of walking through them.</summary>
        void Move(Vector3 delta)
        {
            PathGrid grid = PathGrid.Instance;
            Vector3 pos = transform.position;
            if (grid.IsWalkableWorld(pos + delta)) { transform.position = pos + delta; return; }
            Vector3 dx = new Vector3(delta.x, 0f, 0f), dz = new Vector3(0f, 0f, delta.z);
            if (grid.IsWalkableWorld(pos + dx)) { transform.position = pos + dx; velocity.z = 0f; }
            else if (grid.IsWalkableWorld(pos + dz)) { transform.position = pos + dz; velocity.x = 0f; }
            else velocity = Vector3.zero;
        }

        void Face(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 720f * dt);
        }

        float bobPhase;
        /// <summary>Tiny procedural scurry animation (the rat model has no skeleton).</summary>
        void Bob(float dt, float rate)
        {
            if (model == null) return;
            bobPhase += dt * rate;
            model.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(bobPhase)) * 0.04f, 0f);
            model.localRotation = Quaternion.Euler(0f, Mathf.Sin(bobPhase * 0.5f) * 6f, 0f);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void ReleaseFood()
        {
            if (Pack != null && Pack.SharedFood == food) Pack.SharedFood = null;
            food = null;
        }

        /// <summary>The rat disappears into a hole.</summary>
        public void Despawn()
        {
            if (removed) return;
            removed = true;
            if (Pack != null) Pack.Members.Remove(this);
            Destroy(gameObject);
        }

        protected override void OnDrawGizmos()
        {
            base.OnDrawGizmos();
            if (!Application.isPlaying) return;
            // Debug gizmos: view cone, flee radius and the A* path being followed.
            DebugDraw.Cone(transform.position + Vector3.up * 0.05f, transform.forward, sightHalfAngle, sightRange, new Color(1f, 1f, 0.3f, 0.7f), 8);
            if (path != null) DebugDraw.Path(transform.position, path, pathIndex, new Color(0.7f, 0.4f, 0.2f));
        }
    }
}
