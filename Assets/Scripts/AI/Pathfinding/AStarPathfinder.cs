using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// A* search over the PathGrid. Written by hand for the AI for Games module.
    ///
    ///   f(n) = g(n) + h(n)
    ///   g = cost of the path from the start to n (1 per straight step, 1.41 per diagonal step)
    ///   h = octile distance to the goal (admissible on an 8-connected grid, so the path is optimal)
    ///
    /// The open set is a binary min-heap ordered by f.
    /// </summary>
    public static class AStarPathfinder
    {
        const float Straight = 1f;
        const float Diagonal = 1.41421356f;

        // 8 neighbours: 4 straight, then 4 diagonal.
        static readonly Vector2Int[] Neighbours =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        // Per-search data, reused between searches to avoid garbage.
        static float[] gCost;
        static int[] parent;
        static int[] visitStamp;   // which search last touched a cell (saves clearing the arrays)
        static bool[] closed;
        static int stamp;
        static readonly MinHeap open = new MinHeap();

        /// <summary>
        /// Finds a path between two world positions. Returns world-space waypoints (start excluded),
        /// or null when there is no route. Start/goal are snapped to the nearest walkable cell.
        /// </summary>
        public static List<Vector3> FindPath(PathGrid grid, Vector3 from, Vector3 to, bool smooth = true)
        {
            if (grid == null) return null;

            Vector2Int start = grid.NearestWalkable(grid.WorldToCell(from));
            Vector2Int goal = grid.NearestWalkable(grid.WorldToCell(to));
            if (!grid.IsWalkable(start) || !grid.IsWalkable(goal)) return null;

            int w = grid.Width, h = grid.Height, count = w * h;
            if (gCost == null || gCost.Length != count)
            {
                gCost = new float[count];
                parent = new int[count];
                visitStamp = new int[count];
                closed = new bool[count];
            }
            stamp++;
            open.Clear();

            int startIdx = start.x + start.y * w;
            int goalIdx = goal.x + goal.y * w;
            Touch(startIdx);
            gCost[startIdx] = 0f;
            open.Push(startIdx, Heuristic(start, goal));

            while (open.Count > 0)
            {
                int current = open.Pop();
                if (closed[current]) continue;      // stale heap entry
                closed[current] = true;
                if (current == goalIdx) break;

                var c = new Vector2Int(current % w, current / w);
                for (int i = 0; i < Neighbours.Length; i++)
                {
                    Vector2Int n = c + Neighbours[i];
                    if (!grid.IsWalkable(n)) continue;

                    bool diagonal = i >= 4;
                    if (diagonal)
                    {
                        // No corner cutting: both straight neighbours must be free.
                        if (!grid.IsWalkable(new Vector2Int(c.x + Neighbours[i].x, c.y)) ||
                            !grid.IsWalkable(new Vector2Int(c.x, c.y + Neighbours[i].y))) continue;
                    }

                    int nIdx = n.x + n.y * w;
                    Touch(nIdx);
                    if (closed[nIdx]) continue;

                    float tentative = gCost[current] + (diagonal ? Diagonal : Straight);
                    if (tentative < gCost[nIdx])
                    {
                        gCost[nIdx] = tentative;
                        parent[nIdx] = current;
                        open.Push(nIdx, tentative + Heuristic(n, goal));
                    }
                }
            }

            if (visitStamp[goalIdx] != stamp || !closed[goalIdx]) return null; // goal never reached

            // Walk the parent links back from the goal to rebuild the path.
            var cells = new List<Vector3>();
            int idx = goalIdx;
            while (idx != startIdx)
            {
                cells.Add(grid.CellToWorld(new Vector2Int(idx % w, idx / w)));
                idx = parent[idx];
            }
            cells.Reverse();

            return smooth ? Smooth(grid, from, cells) : cells;
        }

        /// <summary>Marks a cell as used by the current search and resets its data the first time it is seen.</summary>
        static void Touch(int idx)
        {
            if (visitStamp[idx] == stamp) return;
            visitStamp[idx] = stamp;
            gCost[idx] = float.MaxValue;
            parent[idx] = -1;
            closed[idx] = false;
        }

        /// <summary>Octile distance: the exact cost on an empty 8-connected grid.</summary>
        static float Heuristic(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Straight * Mathf.Max(dx, dy) + (Diagonal - Straight) * Mathf.Min(dx, dy);
        }

        /// <summary>
        /// "String pulling": drops waypoints that can be skipped in a straight line.
        /// Turns the zig-zag grid path into natural-looking straight segments.
        /// </summary>
        static List<Vector3> Smooth(PathGrid grid, Vector3 from, List<Vector3> path)
        {
            if (path.Count <= 1) return path;
            var result = new List<Vector3>();
            Vector3 anchor = grid.NearestWalkablePoint(from);
            int i = 0;
            while (i < path.Count)
            {
                // Find the furthest waypoint that is still visible from the anchor.
                int furthest = i;
                for (int j = path.Count - 1; j > i; j--)
                {
                    if (grid.HasClearLine(anchor, path[j])) { furthest = j; break; }
                }
                result.Add(path[furthest]);
                anchor = path[furthest];
                i = furthest + 1;
            }
            return result;
        }

        /// <summary>Total length of a path in metres.</summary>
        public static float PathLength(Vector3 from, List<Vector3> path)
        {
            if (path == null) return 0f;
            float len = 0f;
            Vector3 prev = from;
            foreach (var p in path) { len += Vector3.Distance(prev, p); prev = p; }
            return len;
        }

        /// <summary>Tiny binary min-heap (priority queue) keyed by f-cost.</summary>
        class MinHeap
        {
            readonly List<int> items = new List<int>();
            readonly List<float> keys = new List<float>();
            public int Count => items.Count;

            public void Clear() { items.Clear(); keys.Clear(); }

            public void Push(int item, float key)
            {
                items.Add(item); keys.Add(key);
                int i = items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (keys[p] <= keys[i]) break;
                    Swap(i, p); i = p;
                }
            }

            public int Pop()
            {
                int top = items[0];
                int last = items.Count - 1;
                items[0] = items[last]; keys[0] = keys[last];
                items.RemoveAt(last); keys.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, smallest = i;
                    if (l < items.Count && keys[l] < keys[smallest]) smallest = l;
                    if (r < items.Count && keys[r] < keys[smallest]) smallest = r;
                    if (smallest == i) break;
                    Swap(i, smallest); i = smallest;
                }
                return top;
            }

            void Swap(int a, int b)
            {
                int ti = items[a]; items[a] = items[b]; items[b] = ti;
                float tk = keys[a]; keys[a] = keys[b]; keys[b] = tk;
            }
        }
    }
}
