using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Helper functions for the debug gizmos used to demo the AI
    /// (A* paths, view cones, smell circles, state labels). Call these from OnDrawGizmos().
    /// </summary>
    public static class DebugDraw
    {
        /// <summary>Text label in the Scene view (e.g. a character's current AI state).</summary>
        public static void Label(Vector3 position, string text, Color color)
        {
#if UNITY_EDITOR
            var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel);
            style.normal.textColor = color;
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 11;
            UnityEditor.Handles.Label(position, text, style);
#endif
        }

        /// <summary>Flat circle on the floor.</summary>
        public static void Circle(Vector3 centre, float radius, Color color, int segments = 40)
        {
            Gizmos.color = color;
            Vector3 prev = centre + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                Vector3 next = centre + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        /// <summary>Flat view cone (two edges plus an arc).</summary>
        public static void Cone(Vector3 origin, Vector3 forward, float halfAngleDeg, float distance, Color color, int segments = 16)
        {
            Gizmos.color = color;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) return;
            forward.Normalize();
            Vector3 prev = origin + Quaternion.Euler(0f, -halfAngleDeg, 0f) * forward * distance;
            Gizmos.DrawLine(origin, prev);
            for (int i = 1; i <= segments; i++)
            {
                float a = Mathf.Lerp(-halfAngleDeg, halfAngleDeg, i / (float)segments);
                Vector3 next = origin + Quaternion.Euler(0f, a, 0f) * forward * distance;
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            Gizmos.DrawLine(origin, prev);
        }

        /// <summary>Polyline for an A* path, starting at the agent's position.</summary>
        public static void Path(Vector3 from, List<Vector3> path, int startIndex, Color color)
        {
            if (path == null) return;
            Gizmos.color = color;
            Vector3 lift = Vector3.up * 0.1f;
            Vector3 prev = from + lift;
            for (int i = startIndex; i < path.Count; i++)
            {
                Vector3 p = path[i] + lift;
                Gizmos.DrawLine(prev, p);
                Gizmos.DrawSphere(p, 0.07f);
                prev = p;
            }
        }
    }
}
