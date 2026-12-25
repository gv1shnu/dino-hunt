using System.Collections.Generic;
using DinoHunt.Arena;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Batch
{
    /// <summary>
    /// Line of sight computed directly against the arena's boxes, with no Unity physics.
    /// The headless counterpart to RaycastLineOfSight.
    ///
    /// This is not an approximation: every sight-blocking object in the arena is an
    /// axis-aligned box (ArenaGeometry), and Unity's raycast against those same box colliders
    /// answers the same question. A segment/AABB slab test gives the identical result while
    /// running anywhere — no colliders, no scene, no editor.
    /// </summary>
    public sealed class AnalyticLineOfSight : ILineOfSight, IShotWalls
    {
        private readonly Vector3[] _min;
        private readonly Vector3[] _max;
        private readonly int _count;
        private readonly ArenaBox[] _boxes;

        public AnalyticLineOfSight(IReadOnlyList<ArenaBox> boxes)
        {
            _count = boxes.Count;
            _min = new Vector3[_count];
            _max = new Vector3[_count];
            _boxes = new ArenaBox[_count];
            for (int i = 0; i < _count; i++)
            {
                _min[i] = boxes[i].Min;
                _max[i] = boxes[i].Max;
                _boxes[i] = boxes[i];
            }
        }

        public bool CanSee(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;

            // Segment bounding box, for a cheap reject before the per-axis slab test.
            float sMinX = from.x < to.x ? from.x : to.x, sMaxX = from.x < to.x ? to.x : from.x;
            float sMinY = from.y < to.y ? from.y : to.y, sMaxY = from.y < to.y ? to.y : from.y;
            float sMinZ = from.z < to.z ? from.z : to.z, sMaxZ = from.z < to.z ? to.z : from.z;

            for (int i = 0; i < _count; i++)
            {
                Vector3 mn = _min[i], mx = _max[i];
                if (mx.x < sMinX || mn.x > sMaxX) continue;
                if (mx.y < sMinY || mn.y > sMaxY) continue;
                if (mx.z < sMinZ || mn.z > sMaxZ) continue;

                if (_boxes[i].Yaw != 0f)
                {
                    // Same test in the box's own frame. The bounds above only served as a quick reject.
                    ArenaBox b = _boxes[i];
                    if (SegmentHitsBox(b.ToLocal(from), b.ToLocal(to) - b.ToLocal(from), b.Size * -0.5f, b.Size * 0.5f)) return false;
                    continue;
                }
                if (SegmentHitsBox(from, d, mn, mx)) return false;
            }
            return true;
        }

        public float FreeDistance(Vector3 from, Vector3 direction, float range)
        {
            Vector3 d = direction * range;
            float nearest = 1f;
            for (int i = 0; i < _count; i++)
            {
                ArenaBox b = _boxes[i];
                bool turned = b.Yaw != 0f;
                Vector3 a = turned ? b.ToLocal(from) : from;
                Vector3 along = turned ? b.ToLocal(from + d) - a : d;
                if (SegmentHitsBox(a, along, turned ? b.Size * -0.5f : _min[i], turned ? b.Size * 0.5f : _max[i], out float at) && at < nearest) nearest = at;
            }
            return nearest * range;
        }

        private static bool SegmentHitsBox(Vector3 from, Vector3 d, Vector3 mn, Vector3 mx) => SegmentHitsBox(from, d, mn, mx, out _);

        /// <summary>Slab test over the segment from + t*d, t in [0,1]. at = where it enters.</summary>
        private static bool SegmentHitsBox(Vector3 from, Vector3 d, Vector3 mn, Vector3 mx, out float at)
        {
            float tMin = 0f, tMax = 1f;
            at = 0f;

            if (!Slab(from.x, d.x, mn.x, mx.x, ref tMin, ref tMax)) return false;
            if (!Slab(from.y, d.y, mn.y, mx.y, ref tMin, ref tMax)) return false;
            if (!Slab(from.z, d.z, mn.z, mx.z, ref tMin, ref tMax)) return false;

            at = tMin;
            return true;
        }

        private static bool Slab(float origin, float dir, float mn, float mx, ref float tMin, ref float tMax)
        {
            const float Epsilon = 1e-8f;

            if (dir > -Epsilon && dir < Epsilon)
                return origin >= mn && origin <= mx; // parallel: only intersects if already inside the slab

            float inv = 1f / dir;
            float t1 = (mn - origin) * inv;
            float t2 = (mx - origin) * inv;
            if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }

            if (t1 > tMin) tMin = t1;
            if (t2 < tMax) tMax = t2;
            return tMin <= tMax;
        }
    }
}
