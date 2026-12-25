using System.Collections.Generic;
using DinoHunt.Arena;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Batch
{
    /// <summary>
    /// A* over a coarse occupancy grid built from the arena's boxes. The headless counterpart
    /// to NavMeshPathfinder, so batch matches route around buildings the way played ones do.
    ///
    /// Deliberately grid-based rather than a NavMesh reimplementation: the arena is flat with
    /// axis-aligned obstacles, so a grid captures the routing decisions that matter (which way
    /// around a building, which lane to the nest) without any Unity subsystem. Paths are
    /// string-pulled afterwards so agents walk clean diagonals instead of stair-stepping.
    ///
    /// Fidelity note: this will not produce byte-identical routes to Unity's NavMesh. Batch runs
    /// are internally consistent and reproducible, which is what research requires; they are not
    /// claimed to be step-for-step identical to a rendered match.
    /// </summary>
    public sealed class GridPathfinder : IPathfinder, IGroundCheck
    {
        private readonly float _cell;
        private readonly float _originX, _originZ;
        private readonly int _w, _h;
        private readonly bool[] _blocked;

        // A* scratch, reused across queries so repathing doesn't allocate.
        private readonly float[] _g;
        private readonly int[] _cameFrom;
        private readonly int[] _stamp;
        private int _currentStamp;
        private readonly int[] _closed;
        private readonly int[] _region; // connected walkable area each open cell belongs to
        private readonly MinHeap _open;

        public GridPathfinder(IReadOnlyList<ArenaBox> boxes, ArenaLayout layout, float cellSize = 0f, float agentRadius = 0f)
        {
            // 0 = what the map calls for: open ground or doors and trenches.
            if (cellSize <= 0f) cellSize = ArenaGeometry.GridCell(layout);
            if (agentRadius <= 0f) agentRadius = ArenaGeometry.Clearance(layout);
            _cell = cellSize;
            // The walkable ground is the square ArenaBuilder lays, wider than the field itself: units can
            // go round the outside. A whole number of cells either side of the centre line mirrors the
            // grid exactly like the arena, so neither team gets the better rounding.
            int half = Mathf.FloorToInt((ArenaGeometry.Extent(layout) + ArenaGeometry.GroundMargin - agentRadius) / cellSize);
            _originX = _originZ = -half * cellSize;
            _w = _h = half * 2 + 1;

            _blocked = new bool[_w * _h];
            _g = new float[_w * _h];
            _cameFrom = new int[_w * _h];
            _stamp = new int[_w * _h];
            _closed = new int[_w * _h];
            _region = new int[_w * _h];
            _open = new MinHeap(1024);

            // Block the cells whose centre is within the agent radius of an obstacle: the clearance the
            // game's NavMesh uses. Rounding outwards instead, on coarser cells, closed real gaps, and with
            // no route left units walked straight through the walls. A point rounds to a centre at most
            // half a cell away, so keep agentRadius above that or a route can graze a block.
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].IsOverhead) continue; // a door frame's top: walk under it
                Vector3 mn = boxes[i].Min, mx = boxes[i].Max;
                int x0 = ClampX(Mathf.CeilToInt((mn.x - agentRadius - _originX) / _cell));
                int x1 = ClampX(Mathf.FloorToInt((mx.x + agentRadius - _originX) / _cell));
                int z0 = ClampZ(Mathf.CeilToInt((mn.z - agentRadius - _originZ) / _cell));
                int z1 = ClampZ(Mathf.FloorToInt((mx.z + agentRadius - _originZ) / _cell));

                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        if (boxes[i].Yaw == 0f || boxes[i].DistanceXZ(CellCenter(z * _w + x)) <= agentRadius)
                            _blocked[z * _w + x] = true;
            }
            LabelRegions();
        }

        /// <summary>
        /// Number every connected walkable area once. A goal in a pocket the unit cannot enter is then
        /// spotted immediately, instead of by flooding the whole map on every repath.
        /// </summary>
        private void LabelRegions()
        {
            var queue = new Queue<int>();
            int label = 0;
            for (int i = 0; i < _blocked.Length; i++)
            {
                if (_blocked[i] || _region[i] != 0) continue;
                _region[i] = ++label;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue(), x = cur % _w, z = cur / _w;
                    if (x > 0) Join(cur - 1, label, queue);
                    if (x < _w - 1) Join(cur + 1, label, queue);
                    if (z > 0) Join(cur - _w, label, queue);
                    if (z < _h - 1) Join(cur + _w, label, queue);
                }
            }
        }

        private void Join(int cell, int label, Queue<int> queue)
        {
            if (_blocked[cell] || _region[cell] != 0) return;
            _region[cell] = label;
            queue.Enqueue(cell);
        }

        private int ClampX(int x) => x < 0 ? 0 : (x >= _w ? _w - 1 : x);
        private int ClampZ(int z) => z < 0 ? 0 : (z >= _h ? _h - 1 : z);

        private int CellX(float worldX) => ClampX(Mathf.RoundToInt((worldX - _originX) / _cell));
        private int CellZ(float worldZ) => ClampZ(Mathf.RoundToInt((worldZ - _originZ) / _cell));
        private Vector3 CellCenter(int idx)
        {
            int x = idx % _w, z = idx / _w;
            return new Vector3(_originX + x * _cell, 0f, _originZ + z * _cell);
        }

        public bool TryFindPath(Vector3 start, Vector3 end, List<Vector3> cornersOut)
        {
            cornersOut.Clear();

            // Open ground between the two points is the common case — skip the search entirely.
            if (Walkable(start, end))
            {
                cornersOut.Add(start);
                cornersOut.Add(end);
                return true;
            }

            int startIdx = NearestFree(CellZ(start.z) * _w + CellX(start.x));
            int goalIdx = startIdx < 0 ? -1 : NearestFree(CellZ(end.z) * _w + CellX(end.x), _region[startIdx]);
            if (startIdx < 0 || goalIdx < 0 || !Search(startIdx, goalIdx))
            {
                cornersOut.Add(start); // nowhere to go: stay put rather than walk through the walls
                return true;
            }

            // A goal in a pocket that cannot be walked into: go as near as possible and stop there, as a
            // NavMesh does. Carrying on to the goal itself would mean a straight line through a block.
            int endIdx = NearestFree(CellZ(end.z) * _w + CellX(end.x));
            if (_region[endIdx] != _region[startIdx]) end = CellCenter(goalIdx);

            // Walk the parent chain back, then reverse into world space.
            var raw = new List<Vector3>(32) { end };
            int cur = goalIdx;
            while (cur != startIdx)
            {
                raw.Add(CellCenter(cur));
                cur = _cameFrom[cur];
            }
            raw.Add(start);
            raw.Reverse();

            StringPull(raw, cornersOut);
            return true;
        }

        private bool Search(int startIdx, int goalIdx)
        {
            _currentStamp++;
            _open.Clear();

            _g[startIdx] = 0f;
            _stamp[startIdx] = _currentStamp;
            _cameFrom[startIdx] = startIdx;
            _open.Push(startIdx, Heuristic(startIdx, goalIdx));

            while (_open.Count > 0)
            {
                int cur = _open.Pop();
                if (cur == goalIdx) return true;

                if (_closed[cur] == _currentStamp) continue; // a stale, longer entry
                _closed[cur] = _currentStamp;

                int cx = cur % _w, cz = cur / _w;
                float gCur = _g[cur];

                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nx >= _w || nz < 0 || nz >= _h) continue;

                        int n = nz * _w + nx;
                        if (_blocked[n]) continue;

                        // Don't cut corners diagonally between two blocked cells.
                        if (dx != 0 && dz != 0 && (_blocked[cz * _w + nx] || _blocked[nz * _w + cx])) continue;

                        float step = (dx != 0 && dz != 0) ? 1.41421356f : 1f;
                        float ng = gCur + step;

                        if (_stamp[n] == _currentStamp && ng >= _g[n]) continue;
                        _stamp[n] = _currentStamp;
                        _g[n] = ng;
                        _cameFrom[n] = cur;
                        _open.Push(n, ng + Heuristic(n, goalIdx));
                    }
                }
            }
            return false;
        }

        private float Heuristic(int a, int b)
        {
            int ax = a % _w, az = a / _w, bx = b % _w, bz = b / _w;
            int dx = ax > bx ? ax - bx : bx - ax;
            int dz = az > bz ? az - bz : bz - az;
            int min = dx < dz ? dx : dz, max = dx < dz ? dz : dx;
            return max - min + 1.41421356f * min; // octile
        }

        /// <summary>
        /// Spiral out to the closest open cell — spawn points can sit inside inflated geometry. Pass a
        /// region to only accept cells that can be walked to from there.
        /// </summary>
        private int NearestFree(int idx, int region = 0)
        {
            if (Usable(idx, region)) return idx;
            int cx = idx % _w, cz = idx / _w;
            for (int r = 1; r < 24; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue; // ring only
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nx >= _w || nz < 0 || nz >= _h) continue;
                        int n = nz * _w + nx;
                        if (Usable(n, region)) return n;
                    }
                }
            }
            return -1;
        }

        private bool Usable(int idx, int region) => !_blocked[idx] && (region == 0 || _region[idx] == region);

        /// <summary>Drop intermediate corners the agent can simply walk past — turns stair-steps into clean legs.</summary>
        private void StringPull(List<Vector3> raw, List<Vector3> outCorners)
        {
            outCorners.Add(raw[0]);
            int anchor = 0;
            for (int i = 2; i < raw.Count; i++)
            {
                if (Walkable(raw[anchor], raw[i])) continue;
                outCorners.Add(raw[i - 1]);
                anchor = i - 1;
            }
            outCorners.Add(raw[raw.Count - 1]);
        }

        public bool IsClear(Vector3 from, Vector3 to) => Walkable(from, to);

        /// <summary>Sample the straight line between two points against the occupancy grid.</summary>
        private bool Walkable(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; d.y = 0f;
            float dist = d.magnitude;
            if (dist < 1e-4f) return true;

            int steps = Mathf.CeilToInt(dist / (_cell * 0.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = a.x + d.x * t, z = a.z + d.z * t;
                if (_blocked[CellZ(z) * _w + CellX(x)]) return false;
            }
            return true;
        }

        /// <summary>Tiny binary heap keyed by f-score. Ties break by insertion index, so searches stay deterministic.</summary>
        private sealed class MinHeap
        {
            private int[] _items;
            private float[] _keys;
            public int Count;

            public MinHeap(int capacity)
            {
                _items = new int[capacity];
                _keys = new float[capacity];
            }

            public void Clear() => Count = 0;

            public void Push(int item, float key)
            {
                if (Count == _items.Length)
                {
                    System.Array.Resize(ref _items, Count * 2);
                    System.Array.Resize(ref _keys, Count * 2);
                }
                int i = Count++;
                _items[i] = item;
                _keys[i] = key;
                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (_keys[parent] <= _keys[i]) break;
                    Swap(parent, i);
                    i = parent;
                }
            }

            public int Pop()
            {
                int top = _items[0];
                Count--;
                if (Count > 0)
                {
                    _items[0] = _items[Count];
                    _keys[0] = _keys[Count];
                    int i = 0;
                    while (true)
                    {
                        int l = i * 2 + 1, r = l + 1, best = i;
                        if (l < Count && _keys[l] < _keys[best]) best = l;
                        if (r < Count && _keys[r] < _keys[best]) best = r;
                        if (best == i) break;
                        Swap(best, i);
                        i = best;
                    }
                }
                return top;
            }

            private void Swap(int a, int b)
            {
                // Plain temporaries: Mono's mcs miscompiles tuple swaps of array elements, which loses entries.
                int item = _items[a]; _items[a] = _items[b]; _items[b] = item;
                float key = _keys[a]; _keys[a] = _keys[b]; _keys[b] = key;
            }
        }
    }
}
