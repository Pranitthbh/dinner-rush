using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Customer AI = Finite State Machine + a patience value.
    ///
    ///   FSM:  Arrive -> Sit -> Order -> Wait -> Eat -> Pay -> Leave
    ///
    ///   Patience (1 = relaxed, 0 = furious) drains while the customer waits. How fast it drains is a small
    ///   utility calculation: the surroundings (a rat nearby, a mess on the floor, being ignored) each add to
    ///   the drain rate. As patience drops the customer's mood goes Content -> Impatient -> Complaining,
    ///   and at 0 they leave angry. The rating changes are applied when the customer leaves.
    ///
    /// The individual states live in CustomerStates.cs.
    /// </summary>
    [RequireComponent(typeof(PathAgent))]
    public class CustomerAI : AICharacter
    {
        public static readonly List<CustomerAI> Customers = new List<CustomerAI>();

        public enum Mood { Content, Impatient, Complaining }

        public GameConfig config;

        // ---- runtime data (read by other systems) ----
        public Table Table { get; private set; }
        public Order Order { get; private set; }
        /// <summary>1 = fully patient, 0 = leaves angry.</summary>
        public float Patience01 { get; private set; } = 1f;
        public bool Complained { get; private set; }
        public bool WasServed { get; private set; }
        public bool LeftAngry { get; private set; }
        public float PatienceWhenServed { get; private set; }
        /// <summary>True while the customer is seated and waiting for the player to take the order.</summary>
        public bool WantsToOrder => fsm.Current == OrderState;

        public Mood CurrentMood
        {
            get
            {
                var rc = RatingManager.Instance.config;
                if (Patience01 < rc.complaintPatienceThreshold) return Mood.Complaining;
                if (Patience01 < rc.happyPatienceThreshold) return Mood.Impatient;
                return Mood.Content;
            }
        }

        // ---- components ----
        public PathAgent Agent { get; private set; }
        public CharacterAnimator Anim { get; private set; }
        public WorldIndicator Bubble { get; private set; }

        // ---- states ----
        readonly StateMachine fsm = new StateMachine();
        public State ArriveState, SitState, OrderState, WaitState, EatState, PayState, LeaveState;

        float patienceSeconds = 80f;
        public Vector3 ExitPosition { get; private set; }
        /// <summary>Walkable spot next to the chair, used to get on and off the seat.</summary>
        public Vector3 ApproachPoint { get; private set; }

        public override string DebugState =>
            fsm.CurrentName + " | " + Mathf.RoundToInt(Patience01 * 100f) + "% " + CurrentMood;

        public override Color DebugColor =>
            CurrentMood == Mood.Content ? Color.green : CurrentMood == Mood.Impatient ? Color.yellow : Color.red;

        void Awake()
        {
            Agent = GetComponent<PathAgent>();
            Anim = GetComponent<CharacterAnimator>();

            ArriveState = new CustomerArriveState(this);
            SitState = new CustomerSitState(this);
            OrderState = new CustomerOrderState(this);
            WaitState = new CustomerWaitState(this);
            EatState = new CustomerEatState(this);
            PayState = new CustomerPayState(this);
            LeaveState = new CustomerLeaveState(this);
        }

        protected override void OnEnable() { base.OnEnable(); Customers.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Customers.Remove(this); }

        /// <summary>Called by the spawner right after the customer is created.</summary>
        public void Init(Table table, float patienceSeconds, Vector3 exitPosition)
        {
            Table = table;
            Table.Occupant = this;   // reserve the table while walking to it
            this.patienceSeconds = patienceSeconds;
            ExitPosition = exitPosition;
            ApproachPoint = PathGrid.Instance.NearestWalkablePoint(table.seatPoint.position);

            if (UIManager.Instance != null)
            {
                Bubble = UIManager.Instance.CreateIndicator(transform, new Vector3(0f, 1.75f, 0f));
                Bubble.Show(false);
            }
            fsm.ChangeState(ArriveState);
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            fsm.Tick(Time.deltaTime);
        }

        public void ChangeState(State s) { fsm.ChangeState(s); }
        public float TimeInState => fsm.TimeInState;

        // ---------- patience (utility) ----------

        /// <summary>
        /// Drains patience. The drain rate is the sum of several "annoyance" considerations:
        ///   base rate                     : always
        ///   waiting to be noticed          : +25% while nobody has taken the order
        ///   rat within 3.5 m               : +50%
        ///   food spill within 3.5 m        : +30%
        /// </summary>
        public void DrainPatience(float deltaTime, bool orderTaken)
        {
            float rate = 1f;
            if (!orderTaken) rate += 0.25f;
            if (IsNear(RatAI.Rats, 3.5f)) rate += 0.5f;
            if (IsNear(Spill.All, 3.5f)) rate += 0.3f;

            Patience01 = Mathf.Clamp01(Patience01 - rate * deltaTime / patienceSeconds);

            var rc = RatingManager.Instance.config;
            if (!Complained && Patience01 < rc.complaintPatienceThreshold) Complain();
            if (Patience01 <= 0f) { LeaveAngry(); return; }

            UpdatePatienceBar();
        }

        bool IsNear<T>(List<T> things, float radius) where T : Component
        {
            foreach (var t in things)
                if (t != null && (t.transform.position - transform.position).sqrMagnitude < radius * radius) return true;
            return false;
        }

        void UpdatePatienceBar()
        {
            if (Bubble == null) return;
            Color c = CurrentMood == Mood.Content ? new Color(0.35f, 0.85f, 0.35f)
                    : CurrentMood == Mood.Impatient ? new Color(1f, 0.8f, 0.2f)
                    : new Color(0.95f, 0.3f, 0.25f);
            Bubble.SetBar(Patience01, c);
        }

        /// <summary>Patience dropped below 25%: the customer complains (rating penalty is applied on leaving).</summary>
        void Complain()
        {
            Complained = true;
            if (Anim != null) Anim.PlayOnce("emote-no", 1.2f);
            if (Bubble != null) Bubble.SetLabel("!!", new Color(0.95f, 0.3f, 0.25f));
        }

        /// <summary>Patience ran out before the food arrived.</summary>
        void LeaveAngry()
        {
            LeftAngry = true;
            GameManager.Instance.RegisterLost();
            OrderManager.Instance.Cancel(Order);
            ChangeState(LeaveState);
        }

        // ---------- events from other characters ----------

        /// <summary>Called when the customer sits down: choose a random meal.</summary>
        public void DecideOrder()
        {
            MealType meal = (MealType)Random.Range(0, 3);
            Order = OrderManager.Instance.CreateOrder(this, Table, meal);
            if (Bubble != null)
            {
                Bubble.Show(true);
                Bubble.SetIcon(config.GetMeal(meal).icon);
                Bubble.SetLabel("!", new Color(1f, 0.75f, 0.1f));
                UpdatePatienceBar();
            }
        }

        /// <summary>The player took this customer's order.</summary>
        public void OnOrderTaken()
        {
            Patience01 = Mathf.Clamp01(Patience01 + config.orderTakenPatienceBonus);
            if (Anim != null) Anim.PlayOnce("emote-yes", 0.7f);
            if (Bubble != null) Bubble.SetLabel(Complained ? "!!" : "", new Color(0.95f, 0.3f, 0.25f));
            ChangeState(WaitState);
        }

        /// <summary>A waiter put the food on the table.</summary>
        public void Serve(GameObject plate)
        {
            WasServed = true;
            PatienceWhenServed = Patience01;
            Table.PlaceMeal(plate);
            OrderManager.Instance.MarkServed(Order);
            ChangeState(EatState);
        }

        /// <summary>Called by the Leave state when the customer reaches the door.</summary>
        public void ExitRestaurant()
        {
            RatingManager.Instance.ApplyCustomerLeft(this);
            Destroy(gameObject);
        }

        /// <summary>Night reset: vanish without any rating change.</summary>
        public void RemoveImmediately()
        {
            if (Table != null && Table.Occupant == this) Table.Occupant = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Bubble != null) Destroy(Bubble.gameObject);
        }
    }
}
