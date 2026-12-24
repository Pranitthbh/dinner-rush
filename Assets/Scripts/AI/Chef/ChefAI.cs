using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Chef AI = Utility AI.
    ///
    /// Whenever the chef is free, every possible kitchen job is given a SCORE and the chef does the
    /// job with the highest score:
    ///
    ///   Fetch ingredients (order)  - a new order is waiting and a burner is free
    ///   Re-cook (order)            - same as Fetch, but for an order a waiter spilled (bonus score)
    ///   Cook (order)               - the chef is holding ingredients: put them on the stove
    ///   Plate (order)              - a burner has finished: plate the food and put it on the pass
    ///   Idle                       - nothing to do
    ///
    /// The scores are built from "considerations" that are all in the 0..1 range:
    ///   urgency   = 1 - customer patience   (who is closest to walking out?)
    ///   waiting   = how long the order has been in the kitchen
    ///   re-cook   = the customer has already waited for one full cook
    /// Food cooks on the burner by itself, so while one meal cooks the chef can start the next one.
    /// </summary>
    [RequireComponent(typeof(PathAgent))]
    public class ChefAI : AICharacter
    {
        public static ChefAI Instance { get; private set; }

        public enum JobKind { Idle, FetchIngredients, Recook, Cook, Plate }

        /// <summary>One scored option the chef could do next.</summary>
        public struct JobOption
        {
            public JobKind kind;
            public Order order;
            public float score;
            public override string ToString() =>
                kind + (order != null ? " " + order : "") + " (" + score.ToString("0.00") + ")";
        }

        public GameConfig config;
        public Transform carryAnchor;

        [Header("Utility weights")]
        public float fetchBase = 0.25f;
        public float fetchUrgencyWeight = 0.45f;
        public float fetchWaitWeight = 0.10f;
        public float recookBonus = 0.25f;
        public float cookBase = 0.90f;
        public float plateBase = 0.55f;
        public float plateUrgencyWeight = 0.45f;
        public float idleScore = 0.05f;

        PathAgent agent;
        CharacterAnimator anim;

        bool busy;                 // a job coroutine is running
        JobOption currentJob;
        Order holdingIngredients;  // order whose ingredients are in the chef's hands
        GameObject heldObject;     // visual of whatever is being carried
        readonly List<JobOption> options = new List<JobOption>();   // last evaluation (for the debug label)

        public override string DebugState
        {
            get
            {
                // Show the chosen job plus the other scored options so the utility reasoning is visible.
                string s = "Utility: " + currentJob;
                foreach (var o in options)
                    if (o.kind != currentJob.kind || o.order != currentJob.order) s += "\n  " + o;
                return s;
            }
        }
        public override Color DebugColor => new Color(1f, 0.85f, 0.4f);

        void Awake()
        {
            Instance = this;
            agent = GetComponent<PathAgent>();
            anim = GetComponent<CharacterAnimator>();
        }

        void Update()
        {
            if (!GameManager.IsPlaying || busy) return;

            // The customer walked out while the chef was holding their ingredients: put them away.
            if (holdingIngredients != null && holdingIngredients.IsCancelled)
            {
                holdingIngredients = null;
                DropHeld();
            }

            currentJob = ChooseBestJob();
            switch (currentJob.kind)
            {
                case JobKind.FetchIngredients:
                case JobKind.Recook: StartCoroutine(FetchRoutine(currentJob.order)); break;
                case JobKind.Cook: StartCoroutine(CookRoutine(currentJob.order)); break;
                case JobKind.Plate: StartCoroutine(PlateRoutine(currentJob.order)); break;
                default: IdleTick(); break;
            }
        }

        // =====================================================================
        //  UTILITY EVALUATION
        // =====================================================================

        /// <summary>Scores every job that is possible right now and returns the best one.</summary>
        JobOption ChooseBestJob()
        {
            options.Clear();
            Kitchen kitchen = Kitchen.Instance;
            bool handsFree = holdingIngredients == null;

            foreach (Order o in OrderManager.Instance.Active)
            {
                switch (o.Stage)
                {
                    case OrderStage.Queued:
                        // Can only start a new order with free hands and a free burner to cook it on.
                        if (handsFree && kitchen.HasFreeBurner)
                            options.Add(new JobOption { kind = o.IsRecook ? JobKind.Recook : JobKind.FetchIngredients, order = o, score = ScoreFetch(o) });
                        break;

                    case OrderStage.Ingredients:
                        if (holdingIngredients == o)
                            options.Add(new JobOption { kind = JobKind.Cook, order = o, score = ScoreCook(o) });
                        break;

                    case OrderStage.Cooked:
                        if (handsFree && kitchen.HasFreePassSlot)
                            options.Add(new JobOption { kind = JobKind.Plate, order = o, score = ScorePlate(o) });
                        break;
                }
            }
            options.Add(new JobOption { kind = JobKind.Idle, score = idleScore });

            JobOption best = options[0];
            foreach (var opt in options) if (opt.score > best.score) best = opt;
            return best;
        }

        float ScoreFetch(Order o)
        {
            float waiting = Mathf.Clamp01((Time.time - o.QueuedTime) / 30f);
            float score = fetchBase + fetchUrgencyWeight * o.Urgency + fetchWaitWeight * waiting;
            if (o.IsRecook) score += recookBonus;   // spilled orders jump the queue
            return score;
        }

        // Already holding the ingredients: finishing what was started is almost always the best choice.
        float ScoreCook(Order o) => cookBase + 0.1f * o.Urgency;

        // Cooked food blocks a burner and is one step from the customer, so plating scores high.
        float ScorePlate(Order o) => plateBase + plateUrgencyWeight * o.Urgency;

        // =====================================================================
        //  JOBS (coroutines: walk somewhere, do a short action, update the order)
        // =====================================================================

        /// <summary>Walk to the ingredient shelf and take what the meal needs.</summary>
        IEnumerator FetchRoutine(Order o)
        {
            busy = true;
            Kitchen kitchen = Kitchen.Instance;
            kitchen.ReserveBurner(o);

            yield return WalkTo(kitchen.shelfPoint);
            yield return Act("interact-right", 0.8f);

            if (o.IsCancelled) { busy = false; yield break; }   // customer left (burner already released)

            holdingIngredients = o;
            o.Stage = OrderStage.Ingredients;
            Hold(Instantiate(config.GetMeal(o.Meal).ingredientPrefab));
            busy = false;
        }

        /// <summary>Carry the ingredients to the stove and start cooking. The burner then cooks by itself.</summary>
        IEnumerator CookRoutine(Order o)
        {
            busy = true;
            Kitchen kitchen = Kitchen.Instance;

            yield return WalkTo(kitchen.stovePoint);
            yield return Act("interact-right", 0.6f);

            DropHeld();
            holdingIngredients = null;
            if (!o.IsCancelled) kitchen.StartCooking(o);
            busy = false;
        }

        /// <summary>Take the cooked food off the stove, plate it and put the plate on the pass.</summary>
        IEnumerator PlateRoutine(Order o)
        {
            busy = true;
            Kitchen kitchen = Kitchen.Instance;
            kitchen.ReservePassSlot(o);

            yield return WalkTo(kitchen.stovePoint);
            yield return Act("interact-right", 0.4f);
            if (o.IsCancelled) { busy = false; yield break; }

            Hold(kitchen.TakeFromBurner(o));

            yield return WalkTo(kitchen.passChefPoint);
            yield return Act("interact-right", 0.4f);

            GameObject plate = heldObject;
            heldObject = null;
            if (o.IsCancelled) Destroy(plate);
            else kitchen.PlaceOnPass(o, plate);   // order is now ready for a waiter
            busy = false;
        }

        void IdleTick()
        {
            Transform idle = Kitchen.Instance.chefIdlePoint;
            if (idle == null || agent.IsMoving) return;
            if ((idle.position - transform.position).sqrMagnitude > 0.25f) agent.SetDestination(idle.position);
            else agent.FaceDirection(idle.forward);
        }

        // ---------- small helpers ----------

        IEnumerator WalkTo(Transform point)
        {
            agent.SetDestination(point.position);
            while (agent.IsMoving) yield return null;
            // Turn to face the equipment.
            float t = 0f;
            while (t < 0.15f) { agent.FaceDirection(point.forward); t += Time.deltaTime; yield return null; }
        }

        IEnumerator Act(string animation, float seconds)
        {
            if (anim != null) anim.PlayOnce(animation, seconds);
            yield return new WaitForSeconds(seconds);
        }

        void Hold(GameObject obj)
        {
            DropHeld();
            heldObject = obj;
            obj.transform.SetParent(carryAnchor, false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
        }

        void DropHeld()
        {
            if (heldObject != null) Destroy(heldObject);
            heldObject = null;
        }

        /// <summary>Start of a night: drop everything and go back to the idle spot.</summary>
        public void ResetForNight()
        {
            StopAllCoroutines();
            busy = false;
            holdingIngredients = null;
            DropHeld();
            options.Clear();
            currentJob = new JobOption { kind = JobKind.Idle };
            Transform idle = Kitchen.Instance != null ? Kitchen.Instance.chefIdlePoint : null;
            if (idle != null) agent.Warp(idle.position, idle.rotation);
        }
    }
}
