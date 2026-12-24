using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Food mess on the floor, created when a waiter drops a plate.
    /// Waiters clean it, rats eat it, the inspector penalises it.
    /// </summary>
    [RequireComponent(typeof(SmellSource))]
    public class Spill : MonoBehaviour, IInspectable
    {
        public static readonly List<Spill> All = new List<Spill>();

        [Tooltip("How many rat-seconds of eating it takes to finish this spill.")]
        public float foodAmount = 4f;

        /// <summary>Waiter that is on its way to clean this spill.</summary>
        [System.NonSerialized] public WaiterAI ClaimedBy;

        float remaining;
        Vector3 startScale;
        bool removed;

        public ProblemType ProblemType => ProblemType.Spill;
        public Vector3 Position => transform.position;
        public bool IsProblemActive => !removed && this != null;
        public SmellSource Smell { get; private set; }

        void Awake()
        {
            Smell = GetComponent<SmellSource>();
            remaining = foodAmount;
            startScale = transform.localScale;
        }

        void OnEnable() { All.Add(this); ProblemRegistry.Register(this); }
        void OnDisable() { All.Remove(this); ProblemRegistry.Unregister(this); }

        /// <summary>Called by a rat while it eats. Returns true when the spill has been completely eaten.</summary>
        public bool Eat(float amount)
        {
            if (removed) return true;
            remaining -= amount;
            // Shrink the mess so the player can see it being eaten.
            transform.localScale = startScale * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(remaining / foodAmount));
            if (remaining <= 0f) { Remove(); return true; }
            return false;
        }

        /// <summary>Cleaned by a waiter or finished by a rat.</summary>
        public void Remove()
        {
            if (removed) return;
            removed = true;
            Destroy(gameObject);
        }
    }
}
