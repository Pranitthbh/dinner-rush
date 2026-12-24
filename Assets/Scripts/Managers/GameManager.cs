using System;
using UnityEngine;

namespace DinnerRush
{
    public enum GameState { Menu, Playing, NightComplete, GameOver, GameCompleted }

    /// <summary>Numbers shown on the end-of-night screen.</summary>
    public class NightStats
    {
        public int customersServed;
        public int customersLost;
        public int moneyEarned;
    }

    /// <summary>
    /// Controls the overall game flow:
    ///   Menu -> Night 1 ... Night 5 -> Game Completed, with Night Complete screens in between
    ///   and Game Over when the rating is too low or the inspector closes the restaurant.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameConfig config;

        public GameState State { get; private set; } = GameState.Menu;
        public int Night { get; private set; } = 1;
        public float TimeLeft { get; private set; }
        public int TotalMoney { get; private set; }
        public NightStats Stats { get; private set; } = new NightStats();
        /// <summary>Why the game ended (shown on the Game Over screen).</summary>
        public string GameOverReason { get; private set; } = "";

        /// <summary>Raised whenever the game moves to another screen/state.</summary>
        public event Action<GameState> OnStateChanged;
        public event Action OnMoneyChanged;
        /// <summary>Raised when a night starts (after the world has been reset).</summary>
        public event Action<int> OnNightStarted;

        /// <summary>True while a night is running. AI scripts check this before doing anything.</summary>
        public static bool IsPlaying => Instance != null && Instance.State == GameState.Playing;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void Start()
        {
            SetState(GameState.Menu);
        }

        void Update()
        {
            if (State != GameState.Playing) return;

            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                EndNight();
            }
        }

        // ---------- flow ----------

        /// <summary>Start Game / Play Again / Retry: fresh run from Night 1 with a 5-star rating.</summary>
        public void StartNewGame()
        {
            TotalMoney = 0;
            RatingManager.Instance.ResetRating();
            StartNight(1);
        }

        public void StartNextNight()
        {
            StartNight(Night + 1);
        }

        void StartNight(int night)
        {
            Night = night;
            Stats = new NightStats();
            TimeLeft = config.nightLengthSeconds;
            ResetWorld();
            if (OnMoneyChanged != null) OnMoneyChanged();
            SetState(GameState.Playing);
            if (OnNightStarted != null) OnNightStarted(night);
        }

        /// <summary>The night timer ran out: decide between Night Complete, Game Completed and Game Over.</summary>
        void EndNight()
        {
            var rating = RatingManager.Instance;
            if (rating.Rating > rating.config.nightPassThreshold)
            {
                SetState(Night >= config.NightCount ? GameState.GameCompleted : GameState.NightComplete);
            }
            else
            {
                GameOverReason = "Your rating fell to " + rating.Rating.ToString("0.0#") + " stars.\nYou need more than "
                                 + rating.config.nightPassThreshold.ToString("0") + " stars to stay open.";
                SetState(GameState.GameOver);
            }
        }

        /// <summary>Called by the RatingManager when the rating reaches 1 star or below.</summary>
        public void CloseRestaurant()
        {
            if (State != GameState.Playing) return;
            GameOverReason = "The health inspector closed your restaurant!";
            SetState(GameState.GameOver);
        }

        public void GoToMenu()
        {
            ResetWorld();
            SetState(GameState.Menu);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SetState(GameState state)
        {
            State = state;
            // Freeze the simulation on the end screens; the menu keeps running so idle animations play.
            Time.timeScale = (state == GameState.Playing || state == GameState.Menu) ? 1f : 0f;
            if (OnStateChanged != null) OnStateChanged(state);
        }

        // ---------- stats ----------

        public void AddMoney(int amount)
        {
            TotalMoney += amount;
            Stats.moneyEarned += amount;
            if (OnMoneyChanged != null) OnMoneyChanged();
        }

        public void RegisterServed() { Stats.customersServed++; }
        public void RegisterLost() { Stats.customersLost++; }

        // ---------- reset ----------

        /// <summary>Removes everything left over from the previous night and puts the staff back in place.</summary>
        void ResetWorld()
        {
            // Copy the lists first: destroying objects removes them from the static lists.
            foreach (var c in CustomerAI.Customers.ToArray()) c.RemoveImmediately();
            foreach (var s in Spill.All.ToArray()) s.Remove();
            foreach (var t in Table.All) t.ClearTable();

            if (OrderManager.Instance != null) OrderManager.Instance.Clear();
            if (Kitchen.Instance != null) Kitchen.Instance.Clear();

            if (RatManager.Instance != null) RatManager.Instance.ResetForNight();
            foreach (var w in WaiterAI.Waiters) w.ResetForNight();
            if (ChefAI.Instance != null) ChefAI.Instance.ResetForNight();
            if (InspectorAI.Instance != null) InspectorAI.Instance.ResetForNight();
            if (CustomerSpawner.Instance != null) CustomerSpawner.Instance.ResetForNight();
            if (DirectorAI.Instance != null) DirectorAI.Instance.ResetForNight();
            if (PlayerController.Instance != null) PlayerController.Instance.ResetForNight();
        }
    }
}
