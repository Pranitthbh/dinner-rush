using System;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Owns the restaurant's star rating (0-5, carried over between nights).
    /// Every change goes through Apply(), which clamps the value, shows the floating popup
    /// and checks whether the inspector closes the restaurant.
    /// All numbers come from the RatingConfig asset.
    /// </summary>
    public class RatingManager : MonoBehaviour
    {
        public static RatingManager Instance { get; private set; }

        public RatingConfig config;

        public float Rating { get; private set; }

        /// <summary>Raised whenever the rating value changes (HUD stars listen).</summary>
        public event Action<float> OnRatingChanged;
        /// <summary>Raised for every rating event: (delta, reason, world position). Used for the floating popups.</summary>
        public event Action<float, string, Vector3> OnRatingEvent;

        void Awake()
        {
            Instance = this;
            Rating = config != null ? config.startRating : 5f;
        }

        public void ResetRating()
        {
            Rating = config.startRating;
            if (OnRatingChanged != null) OnRatingChanged(Rating);
        }

        /// <summary>Change the rating by delta and tell the player why.</summary>
        public void Apply(float delta, string reason, Vector3 worldPosition)
        {
            Rating = Mathf.Clamp(Rating + delta, config.minRating, config.maxRating);
            Rating = Mathf.Round(Rating * 100f) / 100f;   // avoid float drift such as 3.7499998
            if (OnRatingChanged != null) OnRatingChanged(Rating);
            if (OnRatingEvent != null) OnRatingEvent(delta, reason, worldPosition);

            // Rating at or below the closure threshold at ANY time: the inspector shuts the restaurant.
            if (Rating <= config.closureThreshold && GameManager.Instance != null)
                GameManager.Instance.CloseRestaurant();
        }

        /// <summary>
        /// Customer events are applied when the customer leaves the restaurant.
        ///   served, patience above 50%  : +0.2
        ///   served, patience below 50%  : +0.05
        ///   complained (patience < 25%) : -0.1
        ///   left angry, never served    : -0.3
        /// </summary>
        public void ApplyCustomerLeft(CustomerAI c)
        {
            Vector3 pos = c.transform.position + Vector3.up * 1.6f;

            if (c.WasServed)
            {
                if (c.PatienceWhenServed > config.happyPatienceThreshold)
                    Apply(config.servedHappy, "Happy customer", pos);
                else
                    Apply(config.servedLate, "Slow service", pos);

                if (c.Complained) Apply(config.complaint, "Complaint", pos + Vector3.up * 0.5f);
            }
            else if (c.LeftAngry)
            {
                Apply(config.leftAngry, "Left angry", pos);
                if (c.Complained && config.complaintStacksWithAngryLeave)
                    Apply(config.complaint, "Complaint", pos + Vector3.up * 0.5f);
            }
        }

        /// <summary>Inspector penalty for a problem it has just seen.</summary>
        public void ApplyInspectorPenalty(ProblemType type, Vector3 worldPosition)
        {
            string reason = type == ProblemType.Rat ? "Rat spotted!" :
                            type == ProblemType.Spill ? "Food on the floor!" : "Dirty plate!";
            Apply(config.GetPenalty(type), reason, worldPosition + Vector3.up * 0.8f);
        }
    }
}
