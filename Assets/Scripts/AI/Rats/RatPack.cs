using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// A group of rats that spawned together. The pack shares two pieces of knowledge:
    ///   - a wander target (so the group explores together), and
    ///   - food one member has found (so the others follow it there).
    /// The actual "moving as a group" comes from the flocking forces in RatAI.
    /// </summary>
    public class RatPack
    {
        public readonly List<RatAI> Members = new List<RatAI>();

        /// <summary>Point the pack is currently exploring towards.</summary>
        public Vector3 WanderTarget;
        /// <summary>Food discovered by any member (shared with the whole pack).</summary>
        public SmellSource SharedFood;

        float wanderTimer;

        public bool IsEmpty => Members.Count == 0;

        /// <summary>Average position of the pack (used for cohesion).</summary>
        public Vector3 Centre
        {
            get
            {
                if (Members.Count == 0) return Vector3.zero;
                Vector3 sum = Vector3.zero;
                foreach (var m in Members) sum += m.transform.position;
                return sum / Members.Count;
            }
        }

        public void Tick(float deltaTime)
        {
            Members.RemoveAll(m => m == null);
            if (SharedFood == null) SharedFood = null;   // Unity "fake null" after the food was destroyed

            // Pick a new place to explore every few seconds, or when the pack has arrived.
            wanderTimer -= deltaTime;
            if (wanderTimer <= 0f || (Centre - WanderTarget).sqrMagnitude < 1f)
            {
                WanderTarget = PathGrid.Instance.RandomWalkablePoint();
                wanderTimer = Random.Range(5f, 8f);
            }
        }
    }
}
