using System;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>What the person last asked of the team over the radio.</summary>
    public enum SquadOrder { None, Follow, Hold, GetEgg }

    /// <summary>
    /// The AI teammates of a person: one keeps close, two cover whoever plays when they carry an egg, all warn of
    /// what they themselves see, and they do as they are asked. The brain still decides whether to fight, run or
    /// bring an egg home; this only changes where a soldier goes when it has nothing more urgent to do.
    /// </summary>
    public sealed partial class Simulation
    {
        private static readonly Vector2[] Formation =
        {
            new Vector2(-7f, 9f), new Vector2(8f, 8f), new Vector2(-5f, -6f), new Vector2(6f, -5f), // two where the person sees them
            new Vector2(0f, -10f), new Vector2(-12f, 0f), new Vector2(12f, 0f), new Vector2(-6f, -14f), new Vector2(6f, -14f)
        };

        // Somebody goes ahead of an egg and somebody looks after its back.
        private static readonly Vector2[] Cover =
        {
            new Vector2(-3f, 9f), new Vector2(3f, -7f), new Vector2(7f, 5f), new Vector2(-7f, -5f),
            new Vector2(0f, 15f), new Vector2(-11f, 2f), new Vector2(11f, 0f), new Vector2(-4f, -13f), new Vector2(5f, -13f)
        };

        /// <summary>What the team is doing for the person. Forgotten when they fall.</summary>
        public SquadOrder Order { get; private set; }

        private Vector3 _holdAt, _squadHeading;
        private bool[] _fetches;

        /// <summary>The person, while they are a living soldier with a team that plays along. Otherwise null.</summary>
        private Agent Leader
        {
            get
            {
                if (_person == null || _person.PlaysRaptor || !Config.squad.enabled) return null;
                Agent a = _agents[_person.AgentId];
                return a.IsAlive ? a : null;
            }
        }

        // ---- orders ----

        private void HearOrders(Agent leader, PlayerCommand command, PlayerCommand before)
        {
            if (!Config.squad.enabled || !Config.radioEnabled) return;
            bool Pressed(PlayerKeys key) => command.Has(key) && !before.Has(key);
            SquadOrder wish = Pressed(PlayerKeys.Follow) ? SquadOrder.Follow : Pressed(PlayerKeys.HoldHere) ? SquadOrder.Hold : Pressed(PlayerKeys.GetEgg) ? SquadOrder.GetEgg : SquadOrder.None;
            if (wish == SquadOrder.None) return;

            Agent nearest = null; // answers for all
            float best = float.PositiveInfinity;
            foreach (Agent a in _agents)
            {
                float far = (a.Position - leader.Position).sqrMagnitude;
                if (a == leader || !a.IsAlive || a.Team != leader.Team || far >= best) continue;
                best = far; nearest = a;
            }
            if (nearest == null) return;

            Order = wish == Order ? SquadOrder.None : wish; // the same again: as you were
            if (Order == SquadOrder.Hold) _holdAt = leader.Position;
            if (Order == SquadOrder.GetEgg)
            {
                PickFetchers(leader);
                if (!AnyoneFetches()) { Order = SquadOrder.None; Say(nearest, "cannot_get_egg", nearest.Position); return; }
            }
            Say(leader, "order_" + Name(Order), leader.Position);
            Say(nearest, "will_" + Name(Order), nearest.Position);
        }

        private static string Name(SquadOrder order) =>
            order == SquadOrder.Follow ? "follow" : order == SquadOrder.Hold ? "hold" : order == SquadOrder.GetEgg ? "get_egg" : "go_on";

        /// <summary>The ones nearest to where an egg is known to be: in the nest, or where somebody saw one lie.</summary>
        private void PickFetchers(Agent leader)
        {
            _fetches = new bool[_agents.Count];
            for (int n = 0; n < Config.squad.fetchers; n++)
            {
                Agent best = null;
                float bestFar = float.PositiveInfinity;
                foreach (Agent a in _agents)
                {
                    if (a == leader || !a.IsAlive || a.Team != leader.Team || a.CarriedEgg != null || _fetches[a.Id] || !KnowsOfAnEgg(a, out Vector3 egg)) continue;
                    float far = (a.Position - egg).sqrMagnitude;
                    if (far < bestFar) { bestFar = far; best = a; }
                }
                if (best != null) { _fetches[best.Id] = true; best.GoneIn = true; } // it was sent: no waiting for the rest
            }
        }

        private bool KnowsOfAnEgg(Agent a, out Vector3 at)
        {
            bool told = _world.HasFreshEggReport(a);
            at = told ? a.HeardEggPos : _points.Nest;
            return told || _world.AnyEggInNest();
        }

        private bool AnyoneFetches()
        {
            if (_fetches == null) return false;
            for (int i = 0; i < _fetches.Length; i++) if (_fetches[i]) return true;
            return false;
        }

        /// <summary>Once a tick, before anyone moves.</summary>
        private void StepSquad()
        {
            foreach (Agent a in _agents) a.WasWithPerson = a.WithPerson;
            Agent leader = Leader;
            if (leader == null) { Order = SquadOrder.None; return; }

            // Where the person is going, not where they look: a turn of the head must not send the team running.
            Vector3 way = leader.CarriedEgg != null ? _world.OwnBase(leader) - leader.Position : leader.Position - _leaderWas;
            way.y = 0f;
            if (_squadHeading == Vector3.zero) _squadHeading = leader.Facing;
            if (way.sqrMagnitude > 1e-5f) _squadHeading = Flatten(Vector3.Lerp(_squadHeading, way.normalized, 0.04f));
            _leaderWas = leader.Position;

            if (Order == SquadOrder.GetEgg)
            {
                foreach (Agent a in _agents)
                    if (_fetches[a.Id] && (!a.IsAlive || a.CarriedEgg != null || !KnowsOfAnEgg(a, out _))) _fetches[a.Id] = false;
                if (!AnyoneFetches()) Order = SquadOrder.None;
            }
            if (Config.radioEnabled && Clock.Tick % KnowledgeTicks == 0) Warn(leader);
        }

        private Vector3 _leaderWas;

        // ---- what a teammate does ----

        private Decision AsTeammate(Agent agent, Decision d)
        {
            agent.WithPerson = false;
            Agent leader = Leader;
            if (leader == null || agent == leader || agent.Team != leader.Team || agent.CarriedEgg != null) return d;

            bool fetches = Order == SquadOrder.GetEgg && _fetches[agent.Id];
            if (fetches)
            {
                if (Running(d) || CanShootNow(agent, d)) return d;
                bool told = _world.HasFreshEggReport(agent);
                return new Decision { Type = told ? ActionType.Investigate : ActionType.GrabEgg, Destination = told ? agent.HeardEggPos : _points.Nest, Intent = "getting an egg, as asked" };
            }

            int place = PlaceBeside(leader, agent);
            bool covers = leader.CarriedEgg != null && place < Config.squad.guards;
            bool asked = Order == SquadOrder.Follow || Order == SquadOrder.Hold;
            bool eggInFront = d.Type == ActionType.GrabEgg && Vector3.Distance(agent.Position, _points.Nest) < Config.squad.ownEggWithin;
            if (covers && !asked && eggInFront) return d; // its own egg first, then after them
            if (!asked && !covers)
            {
                // Nobody asked: the nearest keeps close, and still takes the egg that is in front of them.
                if (place >= Config.squad.buddies || Order != SquadOrder.None || Running(d) || d.TargetEnemy != null || d.TargetRaptor != null) return d;
                float far = Vector3.Distance(agent.Position, leader.Position);
                if (eggInFront && far < Config.squad.stayWithin * 2f) return d;
                if (far < Config.squad.stayWithin && agent.Doing != ActionType.Escort && d.Type != ActionType.Escort) return d;
            }
            else if (Running(d) || CanShootNow(agent, d)) return d; // they shoot from where they are and do not run after anyone

            agent.WithPerson = true;
            int slot = Slot(leader, agent, asked && !covers ? int.MaxValue : covers ? Config.squad.guards : Config.squad.buddies);
            Vector3 to;
            if (Order == SquadOrder.Hold && !covers)
            {
                float around = slot * 2.4f; // the golden angle, near enough: spread out whatever their number
                to = Clear(_holdAt, new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around)) * Config.squad.holdSpread);
            }
            else
            {
                Vector2 spot = (covers ? Cover : Formation)[slot % Formation.Length];
                to = Clear(leader.Position, _squadHeading * spot.y + new Vector3(_squadHeading.z, 0f, -_squadHeading.x) * spot.x);
            }

            string intent = covers ? "covering the egg" : Order == SquadOrder.Hold ? "holding, as asked" : "with the player";
            float off = Vector3.Distance(agent.Position, to);
            if (off > (agent.Doing == ActionType.Hold ? Config.squad.looseRadius : Config.squad.placeRadius))
                return new Decision { Type = ActionType.Escort, Destination = to, Intent = intent };

            // There: everyone looks another way, so that somebody sees what comes.
            Vector3 centre = Order == SquadOrder.Hold && !covers ? _holdAt : leader.Position;
            agent.Path.Clear(); agent.PathIndex = 0;
            agent.Facing = Flatten(agent.Position - centre);
            return new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = intent };
        }

        private static bool Running(Decision d) => d.Type == ActionType.FleeRaptor || d.Type == ActionType.Retreat;

        private bool CanShootNow(Agent agent, Decision d)
        {
            Vector3 at;
            if (d.TargetEnemy != null) at = d.TargetEnemy.Position;
            else if (d.TargetRaptor != null) at = d.TargetRaptor.Position;
            else return false;
            float range = agent.Weapon.Active.range;
            return (at - agent.Position).sqrMagnitude <= range * range && _los.CanSee(_points.Eye(agent.Position), _points.Eye(at));
        }

        /// <summary>How many teammates are nearer to the person: 0 is the closest. Whoever is already with them stays so.</summary>
        private int PlaceBeside(Agent leader, Agent agent)
        {
            float Far(Agent a) => Vector3.Distance(a.Position, leader.Position) - (a.WasWithPerson ? 12f : 0f);
            float mine = Far(agent);
            int n = 0;
            foreach (Agent a in _agents)
            {
                if (a == agent || a == leader || !a.IsAlive || a.Team != leader.Team || a.CarriedEgg != null) continue;
                float far = Far(a);
                if (far < mine || far == mine && a.Id < agent.Id) n++;
            }
            return n;
        }

        /// <summary>Its place among the first so many, by number: that does not change when two of them pass each other.</summary>
        private int Slot(Agent leader, Agent agent, int among)
        {
            int n = 0;
            foreach (Agent a in _agents)
                if (a.Id < agent.Id && a != leader && a.IsAlive && a.Team == leader.Team && a.CarriedEgg == null
                    && (among == int.MaxValue || PlaceBeside(leader, a) < among)) n++;
            return n;
        }

        /// <summary>As far that way as one can walk without a wall in between.</summary>
        private Vector3 Clear(Vector3 from, Vector3 step)
        {
            if (!(_pathfinder is IGroundCheck ground)) return from + step;
            for (float part = 1f; part > 0.2f; part -= 0.25f)
                if (ground.IsClear(from, from + step * part)) return from + step * part;
            return from;
        }

        // ---- warnings ----

        /// <summary>Somebody sees what the person does not: a raptor or a rival close by, outside their view.</summary>
        private void Warn(Agent leader)
        {
            foreach (Agent mate in _agents)
            {
                if (mate == leader || !mate.IsAlive || mate.Team != leader.Team) continue;
                for (int i = 0; i < _raptors.Count; i++)
                {
                    Vector3 at = _raptors[i].Position;
                    if (_raptors[i].IsAlive && Unseen(leader, at) && _world.KnowsRaptor(mate, i) && MayWarn("raptor")) Say(mate, "raptor_" + Side(leader, at), at);
                }
                for (int i = 0; i < _agents.Count; i++)
                {
                    Vector3 at = _agents[i].Position;
                    if (_agents[i].IsAlive && _agents[i].Team != leader.Team && Unseen(leader, at) && _world.KnowsAgent(mate, i) && MayWarn("rival")) Say(mate, "rival_" + Side(leader, at), at);
                }
            }
        }

        private bool Unseen(Agent leader, Vector3 at)
        {
            Vector3 to = at - leader.Position; to.y = 0f;
            return to.sqrMagnitude < Config.squad.warnRange * Config.squad.warnRange && Vector3.Dot(leader.Facing, to.normalized) < 0.55f;
        }

        private static string Side(Agent leader, Vector3 at)
        {
            Vector3 to = Flatten(at - leader.Position), right = new Vector3(leader.Facing.z, 0f, -leader.Facing.x);
            if (Vector3.Dot(leader.Facing, to) < -0.6f) return "behind";
            return Vector3.Dot(right, to) > 0f ? "right" : "left";
        }

        private bool MayWarn(string what)
        {
            if (_lastTeamCallout.TryGetValue("warn|" + what, out double last) && Clock.Time - last < Config.squad.warnEvery) return false;
            _lastTeamCallout["warn|" + what] = Clock.Time;
            return true;
        }
    }
}
