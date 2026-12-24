using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Something rats can smell (a food spill or a dirty plate).
    /// The smell radius GROWS the longer the food sits there, so ignoring a mess makes it attract rats from further away.
    /// </summary>
    public class SmellSource : MonoBehaviour
    {
        public static readonly List<SmellSource> All = new List<SmellSource>();

        [Tooltip("Radius the moment the food appears.")]
        public float baseRadius = 2f;
        [Tooltip("Metres added to the radius per second.")]
        public float growthPerSecond = 0.15f;
        public float maxRadius = 9f;
        [Tooltip("How attractive this food is. Spills are much stronger than plates.")]
        public float strength = 1f;
        [Tooltip("How close a rat must get to start eating.")]
        public float eatRange = 0.9f;
        public Color gizmoColor = new Color(1f, 0.6f, 0.1f);

        float age;
        /// <summary>Seconds since the food appeared.</summary>
        public float Age => age;

        /// <summary>Current smell radius in metres.</summary>
        public float Radius => Mathf.Min(maxRadius, baseRadius + growthPerSecond * age);
        public Vector3 Position => transform.position;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update() { age += Time.deltaTime; }

        void OnDrawGizmos()
        {
            // Debug gizmo: rat smell radius around spills and plates.
            DebugDraw.Circle(new Vector3(transform.position.x, 0.05f, transform.position.z), Radius, gizmoColor);
            DebugDraw.Label(transform.position + Vector3.up * 0.4f, "smell " + Radius.ToString("F1") + "m", gizmoColor);
        }
    }
}
