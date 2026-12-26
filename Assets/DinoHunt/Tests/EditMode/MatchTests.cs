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
    /// <summary>A match of several rounds, its log and its replay, and how well the AI soldiers shoot.</summary>
    public class MatchTests
    {
        private static readonly ArenaLayout Base = new ArenaLayout { map = ArenaMap.FallenBase };

        private static List<string> OfType(InMemoryEventSink log, string type) => log.Lines.Where(l => JsonRead.Type(l) == type).ToList();

        [TestCase(1, 1)] [TestCase(2, 3)] [TestCase(3, 3)] [TestCase(4, 5)] [TestCase(5, 5)] [TestCase(0, 1)] [TestCase(99, 5)]
        public void ASetup_HasOneThreeOrFiveRounds(int asked, int given) => Assert.AreEqual(given, new MatchSetup(5, 5, 5, asked).Rounds);

        [Test]
        public void EveryRound_StartsFresh_WithTheCampsChangedOver()
        {
            var swapped = new List<bool>();
            Match match = MatchRunner.RunMatch(new MatchConfig { seed = 4 }, Base, afterStep: m =>
            {
                if (m.Sim.Clock.Tick != 1) return;
                swapped.Add(m.Swapped);
                Assert.IsTrue(m.Sim.Agents.All(a => a.IsAlive && a.Health == a.MaxHealth), "everyone is back and well");
                Assert.IsTrue(m.Sim.Raptors.All(r => r.IsAlive), "so are the raptors");
                Assert.IsTrue(m.Sim.Eggs.All(e => e.State == EggState.InNest), "and the nest is full");
                foreach (Agent a in m.Sim.Agents)
                {
                    float side = (a.Team == Team.Blue) != m.Swapped ? -1f : 1f; // blue lives on the left until the camps change over
                    Assert.AreEqual(side, Mathf.Sign(a.Position.x), $"round {m.Round}, {a.Team} {a.Id}");
                }
            });
            Assert.AreEqual(3, match.Results.Count);
            Assert.AreEqual(3, swapped.Count);
            Assert.AreNotEqual(swapped[0], swapped[1]);
            Assert.AreEqual(swapped[0], swapped[2]);
        }

        [Test]
        public void EggsCount_FromEitherCamp()
        {
            int swappedEggs = 0, plainEggs = 0;
            for (ulong seed = 1; seed <= 4; seed++)
                foreach (RoundResult r in MatchRunner.RunMatch(new MatchConfig { seed = seed }, Base).Results)
                    if (r.Swapped) swappedEggs += r.Stats.BlueEggs; else plainEggs += r.Stats.BlueEggs;
            Assert.Greater(swappedEggs, 0);
            Assert.Greater(plainEggs, 0);
        }

        [Test]
        public void TheLog_CoversEveryRound_WithItsSeed_AndAddsUp()
        {
            var log = new InMemoryEventSink();
            Match match = MatchRunner.RunMatch(new MatchConfig { seed = 12 }, Base, log);

            Assert.AreEqual(1, log.Count("match_open"));
            Assert.AreEqual(3, log.Count("match_start"));
            Assert.AreEqual(3, log.Count("match_end"));
            List<string> starts = OfType(log, "round_start"), ends = OfType(log, "round_end");
            Assert.AreEqual(3, starts.Count);
            Assert.AreEqual(3, ends.Count);
            Assert.AreEqual("12", JsonRead.Field(starts[0], "seed"), "the first round uses the match's own seed");
            Assert.AreEqual(3, starts.Select(l => JsonRead.Field(l, "seed")).Distinct().Count());
            Assert.AreEqual(match.BlueEggs, ends.Sum(l => (int)JsonRead.Number(l, "blue_eggs")));
            Assert.AreEqual(match.RedEggs, ends.Sum(l => (int)JsonRead.Number(l, "red_eggs")));

            string result = OfType(log, "match_result").Single();
            Assert.AreEqual(match.Winner ?? "draw", JsonRead.Field(result, "winner"));
            Assert.AreEqual(match.BlueEggs + match.RedEggs, match.Totals().Agents.Sum(a => a.EggsDelivered));
        }

        [Test]
        public void AMatchOfOneRound_IsTheRound()
        {
            var config = new MatchConfig { seed = 6, rounds = 1 };
            var match = new InMemoryEventSink();
            var round = new InMemoryEventSink();
            Match played = MatchRunner.RunMatch(config, Base, match);
            MatchResult alone = MatchRunner.Run(config, Base, captureSink: round);
            string[] around = { "match_open", "round_start", "round_end", "match_result" };
            CollectionAssert.AreEqual(round.Lines, match.Lines.Where(l => !around.Contains(JsonRead.Type(l))));
            Assert.AreEqual(Match.RoundGoesTo(alone.BlueEggs, alone.RedEggs, config.eggCount - alone.BlueEggs - alone.RedEggs), played.Winner);
        }

        [Test]
        public void ALoggedMatch_WithAPersonInIt_PlaysAgainFromItsLogAlone()
        {
            var config = new MatchSetup(3, 4, 2, 3, AimLevel.Hard).ApplyTo(new MatchConfig { seed = 31, agentSpeed = 11.3f, raptorChargeSpeed = 21.7f }, true);
            var brains = new Dictionary<int, PlayerBrain>();
            var log = new InMemoryEventSink();
            void Press(Match m) // walks about, looks around and shoots, differently every round
            {
                int t = (int)m.Sim.Clock.Tick + m.Round * 37;
                brains[m.Round].Command = new PlayerCommand(t / 50 % 3 * 50 - 50, 100, t * 11, t % 400 - 200, (PlayerKeys)(t / 20 % 32) | (t / 30 % 2 == 0 ? PlayerKeys.TakeOver : PlayerKeys.Next));
            }
            Match first = MatchRunner.RunMatch(config, Base, log, round => brains[round] = new PlayerBrain(PlayerBrain.IdFor(Team.Red, 3)), Press);

            var again = new InMemoryEventSink();
            Match second = MatchReplay.Read(log.Lines).Run(again);
            Assert.Greater(log.Count("player_input"), 100);
            CollectionAssert.AreEqual(log.Lines, again.Lines);
            Assert.AreEqual(first.Winner, second.Winner);
        }

        [Test]
        public void Settings_SurviveBeingWrittenDown()
        {
            var config = new MatchConfig { seed = 987654321, fixedDeltaTime = 1f / 60f, radioEnabled = false, aim = AimSkill.For(AimLevel.Easy) };
            config.rifle.damage = 8.1f;
            config.player.recoilUp = 1f / 3f;
            config.roster = new[] { new RosterEntry("Solo", 0.1f, 0.2f, 0.3f, 0.4f, 0.7f) };
            string text = SettingsText.Write(config);

            var back = new MatchConfig();
            SettingsText.Read(text, back);
            Assert.AreEqual(text, SettingsText.Write(back));
            Assert.AreEqual(config.fixedDeltaTime, back.fixedDeltaTime);
            Assert.AreEqual(config.player.recoilUp, back.player.recoilUp);
            Assert.AreEqual("Solo", back.roster.Single().name);
        }

        [TestCase(3, 1, 1, "blue")]
        [TestCase(0, 2, 3, "raptors")]
        [TestCase(2, 1, 2, null)] // level at the top
        [TestCase(0, 0, 5, "raptors")]
        [TestCase(0, 0, 0, null)] // no raptors to keep any
        public void TheMostEggs_TakeTheRound(int blue, int red, int kept, string winner) => Assert.AreEqual(winner, Match.RoundGoesTo(blue, red, kept));

        // eggs of blue, red and the raptors, rounds won by each -> who wins
        [TestCase(5, 4, 6, 0, 2, 1, "red")]     // rounds beat eggs
        [TestCase(5, 4, 6, 1, 1, 1, "raptors")] // level on rounds: the most eggs
        [TestCase(4, 5, 6, 1, 1, 0, "red")]     // but only among those who are level
        [TestCase(5, 5, 5, 1, 1, 1, null)]
        [TestCase(0, 0, 15, 0, 0, 3, "raptors")]
        public void RoundsDecide_ThenEggs(int blueEggs, int redEggs, int kept, int blue, int red, int raptors, string winner) =>
            Assert.AreEqual(winner, Match.Decide(blueEggs, redEggs, kept, blue, red, raptors, out _));

        [Test]
        public void ASoldier_WaitsForItsTeamOutsideTheNest_ButNotForever()
        {
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-150f, 0f, 0f), RedBase = new Vector3(400f, 0f, 0f) };
            var config = new MatchConfig { seed = 3, teamSize = 2, raptorCount = 0 };
            var sim = new Simulation(config, points, brain: new StubBrain());
            sim.Start();
            Agent first = sim.Agents[0], late = sim.Agents[2];
            float closest = float.PositiveInfinity;
            for (int i = 0; i < 60 * 25; i++)
            {
                late.Position = points.BlueBase; // held up at camp
                sim.Step();
                closest = Mathf.Min(closest, first.Position.magnitude);
            }
            Assert.That(closest, Is.InRange(config.rallyRadius - 1f, config.rallyRadius), "it waits at the edge");
            for (int i = 0; i < 60 * 15 && first.CarriedEgg == null; i++) { late.Position = points.BlueBase; sim.Step(); }
            Assert.IsNotNull(first.CarriedEgg, "in the end it goes alone");
        }

        [Test]
        public void Aim_GetsBetterTheLongerItLasts_AndWorseWithDistanceAndPace()
        {
            foreach (AimLevel level in new[] { AimLevel.Easy, AimLevel.Normal, AimLevel.Hard })
            {
                AimSkill s = AimSkill.For(level);
                Assert.Greater(s.Chance(20f, 3f, 0f, false), s.Chance(20f, 0f, 0f, false), $"{level}: a settled aim is better");
                Assert.Greater(s.Chance(20f, 3f, 0f, false), s.Chance(20f, 3f, 1f, false), $"{level}: a runner is harder to hit");
                Assert.Greater(s.Chance(20f, 3f, 0f, false), s.Chance(40f, 3f, 0f, false), $"{level}: so is one far away");
                Assert.GreaterOrEqual(s.Chance(20f, 0f, 0f, true), s.Chance(20f, 0f, 0f, false), $"{level}: a raptor is bigger");
            }
            foreach (float aimed in new[] { 0f, 1f, 5f })
            {
                Assert.Greater(AimSkill.For(AimLevel.Hard).Chance(30f, aimed, 1f, false), AimSkill.For(AimLevel.Normal).Chance(30f, aimed, 1f, false));
                Assert.Greater(AimSkill.For(AimLevel.Normal).Chance(30f, aimed, 1f, false), AimSkill.For(AimLevel.Easy).Chance(30f, aimed, 1f, false));
            }
            Assert.AreEqual(1f, AimSkill.Perfect.Chance(45f, 0f, 1f, false));
        }
    }
}
