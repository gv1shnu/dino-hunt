using System.Collections.Generic;
using DinoHunt.Arena;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// A few raptors to look at while walking the fallen base: one standing by the nest, one stalking
    /// through the grass and one running. Only models moved along a loop; there is no match and they take
    /// no notice of the walker.
    /// </summary>
    public sealed class WalkRaptors : MonoBehaviour
    {
        // Plan metres. The pathfinder joins the points up round whatever stands between them.
        private static readonly Vector2 ByNest = new Vector2(83f, 46.5f);
        private static readonly Vector2[] InGrass = { new Vector2(27f, 50.5f), new Vector2(38f, 52f), new Vector2(50f, 51f), new Vector2(38f, 49f) };
        private static readonly Vector2[] OnRunway = { new Vector2(30f, 46f), new Vector2(66f, 46f), new Vector2(70f, 41f), new Vector2(62f, 38.5f), new Vector2(32f, 38.5f) };

        private sealed class Runner
        {
            public Transform Body;
            public List<Vector3> Loop;
            public int Next;
            public float Speed;
        }

        private readonly List<Runner> _runners = new List<Runner>();
        private System.Func<Vector3, Vector3> _onGround;

        public static void Show(UnitModelSlot slot, float size, float stalkSpeed, float runSpeed, IPathfinder paths,
                                System.Func<Vector3, Vector3> onGround)
        {
            if (!slot.HasModel) return;
            var show = new GameObject("Raptors to look at").AddComponent<WalkRaptors>();
            show._onGround = onGround;
            Transform idle = show.Spawn(slot, size, FallenBaseMap.ToWorld(ByNest.x, ByNest.y));
            idle.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, -0.25f));
            show.Send(slot, size, InGrass, stalkSpeed, paths);
            show.Send(slot, size, OnRunway, runSpeed, paths);
        }

        private Transform Spawn(UnitModelSlot slot, float size, Vector3 at)
        {
            var body = new GameObject("Raptor").transform;
            body.SetParent(transform, false);
            body.position = _onGround(at);
            body.localScale = Vector3.one * size;
            UnitModel.Spawn(slot, body, null, size);
            return body;
        }

        private void Send(UnitModelSlot slot, float size, Vector2[] points, float speed, IPathfinder paths)
        {
            var loop = new List<Vector3>();
            var corners = new List<Vector3>();
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length];
                corners.Clear();
                if (paths.TryFindPath(FallenBaseMap.ToWorld(a.x, a.y), FallenBaseMap.ToWorld(b.x, b.y), corners)) loop.AddRange(corners);
            }
            if (loop.Count < 2) return;
            Transform body = Spawn(slot, size, loop[0]);
            body.rotation = Quaternion.LookRotation(FallenBaseMap.ToWorld(points[1].x, points[1].y) - FallenBaseMap.ToWorld(points[0].x, points[0].y));
            _runners.Add(new Runner { Body = body, Loop = loop, Next = 1, Speed = speed });
        }

        private void Update()
        {
            foreach (Runner r in _runners)
            {
                // Steer like an animal with weight: always forwards, turning towards a point a little way on.
                Vector3 at = r.Body.position, to = r.Loop[r.Next] - at;
                to.y = 0f;
                if (to.magnitude < r.Speed * 0.35f)
                {
                    r.Next = (r.Next + 1) % r.Loop.Count;
                    continue;
                }
                Vector3 heading = Vector3.RotateTowards(r.Body.forward, to.normalized, 3.2f * Time.deltaTime, 0f);
                heading.y = 0f;
                r.Body.rotation = Quaternion.LookRotation(heading);
                r.Body.position = _onGround(new Vector3(at.x, 0f, at.z) + heading.normalized * (r.Speed * Time.deltaTime));
            }
        }
    }
}
