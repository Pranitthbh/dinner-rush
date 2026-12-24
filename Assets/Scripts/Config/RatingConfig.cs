using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Every number used by the rating system lives here so the team can tweak
    /// balance from one asset (Assets/Config/RatingConfig.asset) without touching code.
    /// </summary>
    [CreateAssetMenu(menuName = "Dinner Rush/Rating Config", fileName = "RatingConfig")]
    public class RatingConfig : ScriptableObject
    {
        [Header("General")]
        [Tooltip("Rating at the start of a new game.")]
        public float startRating = 5f;
        public float minRating = 0f;
        public float maxRating = 5f;

        [Tooltip("At the end of a night the rating must be ABOVE this value to continue.")]
        public float nightPassThreshold = 3f;

        [Tooltip("If the rating is at or below this value at any time, the inspector closes the restaurant.")]
        public float closureThreshold = 1f;

        [Header("Customer events (applied when the customer leaves)")]
        [Tooltip("Patience (0-1) above which a served customer counts as happy.")]
        [Range(0f, 1f)] public float happyPatienceThreshold = 0.5f;
        public float servedHappy = 0.2f;
        public float servedLate = 0.05f;

        [Tooltip("Patience (0-1) below which the customer complains.")]
        [Range(0f, 1f)] public float complaintPatienceThreshold = 0.25f;
        public float complaint = -0.1f;
        public float leftAngry = -0.3f;

        [Tooltip("If true, a customer who complained AND left angry costs both penalties (-0.4 total). " +
                 "If false, the angry-leave penalty replaces the complaint.")]
        public bool complaintStacksWithAngryLeave = false;

        [Header("Inspector events (applied when the inspector sees the problem)")]
        public float dirtyPlate = -0.2f;
        public float spill = -0.3f;
        public float rat = -0.5f;

        [Tooltip("Seconds before the inspector may penalise the SAME rat / spill / plate again.")]
        public float repenaliseDelay = 10f;

        /// <summary>Penalty for a given problem type.</summary>
        public float GetPenalty(ProblemType type)
        {
            switch (type)
            {
                case ProblemType.DirtyPlate: return dirtyPlate;
                case ProblemType.Spill: return spill;
                default: return rat;
            }
        }
    }
}
