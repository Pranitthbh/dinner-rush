using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// The kitchen equipment: burners on the stove (where food cooks by itself once the chef has put it on)
    /// and slots on the pass (the serving counter where finished plates wait for a waiter).
    /// The chef and the waiters talk to this class; it owns the visuals of food in the kitchen.
    /// </summary>
    public class Kitchen : MonoBehaviour
    {
        public static Kitchen Instance { get; private set; }

        /// <summary>One cooking position on the stove.</summary>
        public class Burner
        {
            public Transform anchor;
            public Order order;         // order using (or reserved for) this burner
            public bool cooking;
            public float timer;         // seconds cooked so far
            public float duration;      // seconds needed
            public GameObject visual;   // ingredient shown in the pan
            public WorldIndicator indicator;
            public bool IsFree => order == null;
            public float Progress => duration <= 0f ? 0f : Mathf.Clamp01(timer / duration);
        }

        public GameConfig config;

        [Header("Where characters stand")]
        public Transform shelfPoint;       // chef fetches ingredients here
        public Transform stovePoint;       // chef cooks here
        public Transform passChefPoint;    // chef puts plates on the pass from here
        public Transform passWaiterPoint;  // waiters pick plates up from here
        public Transform handInPoint;      // player hands order tickets in here
        public Transform chefIdlePoint;

        [Header("Where food is shown")]
        public Transform[] burnerAnchors;
        public Transform[] passAnchors;

        Burner[] burners;
        Order[] passOrders;
        GameObject[] passPlates;

        public Burner[] Burners => burners;

        void Awake()
        {
            Instance = this;
            burners = new Burner[burnerAnchors.Length];
            for (int i = 0; i < burners.Length; i++) burners[i] = new Burner { anchor = burnerAnchors[i] };
            passOrders = new Order[passAnchors.Length];
            passPlates = new GameObject[passAnchors.Length];
        }

        void Start()
        {
            // Small progress bar above each burner.
            if (UIManager.Instance == null) return;
            foreach (var b in burners)
            {
                b.indicator = UIManager.Instance.CreateIndicator(b.anchor, new Vector3(0f, 0.9f, 0f));
                b.indicator.Show(false);
            }
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            foreach (var b in burners)
            {
                if (!b.cooking) continue;
                b.timer += Time.deltaTime;
                if (b.timer >= b.duration && b.order.Stage == OrderStage.Cooking)
                    b.order.Stage = OrderStage.Cooked;   // ready for the chef to plate

                if (b.indicator != null)
                {
                    bool done = b.order.Stage == OrderStage.Cooked;
                    b.indicator.SetBar(b.Progress, done ? new Color(0.3f, 0.9f, 0.3f) : new Color(1f, 0.7f, 0.2f));
                }
            }
        }

        // ---------- burners ----------

        public bool HasFreeBurner
        {
            get { foreach (var b in burners) if (b.IsFree) return true; return false; }
        }

        /// <summary>Reserves a burner for an order so the chef is sure to have somewhere to cook it.</summary>
        public bool ReserveBurner(Order order)
        {
            for (int i = 0; i < burners.Length; i++)
            {
                if (!burners[i].IsFree) continue;
                burners[i].order = order;
                order.BurnerIndex = i;
                return true;
            }
            return false;
        }

        /// <summary>Chef puts the ingredients on the reserved burner. Cooking then runs on its own.</summary>
        public void StartCooking(Order order)
        {
            if (order.BurnerIndex < 0) return;
            var b = burners[order.BurnerIndex];
            var meal = config.GetMeal(order.Meal);
            b.cooking = true;
            b.timer = 0f;
            b.duration = meal.cookTime;
            order.Stage = OrderStage.Cooking;

            if (meal.ingredientPrefab != null)
                b.visual = Instantiate(meal.ingredientPrefab, b.anchor.position, b.anchor.rotation, b.anchor);
            if (b.indicator != null)
            {
                b.indicator.Show(true);
                b.indicator.SetIcon(meal.icon);
                b.indicator.SetBar(0f, Color.yellow);
            }
        }

        /// <summary>Chef takes the cooked food off the burner. Returns the finished plate to carry.</summary>
        public GameObject TakeFromBurner(Order order)
        {
            FreeBurner(order);
            var meal = config.GetMeal(order.Meal);
            return Instantiate(meal.platePrefab);
        }

        void FreeBurner(Order order)
        {
            if (order.BurnerIndex < 0) return;
            var b = burners[order.BurnerIndex];
            if (b.order == order)
            {
                if (b.visual != null) Destroy(b.visual);
                b.visual = null;
                b.order = null;
                b.cooking = false;
                if (b.indicator != null) b.indicator.Show(false);
            }
            order.BurnerIndex = -1;
        }

        // ---------- pass (serving counter) ----------

        public bool HasFreePassSlot
        {
            get { foreach (var o in passOrders) if (o == null) return true; return false; }
        }

        public bool ReservePassSlot(Order order)
        {
            for (int i = 0; i < passOrders.Length; i++)
            {
                if (passOrders[i] != null) continue;
                passOrders[i] = order;
                order.PassSlot = i;
                return true;
            }
            return false;
        }

        /// <summary>Chef puts the finished plate on the reserved pass slot: the order is now ready for a waiter.</summary>
        public void PlaceOnPass(Order order, GameObject plate)
        {
            if (order.PassSlot < 0) { Destroy(plate); return; }
            Transform a = passAnchors[order.PassSlot];
            plate.transform.SetParent(a, false);
            plate.transform.localPosition = Vector3.zero;
            plate.transform.localRotation = Quaternion.identity;
            passPlates[order.PassSlot] = plate;
            order.Stage = OrderStage.OnPass;
        }

        /// <summary>Waiter picks the plate up from the pass.</summary>
        public GameObject TakeFromPass(Order order)
        {
            if (order.PassSlot < 0) return null;
            int i = order.PassSlot;
            GameObject plate = passPlates[i];
            passPlates[i] = null;
            passOrders[i] = null;
            order.PassSlot = -1;
            return plate;
        }

        // ---------- cancelling / reset ----------

        /// <summary>Frees everything an order was using in the kitchen (customer left, or night reset).</summary>
        public void Release(Order order)
        {
            FreeBurner(order);
            if (order.PassSlot >= 0)
            {
                int i = order.PassSlot;
                if (passPlates[i] != null) Destroy(passPlates[i]);
                passPlates[i] = null;
                passOrders[i] = null;
                order.PassSlot = -1;
            }
        }

        public void Clear()
        {
            foreach (var b in burners)
            {
                if (b.visual != null) Destroy(b.visual);
                b.visual = null; b.order = null; b.cooking = false;
                if (b.indicator != null) b.indicator.Show(false);
            }
            for (int i = 0; i < passOrders.Length; i++)
            {
                if (passPlates[i] != null) Destroy(passPlates[i]);
                passPlates[i] = null;
                passOrders[i] = null;
            }
        }
    }
}
