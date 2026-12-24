using UnityEngine;
using UnityEngine.UI;

namespace DinnerRush
{
    /// <summary>
    /// The in-game HUD: current night, countdown timer, star rating, money, the order tickets the
    /// player is carrying, the interaction hint and the inspector-distraction cooldown.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        public GameConfig config;

        [Header("Top bar")]
        public Text nightText;
        public Text timerText;
        public Text moneyText;
        public Text ratingText;
        public StarDisplay stars;

        [Header("Bottom")]
        public Text promptText;
        public Text distractText;
        [Tooltip("Parent for the icons of the order tickets in the player's hand.")]
        public RectTransform ticketsContainer;
        public Text ticketsLabel;

        [Header("Centre")]
        [Tooltip("Big 'Night X' text shown for a moment when a night starts.")]
        public Text bannerText;

        float bannerTimer;

        void Start()
        {
            RatingManager.Instance.OnRatingChanged += OnRatingChanged;
            GameManager.Instance.OnMoneyChanged += RefreshMoney;
            GameManager.Instance.OnNightStarted += OnNightStarted;
            OrderManager.Instance.OnTicketsChanged += RefreshTickets;
            OnRatingChanged(RatingManager.Instance.Rating);
            RefreshMoney();
            RefreshTickets();
            bannerText.gameObject.SetActive(false);
        }

        void OnRatingChanged(float rating)
        {
            stars.SetRating(rating);
            ratingText.text = rating.ToString("0.0#");
            // Warn the player when the rating is in the danger zone.
            ratingText.color = rating > RatingManager.Instance.config.nightPassThreshold
                ? Color.white : new Color(1f, 0.4f, 0.35f);
        }

        void RefreshMoney()
        {
            moneyText.text = "$" + GameManager.Instance.TotalMoney;
        }

        void OnNightStarted(int night)
        {
            nightText.text = "NIGHT " + night + " / " + config.NightCount;
            bannerText.text = "NIGHT " + night;
            bannerText.gameObject.SetActive(true);
            bannerTimer = 2.2f;
        }

        /// <summary>One meal icon per order ticket the player is carrying.</summary>
        void RefreshTickets()
        {
            for (int i = ticketsContainer.childCount - 1; i >= 0; i--)
                Destroy(ticketsContainer.GetChild(i).gameObject);

            var tickets = OrderManager.Instance.PlayerTickets;
            ticketsLabel.text = tickets.Count == 0 ? "NO ORDERS IN HAND" : "ORDERS IN HAND - TAKE THEM TO THE CHEF";
            foreach (Order o in tickets)
            {
                var go = new GameObject("Ticket " + o, typeof(RectTransform));
                go.transform.SetParent(ticketsContainer, false);
                var img = go.AddComponent<Image>();
                img.sprite = config.GetMeal(o.Meal).icon;
                img.preserveAspect = true;
                img.raycastTarget = false;
                ((RectTransform)go.transform).sizeDelta = new Vector2(56f, 56f);
            }
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;

            // Timer as m:ss, red in the last 10 seconds.
            int seconds = Mathf.CeilToInt(gm.TimeLeft);
            timerText.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            timerText.color = seconds <= 10 ? new Color(1f, 0.4f, 0.35f) : Color.white;

            promptText.text = PlayerInteraction.Instance != null ? PlayerInteraction.Instance.Prompt : "";

            // Inspector distraction status.
            InspectorAI inspector = InspectorAI.Instance;
            if (inspector == null || !inspector.HasArrived) distractText.text = "";
            else if (inspector.IsDistracted) distractText.text = "INSPECTOR DISTRACTED";
            else if (inspector.DistractCooldownRemaining > 0f)
                distractText.text = "[F] DISTRACT: " + Mathf.CeilToInt(inspector.DistractCooldownRemaining) + "s";
            else distractText.text = "[F] DISTRACT: READY";

            // Night banner fades out (unscaled time, and never left hanging over an end screen).
            if (gm.State != GameState.Playing) { bannerTimer = 0f; bannerText.gameObject.SetActive(false); }
            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.unscaledDeltaTime;
                Color c = bannerText.color;
                c.a = Mathf.Clamp01(bannerTimer / 0.6f);
                bannerText.color = c;
                if (bannerTimer <= 0f) bannerText.gameObject.SetActive(false);
            }
        }
    }
}
