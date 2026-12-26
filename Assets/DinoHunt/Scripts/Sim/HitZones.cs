using UnityEngine;

namespace DinoHunt.Sim
{
    public enum HitZone { None, Head, Body, Legs }

    /// <summary>
    /// Where a shot a person aims can land on a body: a few capsules that follow the drawn models, in world
    /// units on the real-size map (2 to the metre). Change them together with the models.
    /// </summary>
    public static class HitZones
    {
        /// <summary>
        /// A raptor beside the player is drawn no nearer than this, or its head would be inside the camera.
        /// The zones use the same place, so the head one shoots at is the head one sees.
        /// </summary>
        public const float RaptorStandoff = 7f;

        public static Vector3 RaptorPlace(Vector3 raptor, Vector3 player)
        {
            Vector3 d = raptor - player; d.y = 0f;
            float far = d.magnitude;
            return far >= RaptorStandoff || far < 1e-3f ? raptor : raptor + d * (RaptorStandoff / far - 1f);
        }

        private const float PackmateLength = 5.5f, PackmateRoom = 3.4f; // half its length, and the room a raptor's eyes need beside it

        /// <summary>How far aside a packmate is drawn, so that whoever plays a raptor never looks out from inside it.</summary>
        public static Vector3 PackmateAside(Vector3 packmate, Vector3 facing, Vector3 player)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f) return Vector3.zero;
            facing.Normalize();
            Vector3 to = player - packmate; to.y = 0f;
            float along = Mathf.Clamp(Vector3.Dot(to, facing), -PackmateLength, PackmateLength);
            Vector3 gap = facing * along - to; // from the eyes to the nearest part of the body
            float far = gap.magnitude;
            if (far >= PackmateRoom) return Vector3.zero;
            Vector3 way = far > 0.05f ? gap / far : new Vector3(-facing.z, 0f, facing.x);
            return way * (PackmateRoom - far);
        }

        /// <summary>Zone the ray enters first within reach, and how far along it that is.</summary>
        public static HitZone Soldier(Vector3 from, Vector3 dir, Vector3 feet, Vector3 facing, ref float reach)
        {
            HitZone zone = HitZone.None;
            Try(from, dir, feet, facing, new Vector3(0f, 2.8f, 0.2f), new Vector3(0f, 3.05f, 0.22f), 0.52f, HitZone.Head, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(-0.2f, 1.45f, 0.05f), new Vector3(-0.2f, 2.05f, 0.1f), 0.5f, HitZone.Body, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(0.2f, 1.45f, 0.05f), new Vector3(0.2f, 2.05f, 0.1f), 0.5f, HitZone.Body, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(-0.3f, 0.2f, 0.05f), new Vector3(-0.3f, 1.05f, 0.05f), 0.32f, HitZone.Legs, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(0.3f, 0.2f, 0.05f), new Vector3(0.3f, 1.05f, 0.05f), 0.32f, HitZone.Legs, ref zone, ref reach);
            return zone;
        }

        public static HitZone Raptor(Vector3 from, Vector3 dir, Vector3 feet, Vector3 facing, ref float reach)
        {
            HitZone zone = HitZone.None;
            Try(from, dir, feet, facing, new Vector3(-0.2f, 4.7f, 3.4f), new Vector3(-0.2f, 4.9f, 4.7f), 0.75f, HitZone.Head, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(0f, 3.8f, -0.2f), new Vector3(0f, 4f, 2.6f), 0.95f, HitZone.Body, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(0f, 3.8f, -0.8f), new Vector3(0.2f, 4.2f, -4.6f), 0.38f, HitZone.Legs, ref zone, ref reach); // the tail
            Try(from, dir, feet, facing, new Vector3(-0.9f, 0.4f, 0.8f), new Vector3(-0.8f, 3.2f, 0.9f), 0.5f, HitZone.Legs, ref zone, ref reach);
            Try(from, dir, feet, facing, new Vector3(0.9f, 0.4f, 0.8f), new Vector3(0.8f, 3.2f, 0.9f), 0.5f, HitZone.Legs, ref zone, ref reach);
            return zone;
        }

        private static void Try(Vector3 from, Vector3 dir, Vector3 feet, Vector3 facing, Vector3 low, Vector3 high, float radius, HitZone zone, ref HitZone best, ref float reach)
        {
            var side = new Vector3(facing.z, 0f, -facing.x);
            Vector3 World(Vector3 p) => feet + side * p.x + Vector3.up * p.y + facing * p.z;
            if (!RayMeetsCapsule(from, dir, World(low), World(high), radius, out float at) || at > reach) return;
            best = zone;
            reach = at;
        }

        /// <summary>Closest approach of a ray to a line segment; a hit when that is within the radius.</summary>
        private static bool RayMeetsCapsule(Vector3 from, Vector3 dir, Vector3 a, Vector3 b, float radius, out float at)
        {
            Vector3 u = b - a, w = from - a;
            float uu = Vector3.Dot(u, u), ud = Vector3.Dot(u, dir), wd = Vector3.Dot(w, dir), wu = Vector3.Dot(w, u);
            float denom = uu - ud * ud;
            float s = denom > 1e-6f ? Mathf.Clamp01((wu - ud * wd) / denom) : 0f;
            float t = Mathf.Max(0f, Vector3.Dot(a + u * s - from, dir));
            s = Mathf.Clamp01(Vector3.Dot(from + dir * t - a, u) / uu);
            t = Mathf.Max(0f, Vector3.Dot(a + u * s - from, dir));
            float miss = (from + dir * t - (a + u * s)).sqrMagnitude;
            at = Mathf.Max(0f, t - Mathf.Sqrt(Mathf.Max(0f, radius * radius - miss)));
            return miss <= radius * radius;
        }
    }
}
