using UnityEngine;
using UnityEngine.UI;

namespace DinnerRush
{
    /// <summary>
    /// Row of five stars that can show half stars. Each star is two images: a dark background star
    /// and a gold "fill" star on top whose horizontal fill amount is 0, 0.5 or 1.
    /// </summary>
    public class StarDisplay : MonoBehaviour
    {
        [Tooltip("The five gold fill images, left to right (Image Type = Filled, Horizontal).")]
        public Image[] fills;

        /// <summary>Shows a rating from 0 to 5, rounded DOWN to a half star (3.75 shows as 3.5 stars).</summary>
        public void SetRating(float rating)
        {
            float halves = Mathf.Floor(rating * 2f + 0.001f) / 2f;
            for (int i = 0; i < fills.Length; i++)
                fills[i].fillAmount = Mathf.Clamp01(halves - i);
        }
    }
}
