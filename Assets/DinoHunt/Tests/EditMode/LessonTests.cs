using System.Collections.Generic;
using System.Linq;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using DinoHunt.View;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The match that teaches the game.</summary>
    public sealed class LessonTests
    {
        private bool _ran, _shot, _took;

        private Lesson Three() => new Lesson("the end").Add("run", () => _ran).Add("shoot", () => _shot).Add("take", () => _took);

        [SetUp]
        public void SetUp() => _ran = _shot = _took = false;

        [Test]
        public void OneThingAtATime_AndTheNextOnceItIsDone()
        {
            Lesson lesson = Three();
            StringAssert.StartsWith("run\n", lesson.Say(1));
            StringAssert.StartsWith("run\n", lesson.Say(100), "there is no hurry");
            _ran = true;
            StringAssert.Contains(">run<", lesson.Say(101), "well done");
            StringAssert.StartsWith("shoot\n", lesson.Say(102));
            StringAssert.Contains("2 of 3", lesson.Say(102));
        }

        [Test]
        public void WhoeverDoesTheNextThing_NeedsNoTellingAboutTheOneBefore()
        {
            Lesson lesson = Three();
            lesson.Say(0);
            _shot = true;
            lesson.Say(1);
            Assert.AreEqual(2, lesson.Learned);
            StringAssert.StartsWith("take\n", lesson.Say(3));
        }

        [Test]
        public void AtTheEnd_ItSaysOneLastThing_AndIsQuiet()
        {
            Lesson lesson = Three();
            _took = true;
            Assert.AreEqual("the end", lesson.Say(10));
            Assert.IsTrue(lesson.Finished);
            Assert.AreEqual("", lesson.Say(10 + Lesson.ShowsLast + 1));
        }

        private static MatchConfig First(ulong seed)
        {
            MatchConfig config = MatchSetup.FirstMatch.ApplyTo(new MatchConfig { seed = seed }, true);
            config.challenge = ChallengeConfig.ForFirstMatch();
            return config;
        }

        [Test]
        public void TheOtherTeam_LeavesItsCampLater_InAFirstMatch()
        {
            float early = 0f, late = 0f;
            Dictionary<int, Vector3> from = null;
            var log = new InMemoryEventSink();
            MatchConfig config = First(3);
            MatchRunner.RunMatch(config, new ArenaLayout { map = ArenaMap.FallenBase }, log, r => new PlayerBrain(PlayerBrain.IdFor(Team.Blue, config.teamSize)), m =>
            {
                List<Agent> red = m.Sim.Agents.Where(a => a.Team == Team.Red).ToList();
                from ??= red.ToDictionary(a => a.Id, a => a.Position);
                float far = red.Max(a => Vector3.Distance(a.Position, from[a.Id]));
                if (m.Sim.Clock.Time < config.challenge.rivalsSetOutAfter) early = Mathf.Max(early, far); else late = Mathf.Max(late, far);
            });
            Assert.Less(early, 5f);
            Assert.Greater(late, 50f);
        }

        [Test]
        public void TheVersion_IsInTheLog()
        {
            var log = new InMemoryEventSink();
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-158f, 0f, 0f), RedBase = new Vector3(158f, 0f, 0f), NestRadius = 8f, DeliveryRadius = 12f };
            new Match(new MatchConfig(), points, null, null, log, version: "0.2.0");
            Assert.AreEqual("0.2.0", JsonRead.Field(log.Lines[0], "version"));
        }
    }
}
