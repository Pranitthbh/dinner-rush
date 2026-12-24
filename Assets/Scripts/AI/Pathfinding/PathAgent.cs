using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Moves a character along an A* path. Every walking character (customers, waiters, chef, inspector)
    /// has one of these; the AI scripts only say WHERE to go via SetDestination().
    /// </summary>
    public class PathAgent : MonoBehaviour
    {
        public float speed = 2.6f;
        [Tooltip("Degrees per second the character turns to face its walking direction.")]
        public float turnSpeed = 600f;
        public Color gizmoColor = Color.cyan;

        List<Vector3> path;
        int index;

        public bool IsMoving { get; private set; }
        public Vector3 Destination { get; private set; }
        /// <summary>Total metres walked since spawn (used by the waiter's spill roll).</summary>
        public float DistanceTravelled { get; private set; }

        /// <summary>Metres left on the current path.</summary>
        public float RemainingDistance
        {
            get
            {
                if (!IsMoving || path == null) return 0f;
                float d = Vector3.Distance(transform.position, path[index]);
                for (int i = index; i < path.Count - 1; i++) d += Vector3.Distance(path[i], path[i + 1]);
                return d;
            }
        }

        /// <summary>Plans a path with A* and starts walking. Returns false when no path exists.</summary>
        public bool SetDestination(Vector3 target)
        {
            var grid = PathGrid.Instance;
            if (grid == null) return false;

            Destination = grid.NearestWalkablePoint(target);
            path = AStarPathfinder.FindPath(grid, transform.position, Destination);
            index = 0;
            IsMoving = path != null && path.Count > 0;
            return path != null;
        }

        public void Stop()
        {
            IsMoving = false;
            path = null;
        }

        /// <summary>Instantly moves the agent (used when resetting between nights).</summary>
        public void Warp(Vector3 position, Quaternion rotation)
        {
            Stop();
            transform.SetPositionAndRotation(position, rotation);
        }

        void Update()
        {
            if (!IsMoving) return;

            Vector3 target = path[index];
            Vector3 pos = transform.position;
            Vector3 to = target - pos;
            to.y = 0f;
            float step = speed * Time.deltaTime;

            if (to.magnitude <= step)
            {
                // Reached this waypoint: snap to it and aim for the next one.
                transform.position = new Vector3(target.x, pos.y, target.z);
                DistanceTravelled += to.magnitude;
                index++;
                if (index >= path.Count) { IsMoving = false; }
                return;
            }

            Vector3 dir = to.normalized;
            transform.position = pos + dir * step;
            DistanceTravelled += step;
            FaceDirection(dir);
        }

        /// <summary>Smoothly turn towards a direction (also used by AI scripts while standing).</summary>
        public void FaceDirection(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        void OnDrawGizmos()
        {
            // Debug gizmo: the A* path this agent is following.
            if (!IsMoving || path == null) return;
            DebugDraw.Path(transform.position, path, index, gizmoColor);
        }
    }
}
