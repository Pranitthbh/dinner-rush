using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Our own navigation grid (NO Unity NavMesh).
    /// The restaurant floor is cut into square cells. A cell is walkable when it lies inside one of the
    /// "floor areas" and no obstacle collider (walls, furniture) overlaps it.
    /// A* (see AStarPathfinder) searches over these cells.
    /// </summary>
    public class PathGrid : MonoBehaviour
    {
        public static PathGrid Instance { get; private set; }

        [Header("Grid")]
        [Tooltip("World-space corner (x,z) with the smallest coordinates.")]
        public Vector2 worldMin = new Vector2(-10f, -6f);
        public Vector2 worldMax = new Vector2(13f, 6f);
        public float cellSize = 0.5f;

        [Header("Walkable areas (x, z, width, depth). Cells outside every area are blocked.")]
        public Rect[] floorAreas;

        [Header("Obstacles")]
        public LayerMask obstacleMask;
        [Tooltip("Obstacles are grown by this much so characters do not clip through furniture.")]
        public float agentRadius = 0.22f;

        [Header("Debug")]
        public bool drawGrid = true;

        bool[,] walkable;
        public int Width { get; private set; }
        public int Height { get; private set; }

        void Awake()
        {
            Instance = this;
            Build();
        }

        /// <summary>Scans the scene once and records which cells are walkable.</summary>
        public void Build()
        {
            Width = Mathf.RoundToInt((worldMax.x - worldMin.x) / cellSize);
            Height = Mathf.RoundToInt((worldMax.y - worldMin.y) / cellSize);
            walkable = new bool[Width, Height];
            Physics.SyncTransforms();

            var half = new Vector3(agentRadius, 1f, agentRadius);
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    Vector3 c = CellToWorld(new Vector2Int(x, y));
                    bool onFloor = false;
                    if (floorAreas != null)
                        foreach (var r in floorAreas)
                            if (r.Contains(new Vector2(c.x, c.z))) { onFloor = true; break; }

                    bool blocked = Physics.CheckBox(c + Vector3.up * 1.05f, half, Quaternion.identity,
                        obstacleMask, QueryTriggerInteraction.Ignore);
                    walkable[x, y] = onFloor && !blocked;
                }
            }
        }

        // ---------- coordinate conversion ----------

        public Vector2Int WorldToCell(Vector3 world)
        {
            int x = Mathf.FloorToInt((world.x - worldMin.x) / cellSize);
            int y = Mathf.FloorToInt((world.z - worldMin.y) / cellSize);
            return new Vector2Int(x, y);
        }

        /// <summary>Centre of a cell in world space (y = 0, the floor).</summary>
        public Vector3 CellToWorld(Vector2Int cell)
        {
            return new Vector3(worldMin.x + (cell.x + 0.5f) * cellSize, 0f, worldMin.y + (cell.y + 0.5f) * cellSize);
        }

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Width && c.y < Height;

        public bool IsWalkable(Vector2Int c) => InBounds(c) && walkable[c.x, c.y];

        public bool IsWalkableWorld(Vector3 world) => IsWalkable(WorldToCell(world));

        /// <summary>
        /// Breadth-first search outward from a cell until a walkable one is found.
        /// Used when a target (a chair, a table, a spill next to a wall) is itself not walkable.
        /// </summary>
        public Vector2Int NearestWalkable(Vector2Int start, int maxRadius = 8)
        {
            if (IsWalkable(start)) return start;
            Vector3 origin = CellToWorld(start);
            Vector2Int best = start;
            float bestDist = float.MaxValue;
            for (int r = 1; r <= maxRadius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue; // only the ring
                        var c = new Vector2Int(start.x + dx, start.y + dy);
                        if (!IsWalkable(c)) continue;
                        float d = (CellToWorld(c) - origin).sqrMagnitude;
                        if (d < bestDist) { bestDist = d; best = c; }
                    }
                }
                if (bestDist < float.MaxValue) return best;
            }
            return start;
        }

        public Vector3 NearestWalkablePoint(Vector3 world)
        {
            if (IsWalkableWorld(world)) return new Vector3(world.x, 0f, world.z);
            return CellToWorld(NearestWalkable(WorldToCell(world)));
        }

        /// <summary>
        /// True when a straight line between two points only crosses walkable cells.
        /// Used to smooth A* paths and for the rats' line of sight.
        /// </summary>
        public bool HasClearLine(Vector3 a, Vector3 b)
        {
            float dist = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / (cellSize * 0.4f)));
            for (int i = 0; i <= steps; i++)
            {
                if (!IsWalkableWorld(Vector3.Lerp(a, b, i / (float)steps))) return false;
            }
            return true;
        }

        /// <summary>Random walkable position, optionally within a radius of a point.</summary>
        public Vector3 RandomWalkablePoint(Vector3? around = null, float radius = 0f)
        {
            for (int i = 0; i < 40; i++)
            {
                Vector2Int c;
                if (around.HasValue)
                {
                    Vector2 r = Random.insideUnitCircle * radius;
                    c = WorldToCell(around.Value + new Vector3(r.x, 0f, r.y));
                }
                else
                {
                    c = new Vector2Int(Random.Range(0, Width), Random.Range(0, Height));
                }
                if (IsWalkable(c)) return CellToWorld(c);
            }
            return around ?? CellToWorld(NearestWalkable(new Vector2Int(Width / 2, Height / 2)));
        }

        void OnDrawGizmos()
        {
            if (!drawGrid || walkable == null) return;
            // Faint overlay: blocked cells in red so the walkable area can be checked at a glance.
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.25f);
            var size = new Vector3(cellSize * 0.9f, 0.02f, cellSize * 0.9f);
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (!walkable[x, y])
                        Gizmos.DrawCube(CellToWorld(new Vector2Int(x, y)) + Vector3.up * 0.03f, size);
        }
    }
}
