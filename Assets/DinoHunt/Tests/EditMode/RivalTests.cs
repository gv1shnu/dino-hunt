using System.Collections.Generic;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The soldiers against a person's team, eggs that raptors bring back, and the clock of a person's round.</summary>
    public sealed class RivalTests
    {
        private sealed class StraightPathfinder : IPathfinder
        {
            public bool TryFindPath(Vector3 start, Vector3 end, List<Vector3> cornersOut)
            {
                cornersOut.Clear();
                cornersOut.Add(start);
                cornersOut.Add(end);
                return true;
            }
        }

        private sealed class Sight : ILineOfSight
        {
            public bool On = true;
            public bool CanSee(Vector3 from, Vector3 to) => On;
        }

        /// <summary>Red shoots at this one and nobody else does anything.</summary>
        private sealed class Fighter : IAgentBrain
        {
            public Agent Enemy;
            public Decision Decide(Agent agent, WorldView world) => agent.Team == Team.Red && Enemy != null
                ? new Decision { Type = ActionType.Engage, TargetEnemy = Enemy, Destination = Enemy.Position, Intent = "shoot" }
                : new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "stand" };
        }

        private Sight _sight;
        private PlayerBrain _person;

        /// <summary>A person of Blue on open ground. Nobody can be hurt, so that a test sees what they do and not who wins.</summary>
        private Simulation Field(int soldiers, MatchConfig config = null, bool person = true, int raptors = 0, bool playsRaptor = false, IAgentBrain others = null)
        {
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-158f, 0f, 0f), RedBase = new Vector3(158f, 0f, 0f), NestRadius = 8f, DeliveryRadius = 12f };
            config ??= new MatchConfig();
            config.seed = 4; config.teamSize = soldiers; config.raptorCount = raptors;
            config.agentHealth = 1e6f;
            _sight = new Sight();
            _person = !person ? null : playsRaptor ? PlayerBrain.ForRaptor() : new PlayerBrain(PlayerBrain.IdFor(Team.Blue, soldiers), others);
            var sim = new Simulation(config, points, new StraightPathfinder(), _sight, new InMemoryEventSink(), brain: _person);
            sim.Start();
            return sim;
        }

        private static List<Agent> Of(Simulation sim, Team team)
        {
            var some = new List<Agent>();
            foreach (Agent a in sim.Agents) if (a.Team == team) some.Add(a);
            return some;
        }

        private static void Put(Agent a, float x, float z, float lookX)
        {
            a.Position = new Vector3(x, 0f, z);
            a.Facing = new Vector3(lookX, 0f, 0f);
        }

        private static bool Happens(Simulation sim, float seconds, System.Func<bool> what)
        {
            for (int i = 0; i < seconds * 60f && sim.IsRunning; i++) { sim.Step(); if (what()) return true; }
            return false;
        }

        [Test]
        public void WhileOneShoots_AnotherGoesRound_AndNeverBoth()
        {
            var fighter = new Fighter();
            Simulation sim = Field(2, others: fighter);
            List<Agent> blue = Of(sim, Team.Blue), red = Of(sim, Team.Red);
            Put(blue[0], -60f, 0f, 1f); Put(blue[1], -60f, 30f, 1f);
            Put(red[0], -20f, 0f, -1f); Put(red[1], -20f, 4f, -1f);
            fighter.Enemy = blue[0];
            int most = 0;
            Happens(sim, 6f, () =>
            {
                int n = 0;
                foreach (Agent a in red) if (a.Intent == "going round the side") n++;
                most = Mathf.Max(most, n);
                return false;
            });
            Assert.AreEqual(1, most);
        }

        [Test]
        public void AgainstTooMany_OneFallsBack()
        {
            Simulation sim = Field(3);
            List<Agent> blue = Of(sim, Team.Blue), red = Of(sim, Team.Red);
            for (int i = 0; i < 3; i++) Put(blue[i], -60f, i * 3f, 1f);
            Put(red[0], -25f, 0f, -1f); Put(red[1], 130f, 0f, 1f); Put(red[2], 130f, 5f, 1f);
            Assert.IsTrue(Happens(sim, 4f, () => red[0].Intent != null && red[0].Intent.StartsWith("falling back")));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SomebodyWaitsForACarrier_OnlyIfOneOfThemSawIt(bool seen)
        {
            Simulation sim = Field(3);
            List<Agent> blue = Of(sim, Team.Blue), red = Of(sim, Team.Red);
            _sight.On = seen;
            Put(blue[0], -50f, 0f, -1f); Put(blue[1], -150f, 30f, -1f); Put(blue[2], -150f, 36f, -1f);
            Put(red[0], 10f, 0f, -1f); Put(red[1], 120f, 30f, 1f); Put(red[2], 120f, 34f, 1f);
            Egg egg = sim.Eggs[0];
            egg.State = EggState.Carried; egg.Carrier = blue[0]; blue[0].CarriedEgg = egg;
            bool waits = Happens(sim, 4f, () =>
            {
                foreach (Agent a in red) if (a.Intent == "cutting off the egg" || a.Intent == "waiting for the egg") return true;
                return false;
            });
            Assert.AreEqual(seen, waits);
        }

        [Test]
        public void ADroppedEgg_IsDraggedBackToTheNest_ButNotFromBeyondTheirGround()
        {
            Simulation sim = Field(1, person: false, raptors: 2);
            foreach (Agent a in sim.Agents) a.Position = new Vector3(a.Team == Team.Blue ? -600f : 600f, 0f, 0f);
            Egg near = sim.Eggs[0], far = sim.Eggs[1];
            near.State = EggState.Dropped; near.Position = new Vector3(0f, 0f, 30f);
            far.State = EggState.Dropped; far.Position = new Vector3(0f, 0f, 90f);
            Assert.IsTrue(Happens(sim, 25f, () => near.State == EggState.InNest));
            Assert.Less(near.Position.magnitude, 8f);
            Assert.AreEqual(EggState.Dropped, far.State);
        }

        [Test]
        public void TheShortClock_IsOnlyForASoldiersRound()
        {
            MatchConfig Normal(int eggs) => new MatchConfig { challenge = ChallengeConfig.For(AimLevel.Normal), eggCount = eggs };
            Assert.AreEqual(75f, Field(2, Normal(5)).TimeLimit, 0.01f);
            Assert.Greater(Field(2, Normal(8)).TimeLimit, 75f);
            Assert.AreEqual(900f, Field(2, Normal(5), person: false).TimeLimit, 0.01f);
            Assert.AreEqual(150f, Field(2, Normal(5), raptors: 2, playsRaptor: true).TimeLimit, 0.01f);
        }

        [Test]
        public void APackmate_IsDrawnClearOfThePlayersEyes()
        {
            foreach (var at in new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 3f), new Vector3(-2f, 0f, -5f) })
            {
                Vector3 drawn = at + HitZones.PackmateAside(at, Vector3.forward, Vector3.zero);
                Assert.GreaterOrEqual(Mathf.Abs(drawn.x), 3.39f);
                Assert.AreEqual(at.z, drawn.z, 1e-3f); // sideways only
            }
            Assert.AreEqual(Vector3.zero, HitZones.PackmateAside(new Vector3(6f, 0f, 0f), Vector3.forward, Vector3.zero));
        }

        [Test]
        public void WhenTimeIsUp_WhatIsStillOut_IsTheRaptors()
        {
            Simulation sim = Field(1, new MatchConfig { challenge = ChallengeConfig.For(AimLevel.Normal), agentSpeed = 0f });
            Happens(sim, 80f, () => false);
            Assert.IsFalse(sim.IsRunning);
            Assert.AreEqual(75f, (float)sim.Clock.Time, 0.1f);
            Assert.AreEqual("raptors", Match.RoundGoesTo(0, 0, sim.Eggs.Count));
        }
    }
}
