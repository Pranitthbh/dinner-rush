using UnityEngine;
using UnityEngine.InputSystem;

namespace DinnerRush
{
    /// <summary>
    /// The player's two action keys:
    ///   E - take an order from a seated customer, or hand the collected orders to the chef at the pass
    ///   F - distract the health inspector (with a cooldown)
    /// Also works out which hint to show on the HUD ("[E] Take order", ...).
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        public static PlayerInteraction Instance { get; private set; }

        public GameConfig config;

        CharacterAnimator anim;

        /// <summary>Hint text for the HUD (empty when nothing can be done here).</summary>
        public string Prompt { get; private set; } = "";

        void Awake()
        {
            Instance = this;
            anim = GetComponent<CharacterAnimator>();
        }

        void Update()
        {
            Prompt = "";
            if (!GameManager.IsPlaying) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            CustomerAI customer = FindCustomerWantingToOrder();
            bool canHandIn = OrderManager.Instance.PlayerTickets.Count > 0 && IsNearKitchenHandIn();
            InspectorAI inspector = InspectorAI.Instance;
            bool nearInspector = inspector != null && inspector.HasArrived &&
                                 Flat(inspector.transform.position - transform.position).magnitude <= config.distractRange;

            // ----- HUD hint -----
            if (customer != null) Prompt = "[E] Take order";
            else if (canHandIn) Prompt = "[E] Hand orders to the chef";
            if (nearInspector && inspector.CanBeDistracted)
                Prompt += (Prompt.Length > 0 ? "     " : "") + "[F] Distract inspector";

            // ----- E: interact -----
            if (kb.eKey.wasPressedThisFrame)
            {
                if (customer != null)
                {
                    OrderManager.Instance.TakeOrder(customer.Order);
                    customer.OnOrderTaken();
                    Act();
                }
                else if (canHandIn)
                {
                    int n = OrderManager.Instance.SubmitTickets();
                    if (UIManager.Instance != null)
                        UIManager.Instance.ShowTextPopup(n + (n == 1 ? " order in!" : " orders in!"), Color.white,
                            transform.position + Vector3.up * 1.9f);
                    Act();
                }
            }

            // ----- F: distract the inspector -----
            if (kb.fKey.wasPressedThisFrame && nearInspector)
            {
                if (inspector.TryDistract())
                {
                    if (UIManager.Instance != null)
                        UIManager.Instance.ShowTextPopup("Lovely weather, isn't it?", new Color(0.5f, 0.8f, 1f),
                            transform.position + Vector3.up * 1.9f);
                    Act();
                }
            }
        }

        void Act()
        {
            if (anim != null) anim.PlayOnce("interact-right", 0.4f);
        }

        /// <summary>Nearest seated customer whose order has not been taken yet, within reach.</summary>
        CustomerAI FindCustomerWantingToOrder()
        {
            CustomerAI best = null;
            float bestDist = config.takeOrderRange;
            foreach (var c in CustomerAI.Customers)
            {
                if (!c.WantsToOrder) continue;
                float d = Flat(c.transform.position - transform.position).magnitude;
                if (d <= bestDist) { bestDist = d; best = c; }
            }
            return best;
        }

        /// <summary>Orders can be handed in at the pass or directly to the chef.</summary>
        bool IsNearKitchenHandIn()
        {
            Kitchen k = Kitchen.Instance;
            if (k == null) return false;
            if (Flat(k.handInPoint.position - transform.position).magnitude <= config.handInRange) return true;
            return ChefAI.Instance != null &&
                   Flat(ChefAI.Instance.transform.position - transform.position).magnitude <= config.handInRange;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
