using System;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>The three dishes on the menu.</summary>
    public enum MealType { A, B, C }

    /// <summary>Data for one dish: how long it cooks, what it costs and what it looks like.</summary>
    [Serializable]
    public class MealDefinition
    {
        public MealType type;
        public string displayName = "Meal";
        public float cookTime = 5f;
        public int price = 10;
        [Tooltip("Plate with the finished food on it (placed on the pass / carried / served).")]
        public GameObject platePrefab;
        [Tooltip("Raw ingredient the chef takes from the shelf.")]
        public GameObject ingredientPrefab;
        [Tooltip("Icon shown in the order bubble and on the HUD.")]
        public Sprite icon;
    }

    /// <summary>Difficulty settings for one night.</summary>
    [Serializable]
    public class NightSettings
    {
        [Tooltip("Average seconds between customer arrivals.")]
        public float customerSpawnInterval = 12f;
        [Tooltip("Maximum customers inside the restaurant at once.")]
        public int maxCustomers = 4;
        [Tooltip("Seconds for a customer's patience to drain from 100% to 0%.")]
        public float patienceSeconds = 80f;
        [Tooltip("Seconds between rat packs.")]
        public float ratPackInterval = 30f;
        public int ratPackSize = 2;
    }

    /// <summary>
    /// General (non-rating) game balance values and prefab references.
    /// Asset lives at Assets/Config/GameConfig.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Dinner Rush/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Nights")]
        public float nightLengthSeconds = 120f;
        public NightSettings[] nights = new NightSettings[5];

        [Header("Menu")]
        public MealDefinition[] meals = new MealDefinition[3];

        [Header("Customers")]
        public float eatSeconds = 5f;
        public float paySeconds = 1f;
        [Tooltip("Tip as a fraction of the price when patience is 100%.")]
        public float maxTipFraction = 0.3f;
        [Tooltip("Patience restored (0-1) when the player takes the order.")]
        public float orderTakenPatienceBonus = 0.1f;

        [Header("Waiters")]
        [Range(0f, 1f)] public float spillChance = 0.18f;
        public float cleanSpillSeconds = 2f;
        [Tooltip("Seconds a spill lies on the floor before a waiter goes to clean it (gives rats a chance to reach it).")]
        public float spillNoticeDelay = 6f;
        public float clearPlateSeconds = 1f;

        [Header("Player")]
        public float takeOrderRange = 2.3f;
        public float handInRange = 2.2f;
        public float distractRange = 3f;
        public float distractDuration = 5f;
        public float distractCooldown = 15f;

        [Header("Rats")]
        public float ratFleeRadius = 3f;
        public float firstRatDelay = 22f;
        public int maxRats = 8;

        [Header("Inspector")]
        public float inspectorArrivalDelay = 6f;

        [Header("Prefabs")]
        public GameObject[] customerPrefabs;
        public GameObject ratPrefab;
        public GameObject spillPrefab;
        public GameObject dirtyPlatePrefab;

        public MealDefinition GetMeal(MealType type)
        {
            foreach (var m in meals)
                if (m.type == type) return m;
            return meals[0];
        }

        /// <summary>Night numbers are 1-based.</summary>
        public NightSettings GetNight(int night)
        {
            int i = Mathf.Clamp(night - 1, 0, nights.Length - 1);
            return nights[i];
        }

        public int NightCount => nights.Length;
    }
}
