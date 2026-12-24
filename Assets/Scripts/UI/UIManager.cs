using UnityEngine;
using UnityEngine.UI;

namespace DinnerRush
{
    /// <summary>
    /// Shows the right screen for the current game state (start screen, HUD, Night Complete, Game Over,
    /// Game Completed), wires up the menu buttons and creates the floating world UI
    /// (order bubbles, rating popups).
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Theme")]
        public Font headingFont;
        public Font bodyFont;
        public Sprite roundedSprite;
        public Sprite starSprite;

        [Header("Layers")]
        [Tooltip("Parent for bubbles and popups that follow things in the 3D world.")]
        public RectTransform worldLayer;

        [Header("Screens")]
        public GameObject mainMenuPanel;
        public GameObject howToPlayPanel;
        public GameObject hudPanel;
        public GameObject nightCompletePanel;
        public GameObject gameOverPanel;
        public GameObject gameCompletedPanel;

        [Header("Main menu")]
        public Button startButton;
        public Button howToPlayButton;
        public Button howToPlayCloseButton;
        public Button quitButton;

        [Header("Night complete")]
        public Text nightCompleteTitle;
        public Text nightCompleteStats;
        public StarDisplay nightCompleteStars;
        public Button nextNightButton;

        [Header("Game over")]
        public Text gameOverReason;
        public Text gameOverStats;
        public Button retryButton;
        public Button gameOverMenuButton;

        [Header("Game completed")]
        public Text completedStats;
        public StarDisplay completedStars;
        public Button playAgainButton;
        public Button completedMenuButton;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            GameManager gm = GameManager.Instance;
            gm.OnStateChanged += OnStateChanged;
            RatingManager.Instance.OnRatingEvent += ShowRatingPopup;

            // Buttons.
            startButton.onClick.AddListener(gm.StartNewGame);
            howToPlayButton.onClick.AddListener(() => howToPlayPanel.SetActive(true));
            howToPlayCloseButton.onClick.AddListener(() => howToPlayPanel.SetActive(false));
            quitButton.onClick.AddListener(gm.QuitGame);
            nextNightButton.onClick.AddListener(gm.StartNextNight);
            retryButton.onClick.AddListener(gm.StartNewGame);
            gameOverMenuButton.onClick.AddListener(gm.GoToMenu);
            playAgainButton.onClick.AddListener(gm.StartNewGame);
            completedMenuButton.onClick.AddListener(gm.GoToMenu);

            OnStateChanged(gm.State);
        }

        /// <summary>Switches screens when the game state changes.</summary>
        void OnStateChanged(GameState state)
        {
            GameManager gm = GameManager.Instance;
            float rating = RatingManager.Instance.Rating;

            mainMenuPanel.SetActive(state == GameState.Menu);
            howToPlayPanel.SetActive(false);
            hudPanel.SetActive(state != GameState.Menu);
            worldLayer.gameObject.SetActive(state != GameState.Menu);
            nightCompletePanel.SetActive(state == GameState.NightComplete);
            gameOverPanel.SetActive(state == GameState.GameOver);
            gameCompletedPanel.SetActive(state == GameState.GameCompleted);

            string stats =
                "Customers served:   " + gm.Stats.customersServed + "\n" +
                "Customers lost:   " + gm.Stats.customersLost + "\n" +
                "Money earned:   $" + gm.Stats.moneyEarned;

            switch (state)
            {
                case GameState.NightComplete:
                    nightCompleteTitle.text = "NIGHT " + gm.Night + " COMPLETE";
                    nightCompleteStats.text = stats + "\n\nRating:   " + rating.ToString("0.0#") + " stars";
                    nightCompleteStars.SetRating(rating);
                    break;

                case GameState.GameOver:
                    gameOverReason.text = gm.GameOverReason;
                    gameOverStats.text = "Night " + gm.Night + "\n" + stats + "\nTotal money:   $" + gm.TotalMoney;
                    break;

                case GameState.GameCompleted:
                    completedStats.text = "You survived all " + gm.config.NightCount + " nights!\n\n" +
                                          "Final rating:   " + rating.ToString("0.0#") + " stars\n" +
                                          "Total money:   $" + gm.TotalMoney;
                    completedStars.SetRating(rating);
                    break;
            }
        }

        // ---------- world-space UI ----------

        /// <summary>Creates a bubble / progress bar that follows a world object.</summary>
        public WorldIndicator CreateIndicator(Transform target, Vector3 worldOffset)
        {
            return WorldIndicator.Create(worldLayer, target, worldOffset, roundedSprite, headingFont);
        }

        /// <summary>Floating "+0.2 (star)" / "-0.5 (star)" popup with the reason underneath.</summary>
        void ShowRatingPopup(float delta, string reason, Vector3 worldPosition)
        {
            Color color = delta >= 0f ? new Color(0.45f, 0.95f, 0.45f) : new Color(1f, 0.35f, 0.3f);
            string text = (delta >= 0f ? "+" : "") + delta.ToString("0.0#");
            FloatingPopup.Create(worldLayer, worldPosition, text, reason, color, starSprite, headingFont);
        }

        /// <summary>Generic floating text (money, "Spilled!", ...).</summary>
        public void ShowTextPopup(string text, Color color, Vector3 worldPosition)
        {
            FloatingPopup.Create(worldLayer, worldPosition, text, null, color, null, headingFont);
        }
    }
}
