using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>A hole in the wall. Rats spawn here and leave through here.</summary>
    public class RatHole : MonoBehaviour
    {
        public static readonly List<RatHole> All = new List<RatHole>();

        [Tooltip("Floor position just in front of the hole (must be on a walkable grid cell).")]
        public Transform mouth;

        public Vector3 MouthPosition => mouth != null ? mouth.position : transform.position;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Closest hole to a position, optionally avoiding holes close to a threat (the player).</summary>
        public static RatHole Nearest(Vector3 from, Vector3? avoid = null, float avoidRadius = 0f)
        {
            RatHole best = null;
            float bestDist = float.MaxValue;
            foreach (var h in All)
            {
                float d = Vector3.Distance(from, h.MouthPosition);
                if (avoid.HasValue && Vector3.Distance(avoid.Value, h.MouthPosition) < avoidRadius) d += 100f;
                if (d < bestDist) { bestDist = d; best = h; }
            }
            return best;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.2f, 0.1f);
            Gizmos.DrawWireSphere(MouthPosition, 0.25f);
        }
    }
}
