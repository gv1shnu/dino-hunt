using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// The soldiers against a person's team: one goes round while another shoots, one waits on the way of a carrier,
    /// and whoever meets too many falls back on a mate. They act on what they see and what a mate told them.
    /// </summary>
    public sealed partial class Simulation
    {
        private const float Support = 45f;

        private double _carrierToldAt = double.NegativeInfinity; // when one of them last saw an egg carried off by the other side

        private Decision AsRival(Agent agent, Decision d)
        {
            if (StaysInCamp(agent, d)) return new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "getting ready" };
            if (Leader == null || !Config.rivals.enabled || agent.Team == _personsTeam) return d;
            if (Config.radioEnabled && _world.NearestVisibleEnemyCarrier(agent, out _) != null) _carrierToldAt = Clock.Time;
            if (agent.CarriedEgg != null || d.Type == ActionType.FleeRaptor || d.Type == ActionType.HuntRaptor)
            {
                agent.AmbushUntil = agent.FlankUntil = 0.0;
                return d;
            }

            if (FallsBack(agent, d, out Decision back)) return back;
            if (d.TargetEnemy != null)
            {
                agent.AmbushUntil = 0.0; // here it comes
                return GoesRound(agent, d.TargetEnemy, out Decision round) ? round : d;
            }
            return Waits(agent, d, out Decision wait) ? wait : d;
        }

        private bool StaysInCamp(Agent agent, Decision d)
        {
            if (Clock.Time >= Config.challenge.rivalsSetOutAfter || !_personsTeam.HasValue || agent.Team == _personsTeam) return false;
            if (d.TargetEnemy != null || d.Type == ActionType.FleeRaptor || d.Type == ActionType.HuntRaptor || agent.CarriedEgg != null) return false;
            agent.Path.Clear(); agent.PathIndex = 0;
            return true;
        }

        // ---- too many of them ----

        private bool FallsBack(Agent agent, Decision d, out Decision back)
        {
            back = d;
            if (Clock.Time >= agent.FallBackUntil)
            {
                if (d.TargetEnemy == null || agent.FallBackUntil > 0.0 && Clock.Time < agent.FallBackUntil + Config.rivals.fallBackSeconds) return false; // it does not run twice in a row
                if (_world.ForceRatio(agent, Support) > Config.rivals.fallBackAt) return false;
                agent.FallBackUntil = Clock.Time + Config.rivals.fallBackSeconds;
            }
            Agent mate = _world.NearestTeammate(agent, out float far);
            if (mate != null && far < 12f) { agent.FallBackUntil = Clock.Time; return false; } // together again
            back = new Decision { Type = ActionType.Retreat, Destination = mate != null ? mate.Position : _world.OwnBase(agent), Intent = mate != null ? "falling back on " + mate.Name : "falling back" };
            return true;
        }

        // ---- from the side ----

        private bool GoesRound(Agent agent, Agent target, out Decision round)
        {
            round = default;
            float far = Vector3.Distance(agent.Position, target.Position);
            if (Clock.Time >= agent.FlankUntil)
            {
                if (Clock.Time < agent.FlankUntil + Config.rivals.flankEvery && agent.FlankUntil > 0.0 || far < Config.rivals.flankFrom) return false;
                Agent front = null;
                foreach (Agent mate in _agents)
                {
                    if (mate == agent || !mate.IsAlive || mate.Team != agent.Team) continue;
                    if (Clock.Time < mate.FlankUntil) return false; // one at a time
                    if (ReferenceEquals(mate.AimedAt, target) && Clock.Time - mate.AimedLast < LosesAimAfter) front = mate;
                }
                if (front == null) return false;

                Vector3 line = Flatten(front.Position - target.Position), mine = Flatten(agent.Position - target.Position);
                if (Vector3.Dot(line, mine) < 0.35f) return false; // it is at the side already
                float side = line.x * mine.z - line.z * mine.x >= 0f ? 1f : -1f; // the side it is nearer to
                Vector3 across = new Vector3(-line.z, 0f, line.x) * side;
                Vector3 to = target.Position + (across + line * 0.15f).normalized * Mathf.Min(far * 0.8f, 34f);
                if (_pathfinder is IGroundCheck ground && !ground.IsClear(to, to + line * 0.1f)) return false;
                agent.FlankTo = to;
                agent.FlankUntil = Clock.Time + Config.rivals.flankSeconds;
            }
            if (Vector3.Distance(agent.Position, agent.FlankTo) < 3f) { agent.FlankUntil = Clock.Time; return false; } // there: fire
            round = new Decision { Type = ActionType.Regroup, Destination = agent.FlankTo, Intent = "going round the side" };
            return true;
        }

        // ---- on the way home ----

        private bool Waits(Agent agent, Decision d, out Decision wait)
        {
            wait = default;
            if (Clock.Time >= agent.AmbushUntil)
            {
                if (Clock.Time < Config.challenge.ambushesAfter || Clock.Time - _carrierToldAt > 1.0 || d.Type == ActionType.Retreat || d.Type == ActionType.Escort) return false;
                int away = 0;
                foreach (Agent mate in _agents)
                {
                    if (mate == agent || !mate.IsAlive || mate.Team != agent.Team) continue;
                    if (Clock.Time < mate.AmbushUntil) away++;
                }
                if (away >= Config.rivals.ambushers || !FindAmbush(agent, out agent.AmbushTo)) return false;
                agent.AmbushUntil = Clock.Time + Config.rivals.ambushSeconds;
            }
            if (Vector3.Distance(agent.Position, agent.AmbushTo) > 3f)
            {
                wait = new Decision { Type = ActionType.Regroup, Destination = agent.AmbushTo, Intent = "cutting off the egg" };
                return true;
            }
            agent.Path.Clear(); agent.PathIndex = 0;
            agent.Facing = Flatten(_points.Nest - agent.Position); // that is where it will come from
            wait = new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "waiting for the egg" };
            return true;
        }

        /// <summary>Beside the way from the nest to the other camp, behind something: near it, but not in view from farther up the way.</summary>
        private bool FindAmbush(Agent agent, out Vector3 spot)
        {
            Vector3 camp = agent.Team == Team.Blue ? _points.RedBase : _points.BlueBase;
            Vector3 way = Vector3.Lerp(camp, _points.Nest, Config.rivals.ambushAt), before = Vector3.Lerp(camp, _points.Nest, Mathf.Min(1f, Config.rivals.ambushAt + 0.3f));
            var ground = _pathfinder as IGroundCheck;
            spot = way;
            float best = float.PositiveInfinity;
            for (int ring = 1; ring <= 3; ring++)
                for (int i = 0; i < 10; i++)
                {
                    float around = i * Mathf.PI * 0.2f;
                    Vector3 at = way + new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around)) * (ring * 9f);
                    if (ground != null && !ground.IsClear(at, at + new Vector3(0.1f, 0f, 0f))) continue;
                    if (!_los.CanSee(_points.Eye(at), _points.Eye(way))) continue;
                    float score = ring * 9f + (_los.CanSee(_points.Eye(before), _points.Eye(at)) ? 50f : 0f) + Vector3.Distance(at, agent.Position) * 0.05f;
                    if (score < best) { best = score; spot = at; }
                }
            return best < float.PositiveInfinity;
        }
    }
}
