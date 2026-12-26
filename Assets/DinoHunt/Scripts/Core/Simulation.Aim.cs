using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>How AI soldiers shoot, and how they go in: at a walk, and together. The numbers are in MatchConfig and AimSkill.</summary>
    public sealed partial class Simulation
    {
        private const float UsualWay = 158f; // from a camp to the nest on the fallen base
        private const double LosesAimAfter = 0.5; // seconds without the target in its sights

        private void MeasurePace()
        {
            foreach (Agent a in _agents)
            {
                a.Pace = Mathf.Clamp01((a.Position - a.PlaceBefore).magnitude / (a.Speed * Config.fixedDeltaTime));
                a.PlaceBefore = a.Position;
            }
        }

        /// <summary>Every tick a target is in range and in sight, whether or not the weapon is ready.</summary>
        private void KeepAimAt(Agent shooter, object target)
        {
            bool kept = ReferenceEquals(shooter.AimedAt, target) && Clock.Time - shooter.AimedLast < LosesAimAfter;
            shooter.AimedFor = kept ? shooter.AimedFor + Config.fixedDeltaTime : 0f;
            shooter.AimedAt = target;
            shooter.AimedLast = Clock.Time;
        }

        private bool Hits(Agent shooter, Vector3 at, float pace, bool raptor)
        {
            float chance = Config.aim.Chance((at - shooter.Position).magnitude, shooter.AimedFor, pace, raptor) * AgainstAPerson(shooter, raptor);
            return chance >= 1f || shooter.Rng.NextFloat() < chance;
        }

        /// <summary>Seconds this round lasts at most. Shorter with a person in it: for a soldier, or the raptors would
        /// hardly ever keep the eggs, and for a raptor, or a round drags on while the last soldiers keep away.</summary>
        public float TimeLimit
        {
            get
            {
                float five = _person == null ? 0f : _person.PlaysRaptor ? Config.challenge.clockAsRaptor : Config.challenge.clock;
                if (five <= 0f) return Config.matchTimerSeconds;
                float clock = Mathf.Max(45f, five + (Config.eggCount - 5) * Config.challenge.clockPerEgg);
                float way = Vector3.Distance(_points.BlueBase, _points.Nest) + Vector3.Distance(_points.RedBase, _points.Nest);
                clock *= Mathf.Max(0.5f, way / (2f * UsualWay));
                return Mathf.Min(Config.matchTimerSeconds, clock);
            }
        }

        /// <summary>1 in a match without a person. See ChallengeConfig.</summary>
        private float AgainstAPerson(Agent shooter, bool raptor)
        {
            if (_person == null) return 1f;
            if (_person.PlaysRaptor) return !raptor ? 1f : ReferenceEquals(shooter.AimedAt, PlayedRaptor) ? Config.challenge.atPlayedRaptor : Config.challenge.atPack;
            if (shooter.Team == _personsTeam) return 1f;
            if (raptor) return Config.challenge.rivalsAtRaptors;
            return Config.challenge.rivals * (IsPerson(shooter.AimedAt as Agent) ? Config.challenge.atPerson : 1f);
        }

        private bool IsPerson(Agent a) => a != null && _person != null && a.Id == _person.AgentId;

        /// <summary>What one bite takes from that soldier.</summary>
        public float BiteAt(Agent prey)
        {
            if (_person == null || _person.PlaysRaptor) return Config.clawDamage * ThroughVest(prey);
            return Config.clawDamage * (IsPerson(prey) ? Config.challenge.biteAtPerson : prey.Team == _personsTeam ? Config.challenge.bites : Config.challenge.bitesAtRivals);
        }

        /// <summary>The part of a blow from the AI that reaches a soldier. 1 in a match without a person, and for the person's own team.</summary>
        public float ThroughVest(Agent soldier) =>
            _person == null || soldier.Team == _personsTeam ? 1f : _person.PlaysRaptor ? Config.challenge.padding : Config.challenge.vests;

        /// <summary>Where to draw a shot that missed: past the target, to one side and then the other. View only.</summary>
        private Vector3 Beside(Agent shooter, Vector3 at)
        {
            Vector3 way = Flatten(at - shooter.Position);
            return at + new Vector3(way.z, 0f, -way.x) * ((Clock.Tick & 1) == 0 ? 1.8f : -1.8f) + way * 6f;
        }

        /// <summary>Close to the nest, on the way in, holds a soldier until its team has caught up or patience runs out.</summary>
        private bool WaitsForTeam(Agent agent)
        {
            if (Config.rallyRadius <= 0f || agent.GoneIn) return false;
            if ((agent.Position - _points.Nest).magnitude > Config.rallyRadius) return false;

            agent.WaitedForTeam += Config.fixedDeltaTime;
            bool everyone = true;
            foreach (Agent mate in _agents)
                if (mate.IsAlive && mate.Team == agent.Team && mate.CarriedEgg == null
                    && (mate.Position - _points.Nest).magnitude > Config.rallyRadius + 12f) everyone = false;

            if (agent.WaitedForTeam < 1f || !everyone && agent.WaitedForTeam < Config.rallySeconds)
            {
                agent.Facing = Flatten(_points.Nest - agent.Position);
                return true;
            }
            agent.GoneIn = true;
            return false;
        }

        private bool GoesCarefully(Agent agent) =>
            Config.carefulRadius > 0f && agent.CarriedEgg == null
            && !(agent.WithPerson && Leader != null && Leader.Pace > 0.6f) // keeps up with whoever runs
            && agent.Doing != ActionType.FleeRaptor && agent.Doing != ActionType.Retreat
            && (agent.Position - _points.Nest).magnitude < Config.carefulRadius;
    }
}
