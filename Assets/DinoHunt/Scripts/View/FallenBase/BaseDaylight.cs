using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// How much daylight reaches a spot of the fallen base, 0..1, worked out from its roofs, doors and
    /// roof holes. It stands in for baked lighting: rooms are dark and brighten towards the way out.
    /// </summary>
    public static class BaseDaylight
    {
        public const float HangarWall = 7f, HangarRise = 4f, BarracksWall = 3f, BarracksRise = 1.7f, TowerWall = 4f;

        private struct Room
        {
            public Rect Area;
            public float Roof;
            public Vector4[] Openings; // x, height, y, and how far its light carries
        }

        // Blue side; the tower is its own mirror image.
        private static readonly Room[] Rooms =
        {
            new Room { Area = FallenBaseMap.Barracks1, Roof = BarracksWall + 0.8f, Openings = new[] { Open(24f, 14f, 2.2f), Open(39f, 14f, 2.2f), Open(31.5f, 19f, 2.2f), Open(36f, 11.5f, 2f, 3.5f) } },
            new Room { Area = FallenBaseMap.Barracks2, Roof = BarracksWall + 0.8f, Openings = new[] { Open(24f, 27f, 2.2f), Open(39f, 27f, 2.2f), Open(36f, 22f, 2.2f), Open(34f, 32f, 2.2f), Open(28f, 25f, 2f, 3.5f) } },
            new Room { Area = FallenBaseMap.Hangar, Roof = HangarWall + 2f, Openings = new[] { Open(45f, 20f, 5f), Open(67f, 19f, 4f), Open(50.5f, 32f, 5f), Open(66f, 31f, 6f), Open(HangarHole.x, HangarHole.y, 5f, 8f) } },
            new Room { Area = FallenBaseMap.Tower, Roof = TowerWall, Openings = new[] { Open(83f, 15f, 2.4f), Open(97f, 15f, 2.4f), Open(90f, 21f, 2.6f) } },
        };

        /// <summary>The big hole in the hangar roof.</summary>
        public static readonly Vector2 HangarHole = new Vector2(59.5f, 17.5f);

        private static Vector4 Open(float x, float y, float reach, float height = 1.2f) => new Vector4(x, height, y, reach);

        /// <summary>The roofed areas in world units, for the rain to stay out of.</summary>
        public static List<Rect> Roofs()
        {
            var roofs = new List<Rect>();
            foreach (Room r in Rooms)
            {
                roofs.Add(r.Area);
                if (r.Area.center.x < FallenBaseMap.Middle - 1f)
                    roofs.Add(new Rect(FallenBaseMap.Width - r.Area.xMax, r.Area.yMin, r.Area.width, r.Area.height));
            }
            return roofs;
        }

        public static float At(Vector3 p)
        {
            float x = p.x > FallenBaseMap.Middle ? FallenBaseMap.Width - p.x : p.x;
            foreach (Room r in Rooms)
            {
                if (p.y > r.Roof || !r.Area.Contains(new Vector2(x, p.z))) continue;
                float light = 0.17f;
                foreach (Vector4 o in r.Openings)
                {
                    float d = Vector3.Distance(new Vector3(x, p.y, p.z), o) / o.w;
                    light += 0.62f * Mathf.Exp(-d * d * 0.55f) + 0.06f / (1f + d);
                }
                return Mathf.Clamp01(light);
            }

            Rect ship = FallenBaseMap.Ship;
            if (p.y < 4.3f && x > ship.xMin && p.z > ship.yMin + 0.3f && p.z < ship.yMax - 0.3f)
                return Mathf.Lerp(0.9f, 0.62f, Mathf.Clamp01((x - ship.xMin) / 6f));

            float below = Mathf.Clamp01(-p.y / FallenBaseMap.TrenchDepth);
            return p.z < 62f ? 1f - 0.5f * below : 1f;
        }
    }
}
