using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Waiter AI = Behaviour Tree.
    ///
    ///   Selector (priority, re-evaluated every frame)
    ///   |-- 1. Sequence "Deliver food"   : ready plate? -> go to pass -> pick up -> carry (may spill!) -> serve
    ///   |-- 2. Sequence "Clean spill"    : spill on floor? -> walk to it -> clean it
    ///   |-- 3. Sequence "Clear plates"   : dirty plate? -> walk to table -> clear it
    ///   '-- 4. Action   "Return to idle" : walk back to the waiting spot
    ///
    /// The tree is built in BuildTree(). The leaf actions are the methods below it; they share a small
    /// "blackboard" (the private fields: which order / spill / plate this waiter is dealing with).
    /// Orders, spills and plates are "claimed" so two waiters never go for the same thing.
    /// </summary>
    [RequireComponent(typeof(PathAgent))]
    public class WaiterAI : AICharacter
    {
        public static readonly List<WaiterAI> Waiters = new List<WaiterAI>();

        public GameConfig config;
        [Tooltip("Where this waiter waits when there is nothing to do.")]
        public Transform idlePoint;
        [Tooltip("Where a carried plate is held.")]
        public Transform carryAnchor;
        [Tooltip("Offset from the shared pass pick-up point so two waiters do not stand inside each other.")]
        public Vector3 passStandOffset;

        PathAgent agent;
        CharacterAnimator anim;
        BTNode tree;

        // ---- blackboard ----
        Order order;              // order being delivered
        GameObject carriedPlate;  // plate in hand
        bool willSpill;           // decided at pick-up: will this delivery end on the floor?
        float spillAtDistance;    // odometer reading at which the plate is dropped
        Spill spill;              // spill being cleaned
        DirtyPlate dirtyPlate;    // plate being cleared
        float actionTimer;        // progress of the current timed action
        bool moveIssued;          // has the current "walk to" step already planned its path?
        Vector3 moveTarget;

        public override string DebugState => "BT: " + (tree != null ? tree.ActiveName : "-");
        public override Color DebugColor => new Color(0.4f, 0.8f, 1f);

        void Awake()
        {
            agent = GetComponent<PathAgent>();
            anim = GetComponent<CharacterAnimator>();
            BuildTree();
        }

        protected override void OnEnable() { base.OnEnable(); Waiters.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Waiters.Remove(this); }

        void BuildTree()
        {
            tree = new BTSelector("Waiter",
                // Priority 1: deliver ready food to the most urgent table.
                new BTSequence("Deliver food", StopDelivery,
                    new BTCondition("Food ready?", FindReadyOrder),
                    new BTAction("Go to pass", GoToPass),
                    new BTAction("Pick up plate", PickUpPlate),
                    new BTAction("Carry to table", CarryToTable),
                    new BTAction("Serve", ServeTable)),

                // Priority 2: clean food spills on the floor.
                new BTSequence("Clean spill", StopCleaning,
                    new BTCondition("Spill on floor?", FindSpill),
                    new BTAction("Go to spill", GoToSpill),
                    new BTAction("Clean spill", CleanSpill)),

                // Priority 3: clear empty plates from tables.
                new BTSequence("Clear plates", StopClearing,
                    new BTCondition("Dirty plate?", FindDirtyPlate),
                    new BTAction("Go to table", GoToDirtyTable),
                    new BTAction("Clear plate", ClearPlate)),

                // Priority 4: nothing to do.
                new BTAction("Return to idle", ReturnToIdle));
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            tree.Tick();
        }

        /// <summary>Back to the idle spot with empty hands (start of a night).</summary>
        public void ResetForNight()
        {
            tree.Abort();
            StopDelivery();
            StopCleaning();
            StopClearing();
            if (idlePoint != null) agent.Warp(idlePoint.position, idlePoint.rotation);
        }

        // =====================================================================
        //  Shared helper: walk to a point with A*. Running while walking.
        // =====================================================================
        BTStatus WalkTo(Vector3 target)
        {
            if (!moveIssued || (moveTarget - target).sqrMagnitude > 0.04f)
            {
                moveIssued = true;
                moveTarget = target;
                if (!agent.SetDestination(target)) { moveIssued = false; return BTStatus.Failure; }
            }
            if (agent.IsMoving) return BTStatus.Running;
            moveIssued = false;
            return BTStatus.Success;
        }

        void StopWalking()
        {
            moveIssued = false;
            agent.Stop();
        }

        // =====================================================================
        //  1. DELIVER FOOD
        // =====================================================================

        /// <summary>Condition: is there a finished plate on the pass? Picks the most urgent one (lowest patience).</summary>
        bool FindReadyOrder()
        {
            order = OrderManager.Instance.FindMostUrgentReadyOrder();
            if (order == null) return false;
            order.ClaimedBy = this;
            return true;
        }

        BTStatus GoToPass()
        {
            if (order.Stage != OrderStage.OnPass) return BTStatus.Failure;   // cancelled while walking
            return WalkTo(Kitchen.Instance.passWaiterPoint.position + passStandOffset);
        }

        BTStatus PickUpPlate()
        {
            if (order.Stage != OrderStage.OnPass) return BTStatus.Failure;

            carriedPlate = Kitchen.Instance.TakeFromPass(order);
            if (carriedPlate == null) return BTStatus.Failure;
            carriedPlate.transform.SetParent(carryAnchor, false);
            carriedPlate.transform.localPosition = Vector3.zero;
            carriedPlate.transform.localRotation = Quaternion.identity;
            order.Stage = OrderStage.Carried;

            // SPILL CHANCE: rolled once per delivery. If it hits, the plate is dropped somewhere
            // between 30% and 75% of the way to the table.
            willSpill = Random.value < config.spillChance;
            spillAtDistance = -1f;
            return BTStatus.Success;
        }

        BTStatus CarryToTable()
        {
            if (order.IsCancelled) return BTStatus.Failure;   // customer walked out: StopDelivery throws the food away

            BTStatus walk = WalkTo(order.Table.servicePoint.position);

            if (willSpill)
            {
                if (spillAtDistance < 0f)
                    spillAtDistance = agent.DistanceTravelled + agent.RemainingDistance * Random.Range(0.3f, 0.75f);
                if (agent.DistanceTravelled >= spillAtDistance)
                {
                    DropFood();
                    return BTStatus.Failure;
                }
            }
            return walk;
        }

        /// <summary>The waiter trips: the food becomes a mess on the floor and the order goes back to the chef.</summary>
        void DropFood()
        {
            Vector3 pos = PathGrid.Instance.NearestWalkablePoint(transform.position + transform.forward * 0.4f);
            var spill = Instantiate(config.spillPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)).GetComponent<Spill>();
            if (RatManager.Instance != null) RatManager.Instance.OnSpill(spill);
            if (UIManager.Instance != null)
                UIManager.Instance.ShowTextPopup("Spilled!", new Color(1f, 0.5f, 0.2f), transform.position + Vector3.up * 1.8f);

            Destroy(carriedPlate);
            carriedPlate = null;
            OrderManager.Instance.Requeue(order);   // chef must cook it again, customer keeps waiting
            order = null;
            StopWalking();
            if (anim != null) anim.PlayOnce("emote-no", 0.8f);
        }

        BTStatus ServeTable()
        {
            if (order.IsCancelled) return BTStatus.Failure;

            // Short "putting the plate down" pause.
            agent.FaceDirection(order.Table.plateAnchor.position - transform.position);
            actionTimer += Time.deltaTime;
            if (actionTimer < 0.4f) return BTStatus.Running;
            actionTimer = 0f;

            GameObject plate = carriedPlate;
            carriedPlate = null;
            order.ClaimedBy = null;
            Order served = order;
            order = null;
            served.Customer.Serve(plate);
            return BTStatus.Success;
        }

        /// <summary>Delivery failed or was interrupted: release the order and get rid of a plate nobody wants.</summary>
        void StopDelivery()
        {
            if (order != null && order.ClaimedBy == this) order.ClaimedBy = null;
            order = null;
            if (carriedPlate != null) Destroy(carriedPlate);
            carriedPlate = null;
            actionTimer = 0f;
            StopWalking();
        }

        // =====================================================================
        //  2. CLEAN SPILLS
        // =====================================================================

        /// <summary>Condition: is there a spill nobody is cleaning? Claims the nearest one.</summary>
        bool FindSpill()
        {
            spill = null;
            float best = float.MaxValue;
            foreach (var s in Spill.All)
            {
                if (!s.IsProblemActive || (s.ClaimedBy != null && s.ClaimedBy != this)) continue;
                if (s.Smell.Age < config.spillNoticeDelay) continue;   // too fresh: nobody has noticed it yet
                float d = (s.Position - transform.position).sqrMagnitude;
                if (d < best) { best = d; spill = s; }
            }
            if (spill == null) return false;
            spill.ClaimedBy = this;
            return true;
        }

        BTStatus GoToSpill()
        {
            if (spill == null || !spill.IsProblemActive) return BTStatus.Failure;   // a rat ate it first
            if ((spill.Position - transform.position).sqrMagnitude < 0.8f * 0.8f) { StopWalking(); return BTStatus.Success; }
            return WalkTo(spill.Position);
        }

        BTStatus CleanSpill()
        {
            if (spill == null || !spill.IsProblemActive) return BTStatus.Failure;

            agent.FaceDirection(spill.Position - transform.position);
            if (actionTimer == 0f && anim != null) anim.PlayOnce("pick-up", config.cleanSpillSeconds);
            actionTimer += Time.deltaTime;
            if (actionTimer < config.cleanSpillSeconds) return BTStatus.Running;

            actionTimer = 0f;
            spill.Remove();
            spill = null;
            return BTStatus.Success;
        }

        void StopCleaning()
        {
            if (spill != null && spill.ClaimedBy == this) spill.ClaimedBy = null;
            spill = null;
            actionTimer = 0f;
            StopWalking();
        }

        // =====================================================================
        //  3. CLEAR EMPTY PLATES
        // =====================================================================

        /// <summary>Condition: is there a dirty plate nobody is clearing? Claims the nearest one.</summary>
        bool FindDirtyPlate()
        {
            dirtyPlate = null;
            float best = float.MaxValue;
            foreach (var p in DirtyPlate.All)
            {
                if (!p.IsProblemActive || (p.ClaimedBy != null && p.ClaimedBy != this)) continue;
                float d = (p.Position - transform.position).sqrMagnitude;
                if (d < best) { best = d; dirtyPlate = p; }
            }
            if (dirtyPlate == null) return false;
            dirtyPlate.ClaimedBy = this;
            return true;
        }

        BTStatus GoToDirtyTable()
        {
            if (dirtyPlate == null || !dirtyPlate.IsProblemActive) return BTStatus.Failure;
            return WalkTo(dirtyPlate.Table.servicePoint.position);
        }

        BTStatus ClearPlate()
        {
            if (dirtyPlate == null || !dirtyPlate.IsProblemActive) return BTStatus.Failure;

            agent.FaceDirection(dirtyPlate.Position - transform.position);
            if (actionTimer == 0f && anim != null) anim.PlayOnce("interact-right", config.clearPlateSeconds);
            actionTimer += Time.deltaTime;
            if (actionTimer < config.clearPlateSeconds) return BTStatus.Running;

            actionTimer = 0f;
            dirtyPlate.Remove();
            dirtyPlate = null;
            return BTStatus.Success;
        }

        void StopClearing()
        {
            if (dirtyPlate != null && dirtyPlate.ClaimedBy == this) dirtyPlate.ClaimedBy = null;
            dirtyPlate = null;
            actionTimer = 0f;
            StopWalking();
        }

        // =====================================================================
        //  4. RETURN TO IDLE
        // =====================================================================

        BTStatus ReturnToIdle()
        {
            if (idlePoint == null) return BTStatus.Success;
            if ((idlePoint.position - transform.position).sqrMagnitude < 0.3f * 0.3f)
            {
                agent.FaceDirection(idlePoint.forward);
                return BTStatus.Success;
            }
            return WalkTo(idlePoint.position);
        }
    }
}
