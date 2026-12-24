using UnityEngine;

namespace DinnerRush
{
    // The four states of the inspector FSM:  Patrol -> Inspect -> Penalise,  plus Distracted.

    public abstract class InspectorState : State
    {
        protected readonly InspectorAI ai;
        protected InspectorState(InspectorAI inspector) { ai = inspector; }

        /// <summary>Shows "?", "!" or "..." above the inspector's head.</summary>
        protected void SetIcon(string text, Color color)
        {
            if (ai.Indicator == null) return;
            bool show = !string.IsNullOrEmpty(text);
            ai.Indicator.Show(show);
            if (show) { ai.Indicator.SetIcon(null); ai.Indicator.HideBar(); ai.Indicator.SetLabel(text, color); }
        }
    }

    /// <summary>
    /// PATROL: walk from waypoint to waypoint (least recently visited first), looking around at each stop.
    /// Remembered problem spots are revisited. Scans for problems the whole time.
    /// </summary>
    public class InspectorPatrolState : InspectorState
    {
        float lookTimer;
        float lookDirection = 1f;

        public InspectorPatrolState(InspectorAI inspector) : base(inspector) { }
        public override string Name => "Patrol";

        public override void Enter()
        {
            SetIcon("", Color.white);
            ai.Target = null;
            lookTimer = 0f;
            PickDestination();
        }

        void PickDestination()
        {
            // Memory first: go back to where a problem was and see whether it has been dealt with.
            InspectorAI.ProblemMemory spot = ai.FindSpotToRecheck();
            if (spot != null)
            {
                spot.lastCheckedTime = Time.time;
                ai.Agent.SetDestination(spot.position);
            }
            else
            {
                ai.Agent.SetDestination(ai.NextPatrolPoint());
            }
        }

        public override void Tick(float dt)
        {
            // Perception runs every frame while patrolling.
            IInspectable problem = ai.ScanForProblem();
            if (problem != null)
            {
                ai.Target = problem;
                ai.ChangeState(ai.InspectState);
                return;
            }

            if (ai.Agent.IsMoving) return;

            // Arrived: sweep the view cone left and right before moving on.
            lookTimer += dt;
            ai.transform.Rotate(0f, 90f * lookDirection * dt, 0f);
            if (lookTimer > ai.lookAroundSeconds * 0.5f) lookDirection = -1f;
            if (lookTimer >= ai.lookAroundSeconds)
            {
                lookTimer = 0f;
                lookDirection = 1f;
                PickDestination();
            }
        }
    }

    /// <summary>
    /// INSPECT: stop and stare at the problem. If it is still there (and still visible) when the timer
    /// runs out the inspector penalises it. If the waiter cleans it or the rat escapes first: no penalty.
    /// </summary>
    public class InspectorInspectState : InspectorState
    {
        float lostSightTimer;

        public InspectorInspectState(InspectorAI inspector) : base(inspector) { }
        public override string Name => "Inspect " + (ai.Target != null ? ai.Target.ProblemType.ToString() : "");

        public override void Enter()
        {
            ai.Agent.Stop();
            lostSightTimer = 0f;
            SetIcon("?", new Color(1f, 0.85f, 0.2f));
        }

        public override void Tick(float dt)
        {
            IInspectable t = ai.Target;
            if (t == null || !t.IsProblemActive) { ai.ChangeState(ai.PatrolState); return; }   // fixed in time

            ai.Agent.FaceDirection(t.Position - ai.transform.position);

            // Lost sight of it (a rat ran behind a wall): give up after a moment.
            lostSightTimer = ai.CanSee(t.Position) ? 0f : lostSightTimer + dt;
            if (lostSightTimer > 0.6f) { ai.ChangeState(ai.PatrolState); return; }

            if (ai.TimeInState >= ai.inspectSeconds) ai.ChangeState(ai.PenaliseState);
        }
    }

    /// <summary>PENALISE: write the problem up. The rating drops and the problem is stored in memory.</summary>
    public class InspectorPenaliseState : InspectorState
    {
        public InspectorPenaliseState(InspectorAI inspector) : base(inspector) { }
        public override string Name => "Penalise";

        public override void Enter()
        {
            SetIcon("!", new Color(0.95f, 0.25f, 0.2f));
            if (ai.Anim != null) ai.Anim.PlayOnce("interact-right", ai.penaliseSeconds);
            if (ai.Target != null && ai.Target.IsProblemActive) ai.Penalise(ai.Target);
        }

        public override void Tick(float dt)
        {
            if (ai.TimeInState >= ai.penaliseSeconds) ai.ChangeState(ai.PatrolState);
        }
    }

    /// <summary>
    /// DISTRACTED: the player is chatting to the inspector. It stands still, faces the player and
    /// does not look for problems, which buys time to clean up.
    /// </summary>
    public class InspectorDistractedState : InspectorState
    {
        public InspectorDistractedState(InspectorAI inspector) : base(inspector) { }
        public override string Name => "Distracted";

        public override void Enter()
        {
            ai.Agent.Stop();
            ai.Target = null;
            SetIcon("...", new Color(0.5f, 0.8f, 1f));
            if (ai.Anim != null) ai.Anim.PlayOnce("emote-yes", ai.config.distractDuration);
        }

        public override void Tick(float dt)
        {
            if (PlayerController.Instance != null)
                ai.Agent.FaceDirection(PlayerController.Instance.transform.position - ai.transform.position);
            if (ai.TimeInState >= ai.config.distractDuration) ai.ChangeState(ai.PatrolState);
        }
    }
}
