using System.Collections.Generic;
using System.Linq;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>Going on as a mate after falling, and what a level changes for a person. See Simulation.TakeOver.cs and ChallengeConfig.</summary>
    public class TakeOverTests
    {
        private sealed class Statues : IAgentBrain
        {
            public Decision Decide(Agent agent, WorldView world) => new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "holding" };
        }

        private static Simulation Start(PlayerBrain brain, InMemoryEventSink log, ChallengeConfig challenge = null)
        {
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-250f, 0f, 0f), RedBase = new Vector3(250f, 0f, 0f), EyeHeight = 3.3f };
            var config = new MatchConfig { seed = 5, teamSize = 3, raptorCount = 3, eggCount = 1, radioEnabled = false, challenge = challenge ?? new ChallengeConfig() };
            var sim = new Simulation(config, points, null, new AnalyticLineOfSight(new List<ArenaBox>()), log, brain: brain);
            sim.Start();
            sim.Step();
            return sim;
        }

        private static void Do(Simulation sim, PlayerBrain brain, PlayerKeys keys, int ticks = 1)
        {
            brain.Command = PlayerCommand.From(Vector2.zero, 0f, 0f, keys);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        [Test]
        public void AFallenSoldier_GoesOnAsALivingTeammate_ButNotAtOnce()
        {
            var log = new InMemoryEventSink();
            var brain = new PlayerBrain(PlayerBrain.IdFor(Team.Blue, 3), new Statues());
            Simulation sim = Start(brain, log);
            Agent first = sim.Player;
            first.IsAlive = false;
            Do(sim, brain, PlayerKeys.None, 2);
            Assert.AreEqual(Team.Blue, sim.WatchedSoldier.Team);

            Do(sim, brain, PlayerKeys.TakeOver);
            Assert.AreSame(first, sim.Player, "it has to look on for a moment");
            Do(sim, brain, PlayerKeys.None, 60 * 4);
            Agent shown = sim.WatchedSoldier;
            Do(sim, brain, PlayerKeys.Next);
            Assert.AreNotSame(shown, sim.WatchedSoldier);
            Assert.AreEqual(Team.Blue, sim.WatchedSoldier.Team, "never a rival");

            Agent chosen = sim.WatchedSoldier;
            Do(sim, brain, PlayerKeys.TakeOver);
            Assert.AreSame(chosen, sim.Player);
            Assert.AreEqual(2, sim.Agents.Count(a => a.Team == Team.Blue && a.IsAlive), "nobody came back to life");
            Vector3 from = chosen.Position;
            brain.Command = PlayerCommand.From(Vector2.up, 90f, 0f, PlayerKeys.None);
            for (int i = 0; i < 60; i++) sim.Step();
            Assert.Greater(chosen.Position.x - from.x, 5f, "it does what the person says");
            Assert.AreEqual(2, log.Count("player_joined"));
        }

        [Test]
        public void AFallenRaptor_GoesOnAsAnother_UntilNoneIsLeft()
        {
            var brain = PlayerBrain.ForRaptor(new Statues());
            Simulation sim = Start(brain, new InMemoryEventSink());
            for (int body = 1; body < 3; body++)
            {
                Raptor was = sim.PlayedRaptor;
                was.IsAlive = false;
                Do(sim, brain, PlayerKeys.None, 60 * 4);
                Do(sim, brain, PlayerKeys.TakeOver);
                Assert.AreNotSame(was, sim.PlayedRaptor);
                Assert.IsTrue(sim.PlayedRaptor.IsAlive);
            }
            sim.PlayedRaptor.IsAlive = false;
            Do(sim, brain, PlayerKeys.Next, 60 * 4);
            Do(sim, brain, PlayerKeys.TakeOver);
            Assert.IsNull(sim.WatchedRaptor);
            Assert.IsFalse(sim.CanTakeOver);
        }

        [Test]
        public void ALevel_ChangesOnlyTheOpponents()
        {
            var brain = new PlayerBrain(PlayerBrain.IdFor(Team.Blue, 3), new Statues());
            Simulation sim = Start(brain, new InMemoryEventSink(), ChallengeConfig.For(AimLevel.Hard));
            Assert.AreEqual(1f, sim.ThroughVest(sim.Agents.First(a => a.Team == Team.Blue)));
            Assert.Less(sim.ThroughVest(sim.Agents.First(a => a.Team == Team.Red)), 1f);
        }

        [Test]
        public void ALevel_IsNothingToAMatchOfAIOnly()
        {
            Simulation sim = Start(null, new InMemoryEventSink(), ChallengeConfig.For(AimLevel.Hard));
            Assert.IsTrue(sim.Agents.All(a => sim.ThroughVest(a) == 1f && sim.BiteAt(a) == sim.Config.clawDamage));
        }
    }
}
