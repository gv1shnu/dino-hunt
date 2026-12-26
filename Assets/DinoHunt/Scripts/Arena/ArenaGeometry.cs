using System.Collections.Generic;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Arena
{
    public enum ArenaBoxKind { Cover, Structure, NestScatter, NestCover, Wall, Prop, Barrier }

    /// <summary>One solid block of the arena, axis-aligned unless it has a yaw. Pure data — no GameObject, no material.</summary>
    public struct ArenaBox
    {
        public Vector3 Center;
        public Vector3 Size;
        public ArenaBoxKind Kind;
        /// <summary>Index into the building palette, or -1 for the flat cover colour.</summary>
        public int ColorIndex;

        /// <summary>Turn about the vertical axis, in degrees. The random arena only makes straight boxes.</summary>
        public float Yaw;
        /// <summary>What a hand-made map's box stands for ("tank"), so the view can dress it. Never read by the simulation.</summary>
        public string Tag;

        /// <summary>Lowest underside a unit can still walk beneath.</summary>
        public const float Headroom = 3.8f;
        public bool IsOverhead => Center.y - Size.y * 0.5f >= Headroom;

        /// <summary>Corners of the axis-aligned bounds, which is the box itself when it is not turned.</summary>
        public Vector3 Min => Center - Extents;
        public Vector3 Max => Center + Extents;

        private Vector3 Extents
        {
            get
            {
                if (Yaw == 0f) return Size * 0.5f;
                float c = Mathf.Abs(Mathf.Cos(Yaw * Mathf.Deg2Rad)), s = Mathf.Abs(Mathf.Sin(Yaw * Mathf.Deg2Rad));
                return new Vector3(Size.x * c + Size.z * s, Size.y, Size.x * s + Size.z * c) * 0.5f;
            }
        }

        /// <summary>A world point as seen from the box: origin at its centre, axes along its sides.</summary>
        public Vector3 ToLocal(Vector3 p)
        {
            Vector3 d = p - Center;
            float c = Mathf.Cos(Yaw * Mathf.Deg2Rad), s = Mathf.Sin(Yaw * Mathf.Deg2Rad);
            return new Vector3(d.x * c - d.z * s, d.y, d.x * s + d.z * c);
        }

        /// <summary>Distance on the ground from a point to the footprint; 0 inside it.</summary>
        public float DistanceXZ(Vector3 p)
        {
            Vector3 d = Yaw == 0f ? p - Center : ToLocal(p);
            float dx = Mathf.Max(0f, Mathf.Abs(d.x) - Size.x * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(d.z) - Size.z * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>
    /// The arena as pure geometry, generated deterministically from an ArenaLayout + match seed.
    ///
    /// This exists so the rendered game and the headless batch runner build *the same world*.
    /// ArenaBuilder turns these boxes into GameObjects with colliders; the batch runner feeds the
    /// identical list to an analytic line-of-sight test and a grid pathfinder. Same seed in, same
    /// obstacles out, no Unity subsystems required.
    ///
    /// Only solid, sight-blocking blocks are produced. The ground, nest disc, and base pads are
    /// flat to the floor and never block a sightline at eye height, so they are the view's problem.
    /// </summary>
    public static class ArenaGeometry
    {
        public static Vector3 NestCenter => Vector3.zero;
        public static Vector3 BlueBaseCenter(ArenaLayout l) => new Vector3(-l.nestToBaseDistance, 0f, 0f);
        public static Vector3 RedBaseCenter(ArenaLayout l) => new Vector3(l.nestToBaseDistance, 0f, 0f);

        private static bool IsBase(ArenaLayout l) => l.map == ArenaMap.FallenBase;

        /// <summary>Wall clearance paths keep, and the batch grid that resolves it.</summary>
        public static float Clearance(ArenaLayout l) => IsBase(l) ? FallenBaseMap.Clearance : 4f;
        public static float GridCell(ArenaLayout l) => IsBase(l) ? FallenBaseMap.GridCell : 4f;

        public static float HalfX(ArenaLayout l) => IsBase(l) ? FallenBaseMap.HalfX : l.nestToBaseDistance + l.baseSize.x * 0.5f;
        public static float HalfZ(ArenaLayout l) => IsBase(l) ? FallenBaseMap.HalfZ : Mathf.Max(l.halfWidth, l.flankRouteOffset + 6f);
        /// <summary>Ground laid beyond the field's extent on every side. Walkable, so pathfinders must include it.</summary>
        public const float GroundMargin = 6f;
        public static float Extent(ArenaLayout l) => Mathf.Max(HalfX(l), HalfZ(l));

        /// <summary>The waypoints the simulation reasons about. Shared so play and batch agree exactly.</summary>
        public static ArenaPoints MakePoints(ArenaLayout l) => IsBase(l) ? FallenBaseMap.MakePoints() : new ArenaPoints
        {
            Nest = NestCenter,
            BlueBase = BlueBaseCenter(l),
            RedBase = RedBaseCenter(l),
            NestRadius = l.nestRadius,
            RaptorHides = RaptorHides(l),
            StalkPoints = StalkPoints(l),
            DeliveryRadius = Mathf.Max(l.baseSize.x, l.baseSize.y) * 0.5f + 2f
        };

        /// <summary>
        /// Resolve the layout actually used for a match. With procedural variation off this is the
        /// authored layout unchanged; with it on, the tunable dimensions are re-rolled from the match
        /// seed so every match is a different arena.
        ///
        /// What is NEVER varied: left/right mirroring, and the fact that there are three routes.
        /// Symmetry is non-negotiable for fair AI-vs-AI (GDD §9.1) — an asymmetric arena makes every
        /// result ambiguous, because you can no longer tell skill from map advantage.
        ///
        /// Why this matters beyond variety: agents tuned or evolved against a single fixed arena
        /// learn that arena, not the game. Varying it is what keeps a strategy general.
        /// </summary>
        public static ArenaLayout Resolve(ArenaLayout authored, ulong seed)
        {
            if (authored == null || IsBase(authored) || !authored.proceduralVariation) return authored;

            var rng = new DeterministicRandom(seed ^ 0x5CA1EUL); // separate stream from block scatter
            float v = Mathf.Clamp01(authored.variationAmount);

            var g = new ArenaLayout
            {
                // Shape of the field.
                nestToBaseDistance = Mathf.Max(80f, Vary(authored.nestToBaseDistance, v, ref rng)),
                halfWidth = Mathf.Max(40f, Vary(authored.halfWidth, v, ref rng)),
                flankRouteOffset = Mathf.Max(25f, Vary(authored.flankRouteOffset, v, ref rng)),
                nestRadius = Mathf.Max(6f, Vary(authored.nestRadius, v, ref rng)),
                baseSize = authored.baseSize,

                // Density of things to hide behind. This is the dial that most changes how a match
                // plays: sparse arenas favour long sightlines and interception, dense ones favour
                // flanking and repositioning.
                flankCoverCount = Mathf.Max(1, Mathf.RoundToInt(Vary(authored.flankCoverCount, v, ref rng))),
                midCoverCount = Mathf.Max(0, Mathf.RoundToInt(Vary(authored.midCoverCount, v, ref rng))),
                coverSizeRange = authored.coverSizeRange,
                blockHeight = authored.blockHeight,
                structureCountPerHalf = Mathf.Max(0, Mathf.RoundToInt(Vary(authored.structureCountPerHalf, v, ref rng))),
                structureSizeRange = authored.structureSizeRange,
                structureHeightRange = authored.structureHeightRange,
                nestScatterCount = Mathf.Max(0, Mathf.RoundToInt(Vary(authored.nestScatterCount, v, ref rng))),
                nestScatterBand = authored.nestScatterBand,
                nestCoverDistance = authored.nestCoverDistance,
                nestCoverSpan = authored.nestCoverSpan,
                nestCoverThickness = authored.nestCoverThickness,
                nestCoverHeight = authored.nestCoverHeight,

                // Cleared so Resolve is idempotent: resolving an already-resolved layout returns it
                // unchanged rather than rolling the dice a second time. Callers can resolve freely.
                proceduralVariation = false,
                variationAmount = authored.variationAmount
            };

            // Keep the flanks inside the field however the dice fell.
            g.flankRouteOffset = Mathf.Min(g.flankRouteOffset, g.halfWidth * 0.9f);
            return g;
        }

        /// <summary>Scale a value by ±amount. Separate method rather than a local function so the sim compiles under mcs for headless runs.</summary>
        private static float Vary(float value, float amount, ref DeterministicRandom rng) => value * (1f + rng.NextFloat(-amount, amount));

        /// <summary>
        /// Generate every solid block for a given layout + seed. The RNG call order here is the
        /// contract — changing it changes every existing seed's arena, so append rather than reorder.
        /// </summary>
        public static List<ArenaBox> Build(ArenaLayout layout, ulong seed, int buildingPaletteSize)
        {
            if (IsBase(layout)) return FallenBaseMap.Build();

            ArenaLayout l = Resolve(layout, seed);
            var boxes = new List<ArenaBox>(256);
            var rng = new DeterministicRandom(seed ^ 0xA11EA5UL); // distinct stream for arena layout

            // Three routes per side: mid (short, exposed) and two flanks (long, covered).
            AddRouteCover(boxes, l, 0f, l.midCoverCount, ref rng);
            AddRouteCover(boxes, l, l.flankRouteOffset, l.flankCoverCount, ref rng);
            AddRouteCover(boxes, l, -l.flankRouteOffset, l.flankCoverCount, ref rng);

            AddScatter(boxes, l, ArenaBoxKind.Structure, l.structureCountPerHalf,
                       l.nestRadius + 12f, l.nestToBaseDistance - l.baseSize.x - 6f, HalfZ(l) - 4f,
                       buildingPaletteSize, ref rng);

            // A band of ruins hugging the nest, just outside its clear disc.
            AddScatter(boxes, l, ArenaBoxKind.NestScatter, l.nestScatterCount,
                       l.nestRadius + l.nestScatterBand.x, l.nestRadius + l.nestScatterBand.y,
                       l.nestRadius + l.nestScatterBand.y,
                       buildingPaletteSize, ref rng);

            // Placement is by block centre, so a wide block could reach into the nest (where raptors
            // spawn and idle) or a base (where agents spawn) and bury units inside it. Drop those.
            // Filtering after generation leaves the RNG call order, and so every seed, untouched.
            boxes.RemoveAll(b => IntrudesClearZone(b, l));

            // Added after the filter and without a single random draw, so older seeds keep their arena.
            AddNestCover(boxes, l);

            return boxes;
        }

        /// <summary>Clearance kept around the nest centre: raptor spawn ring (nestRadius) plus a
        /// raptor's half body length, so idle raptors never sit inside a block.</summary>
        private const float NestClearMargin = 12f;
        /// <summary>Clearance kept around each base footprint, where agents spawn.</summary>
        private const float BaseClearMargin = 10f;

        private static bool IntrudesClearZone(ArenaBox b, ArenaLayout l)
        {
            float hx = b.Size.x * 0.5f, hz = b.Size.z * 0.5f;

            // Nest disc vs block footprint: closest footprint point to the nest centre.
            float cx = Mathf.Clamp(NestCenter.x, b.Center.x - hx, b.Center.x + hx);
            float cz = Mathf.Clamp(NestCenter.z, b.Center.z - hz, b.Center.z + hz);
            float nestClear = Mathf.Max(l.nestRadius + NestClearMargin, NestCoverReach(l));
            if (cx * cx + cz * cz < nestClear * nestClear) return true;

            // Base rectangles (mirrored on ±X) inflated by the margin.
            float bhx = l.baseSize.x * 0.5f + BaseClearMargin;
            float bhz = l.baseSize.y * 0.5f + BaseClearMargin;
            return Mathf.Abs(Mathf.Abs(b.Center.x) - l.nestToBaseDistance) < hx + bhx
                && Mathf.Abs(b.Center.z) < hz + bhz;
        }

        // ---- nest cover ----
        //
        // Without cover at the nest, soldiers shot every raptor on the way in: over 200 matches raptors
        // caused 1% of deaths. The ring is authored, not scattered, because raptors spawn behind it —
        // a random block could bury one, which is why the nest was cleared in the first place.

        /// <summary>Gap between a wall's face and the centre line of the raptor lying along it.</summary>
        private const float HideClearance = 4.5f;
        /// <summary>Open ground kept between the ring and the first ruin outside it.</summary>
        private const float NestCoverMargin = 10f;

        // One per quarter of the ring. Diagonal pairs first, so neither team's side comes first.
        private static readonly Vector2[] Quarters =
        {
            new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, -1f)
        };

        private static bool HasNestCover(ArenaLayout l) => l.nestCoverDistance > 0f;
        private static float WallMiddle(ArenaLayout l) => (l.nestCoverSpan.x + l.nestCoverSpan.y) * 0.5f;

        /// <summary>Radius around the nest that random blocks must stay out of to leave the ring walkable.</summary>
        private static float NestCoverReach(ArenaLayout l) => HasNestCover(l)
            ? new Vector2(l.nestCoverDistance + l.nestCoverThickness * 0.5f, l.nestCoverSpan.y).magnitude + NestCoverMargin
            : 0f;

        /// <summary>Two walls per quarter: one across the way to a base, one across the way to a flank.</summary>
        private static void AddNestCover(List<ArenaBox> boxes, ArenaLayout l)
        {
            if (!HasNestCover(l)) return;

            float length = l.nestCoverSpan.y - l.nestCoverSpan.x, y = l.nestCoverHeight * 0.5f;
            foreach (Vector2 q in Quarters)
            {
                boxes.Add(new ArenaBox
                {
                    Center = new Vector3(q.x * l.nestCoverDistance, y, q.y * WallMiddle(l)),
                    Size = new Vector3(l.nestCoverThickness, l.nestCoverHeight, length),
                    Kind = ArenaBoxKind.NestCover, ColorIndex = -1
                });
                boxes.Add(new ArenaBox
                {
                    Center = new Vector3(q.x * WallMiddle(l), y, q.y * l.nestCoverDistance),
                    Size = new Vector3(length, l.nestCoverHeight, l.nestCoverThickness),
                    Kind = ArenaBoxKind.NestCover, ColorIndex = -1
                });
            }
        }

        /// <summary>
        /// One lair on the nest side of every wall: out of sight from outside, behind anyone who has
        /// walked in. The raptor lies along the wall, facing the lane, so its body never crosses it.
        /// </summary>
        private static RaptorHide[] RaptorHides(ArenaLayout l)
        {
            if (!HasNestCover(l)) return new RaptorHide[0];

            float inner = l.nestCoverDistance - l.nestCoverThickness * 0.5f - HideClearance;
            var hides = new List<RaptorHide>(Quarters.Length * 2);
            foreach (Vector2 q in Quarters)
            {
                hides.Add(new RaptorHide(new Vector3(q.x * inner, 0f, q.y * WallMiddle(l)), new Vector3(0f, 0f, -q.y)));
                hides.Add(new RaptorHide(new Vector3(q.x * WallMiddle(l), 0f, q.y * inner), new Vector3(-q.x, 0f, 0f)));
            }
            return hides.ToArray();
        }

        /// <summary>Where a hunting raptor can pause: along both sides of every wall.</summary>
        private static RaptorHide[] StalkPoints(ArenaLayout l)
        {
            if (!HasNestCover(l)) return new RaptorHide[0];

            float outer = l.nestCoverDistance + l.nestCoverThickness * 0.5f + HideClearance;
            var spots = new List<RaptorHide>(RaptorHides(l));
            foreach (Vector2 q in Quarters)
            {
                spots.Add(new RaptorHide(new Vector3(q.x * outer, 0f, q.y * WallMiddle(l)), new Vector3(0f, 0f, -q.y)));
                spots.Add(new RaptorHide(new Vector3(q.x * WallMiddle(l), 0f, q.y * outer), new Vector3(-q.x, 0f, 0f)));
            }
            return spots.ToArray();
        }

        // Cover is spaced evenly along a route and MIRRORED across the centre line. Map symmetry is
        // non-negotiable for fair AI-vs-AI (GDD §9.1) — a piece must never land on only one side.
        private static void AddRouteCover(List<ArenaBox> boxes, ArenaLayout l, float zOffset, int count, ref DeterministicRandom rng)
        {
            if (count <= 0) return;

            float innerX = l.nestRadius + 4f;
            float outerX = l.nestToBaseDistance - l.baseSize.x;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (float)(count - 1);
                float x = Mathf.Lerp(innerX, outerX, t);
                float z = zOffset + rng.NextFloat(-3f, 3f);
                float size = rng.NextFloat(l.coverSizeRange.x, l.coverSizeRange.y);

                var scale = new Vector3(size, l.blockHeight, size);
                float y = l.blockHeight * 0.5f;
                boxes.Add(new ArenaBox { Center = new Vector3(x, y, z), Size = scale, Kind = ArenaBoxKind.Cover, ColorIndex = -1 });
                boxes.Add(new ArenaBox { Center = new Vector3(-x, y, z), Size = scale, Kind = ArenaBoxKind.Cover, ColorIndex = -1 });
            }
        }

        private static void AddScatter(List<ArenaBox> boxes, ArenaLayout l, ArenaBoxKind kind, int count,
                                       float innerX, float outerX, float zLimit, int paletteSize, ref DeterministicRandom rng)
        {
            if (count <= 0) return;

            for (int i = 0; i < count; i++)
            {
                float x = rng.NextFloat(innerX, outerX);
                float z = rng.NextFloat(-zLimit, zLimit);
                float w = rng.NextFloat(l.structureSizeRange.x, l.structureSizeRange.y);
                float d = rng.NextFloat(l.structureSizeRange.x, l.structureSizeRange.y);
                float h = rng.NextFloat(l.structureHeightRange.x, l.structureHeightRange.y);
                int color = rng.NextInt(0, Mathf.Max(1, paletteSize));

                var scale = new Vector3(w, h, d);
                float y = h * 0.5f;
                boxes.Add(new ArenaBox { Center = new Vector3(x, y, z), Size = scale, Kind = kind, ColorIndex = color });
                boxes.Add(new ArenaBox { Center = new Vector3(-x, y, z), Size = scale, Kind = kind, ColorIndex = color });
            }
        }
    }
}
