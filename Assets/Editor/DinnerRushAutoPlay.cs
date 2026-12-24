using UnityEditor;
using UnityEngine;

namespace DinnerRush.EditorTools
{
    /// <summary>
    /// Testing aid (editor only): plays the manager's role automatically so the AI can be watched or
    /// stress-tested without touching the keyboard. Menu: Dinner Rush > Debug > Toggle Auto-Play.
    /// It takes every waiting order and hands it straight to the kitchen; optionally it also chases rats.
    /// </summary>
    public static class DinnerRushAutoPlay
    {
        public static bool Enabled { get; private set; }
        /// <summary>Seconds a customer must have been waiting before the bot takes the order.</summary>
        public static float ReactionDelay = 3f;
        public static bool ChaseRats = false;
        /// <summary>Press "Next Night" automatically (for unattended test runs).</summary>
        public static bool AutoAdvance = false;
        /// <summary>Time scale re-applied at the start of every night (0 = leave unchanged).</summary>
        public static float TimeScale = 0f;

        [MenuItem("Dinner Rush/Debug/Toggle Auto-Play")]
        public static void Toggle()
        {
            if (Enabled) Stop(); else Start();
        }

        public static void Start()
        {
            if (Enabled) return;
            Enabled = true;
            EditorApplication.update += Tick;
            Debug.Log("Dinner Rush auto-play ON");
        }

        public static void Stop()
        {
            if (!Enabled) return;
            Enabled = false;
            EditorApplication.update -= Tick;
            Debug.Log("Dinner Rush auto-play OFF");
        }

        // ---------- test log ----------
        static readonly System.Collections.Generic.List<string> events = new System.Collections.Generic.List<string>();

        /// <summary>Starts recording rating changes and state changes (call once per play session).</summary>
        public static void Record()
        {
            events.Clear();
            RatingManager.Instance.OnRatingEvent += (d, r, p) =>
                events.Add("N" + GameManager.Instance.Night + " t=" + GameManager.Instance.TimeLeft.ToString("0") + " " +
                           d.ToString("+0.00;-0.00") + " " + r + " -> " + RatingManager.Instance.Rating.ToString("0.00"));
            GameManager.Instance.OnStateChanged += st => events.Add("STATE " + st + " (night " + GameManager.Instance.Night + ")");
        }

        /// <summary>One-line-per-character summary of the running game plus the events recorded since the last call.</summary>
        public static string Status()
        {
            GameManager gm = GameManager.Instance;
            string s = "state=" + gm.State + " night=" + gm.Night + " t=" + gm.TimeLeft.ToString("0") +
                       " rating=" + RatingManager.Instance.Rating.ToString("0.00") + " money=" + gm.TotalMoney +
                       " served=" + gm.Stats.customersServed + " lost=" + gm.Stats.customersLost +
                       " spills=" + Spill.All.Count + " plates=" + DirtyPlate.All.Count + " rats=" + RatAI.Rats.Count +
                       " orders=" + OrderManager.Instance.Active.Count;
            foreach (AICharacter a in AICharacter.All)
                s += "\n" + a.name + " @" + a.transform.position.ToString("F1") + " : " + a.DebugState.Replace("\n", " / ");
            if (events.Count > 0) s += "\nEVENTS:\n" + string.Join("\n", events);
            events.Clear();
            return s;
        }

        static void Tick()
        {
            if (!Application.isPlaying) { Stop(); return; }
            if (AutoAdvance && GameManager.Instance.State == GameState.NightComplete) GameManager.Instance.StartNextNight();
            if (!GameManager.IsPlaying) return;
            if (TimeScale > 0f) Time.timeScale = TimeScale;

            foreach (CustomerAI c in CustomerAI.Customers.ToArray())
            {
                if (!c.WantsToOrder || c.TimeInState < ReactionDelay) continue;
                OrderManager.Instance.TakeOrder(c.Order);
                c.OnOrderTaken();
            }
            if (OrderManager.Instance.PlayerTickets.Count > 0) OrderManager.Instance.SubmitTickets();

            if (ChaseRats && RatAI.Rats.Count > 0 && PlayerController.Instance != null)
            {
                // Stand on the first rat: it flees and the next one becomes the target.
                var cc = PlayerController.Instance.GetComponent<CharacterController>();
                cc.enabled = false;
                PlayerController.Instance.transform.position = RatAI.Rats[0].transform.position;
                cc.enabled = true;
            }
        }
    }
}
