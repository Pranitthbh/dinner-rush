using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Director AI (Phase 6): watches how the player is doing and adjusts the pace of the game.
    ///   - rating high and customers calm  -> send customers faster (more pressure, more money)
    ///   - player struggling               -> send customers slower (breathing room)
    /// It only changes one number, SpawnIntervalMultiplier, which the CustomerSpawner multiplies into
    /// the time between arrivals (below 1 = busier, above 1 = quieter).
    /// </summary>
    public class DirectorAI : MonoBehaviour
    {
        public static DirectorAI Instance { get; private set; }

        [Header("Rating thresholds")]
        [Tooltip("At or above this rating the Director pushes the pace.")]
        public float highRating = 4.5f;
        [Tooltip("At or below this rating the Director eases off.")]
        public float lowRating = 3.5f;

        [Header("Spawn interval multipliers")]
        public float busyMultiplier = 0.75f;
        public float easyMultiplier = 1.5f;
        [Tooltip("How quickly the multiplier moves towards its target (per second).")]
        public float adjustSpeed = 0.1f;

        /// <summary>Multiplied into the time between customer arrivals.</summary>
        public float SpawnIntervalMultiplier { get; private set; } = 1f;
        /// <summary>0 = player is cruising, 1 = player is overwhelmed.</summary>
        public float Stress { get; private set; }

        void Awake() { Instance = this; }

        public void ResetForNight() { SpawnIntervalMultiplier = 1f; Stress = 0f; }

        void Update()
        {
            if (!GameManager.IsPlaying) return;

            Stress = MeasureStress();
            float target = Mathf.Lerp(busyMultiplier, easyMultiplier, Stress);
            SpawnIntervalMultiplier = Mathf.MoveTowards(SpawnIntervalMultiplier, target, adjustSpeed * Time.deltaTime);
        }

        /// <summary>Combines the rating, how impatient the customers are and how dirty the restaurant is.</summary>
        float MeasureStress()
        {
            // 1. Rating: 0 at highRating or above, 1 at lowRating or below.
            float ratingStress = Mathf.InverseLerp(highRating, lowRating, RatingManager.Instance.Rating);

            // 2. Customers: average impatience of everyone who is still waiting.
            float impatience = 0f;
            int waiting = 0;
            foreach (var c in CustomerAI.Customers)
            {
                if (c.WasServed) continue;
                impatience += 1f - c.Patience01;
                waiting++;
            }
            float customerStress = waiting > 0 ? impatience / waiting : 0f;

            // 3. Hygiene: spills and rats on the loose.
            float messStress = Mathf.Clamp01((Spill.All.Count * 0.5f + RatAI.Rats.Count * 0.25f));

            return Mathf.Clamp01(ratingStress * 0.5f + customerStress * 0.3f + messStress * 0.2f);
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying) return;
            DebugDraw.Label(transform.position + Vector3.up * 3f,
                "Director: stress " + Stress.ToString("0.00") + " | spawn interval x" + SpawnIntervalMultiplier.ToString("0.00"),
                Color.magenta);
        }
    }
}
