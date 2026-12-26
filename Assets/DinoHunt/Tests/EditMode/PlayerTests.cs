using System;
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
    /// <summary>The rules for the soldier a person plays. See Simulation.Player.cs and PlayerConfig.</summary>
    public class PlayerTests
    {
        private static readonly PlayerCommand Idle = new PlayerCommand(0, 0, 9000, 0, PlayerKeys.None);

        /// <summary>The player is blue and faces +x, down an open field at whoever stands there.</summary>
        private sealed class Field
        {
            public readonly InMemoryEventSink Sink = new InMemoryEventSink();
            public readonly Simulation Sim;
            public readonly PlayerBrain Brain;
            public Agent Me => Sim.Agents[Brain.AgentId];
            public Agent Foe => Sim.Agents.First(a => a.Team == Team.Red);
            public PlayerShot? Last;

            private sealed class Statues : IAgentBrain
            {
                public Decision Decide(Agent agent, WorldView world) => new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "holding" };
            }

            public Field(MatchConfig config, IPathfinder path = null, List<ArenaBox> walls = null)
            {
                var points = new ArenaPoints { Nest = new Vector3(0f, 0f, 300f), BlueBase = Vector3.zero, RedBase = new Vector3(60f, 0f, 0f), EyeHeight = 3.3f };
                Brain = new PlayerBrain(PlayerBrain.IdFor(Team.Blue, config.teamSize), new Statues()) { Command = Idle };
                Sim = new Simulation(config, points, path, new AnalyticLineOfSight(walls ?? new List<ArenaBox>()), Sink, brain: Brain);
                Sim.PlayerFired += s => Last = s;
                Sim.Start();
                Sim.Step();
            }

            public void Hold(PlayerCommand c, int ticks)
            {
                Brain.Command = c;
                for (int i = 0; i < ticks; i++) Sim.Step();
            }

            /// <summary>One aimed shot at a height above the ground, then time for the gun to settle.</summary>
            public void ShootAt(Vector3 target)
            {
                Vector3 e = Quaternion.LookRotation(target - (Me.Position + Vector3.up * 3.3f)).eulerAngles;
                float pitch = Mathf.DeltaAngle(0f, e.x);
                Hold(PlayerCommand.From(Vector2.zero, e.y, pitch, PlayerKeys.None), 1);
                Hold(PlayerCommand.From(Vector2.zero, e.y, pitch, PlayerKeys.Fire), 1);
                Hold(PlayerCommand.From(Vector2.zero, e.y, pitch, PlayerKeys.None), 90);
            }
        }

        private static MatchConfig Duel(int raptors = 0, int eggs = 1)
        {
            var c = new MatchConfig { seed = 5, teamSize = 1, raptorCount = raptors, eggCount = eggs, radioEnabled = false };
            c.player.spreadStanding = 0f;
            return c;
        }

        [Test]
        public void Zones_DifferentDamageForHeadBodyAndLegs()
        {
            foreach (var (height, zone, share) in new[] { (2.95f, HitZone.Head, 4.2f), (1.8f, HitZone.Body, 1f), (0.6f, HitZone.Legs, 0.8f) })
            {
                var f = new Field(Duel());
                f.Foe.Health = f.Foe.MaxHealth = 1000f;
                f.ShootAt(f.Foe.Position + new Vector3(0f, height, zone == HitZone.Legs ? 0.3f : 0f));
                Assert.AreEqual(zone, f.Last.Value.Zone, $"at height {height}");
                Assert.AreEqual(1000f - f.Sim.Config.player.rifle.damage * share, f.Foe.Health, 0.01f);
            }
        }

        [Test]
        public void ARifle_NeedsFourOrFiveBodyShots_OrOneToTheHead()
        {
            var body = new Field(Duel());
            int shots = 0;
            for (; body.Foe.IsAlive && shots < 20; shots++) body.ShootAt(body.Foe.Position + Vector3.up * 1.8f);
            Assert.That(shots, Is.InRange(4, 5));

            var head = new Field(Duel());
            head.ShootAt(head.Foe.Position + Vector3.up * 2.95f);
            Assert.IsFalse(head.Foe.IsAlive);
        }

        [Test]
        public void AShotMisses_WhenAimedBesideTheTarget_AndNeverHurtsATeammate()
        {
            var f = new Field(Duel());
            f.ShootAt(f.Foe.Position + new Vector3(0f, 1.8f, 2.5f));
            Assert.AreEqual(HitZone.None, f.Last.Value.Zone);
            Assert.AreEqual(f.Foe.MaxHealth, f.Foe.Health);

            MatchConfig pair = Duel();
            pair.teamSize = 2;
            var g = new Field(pair);
            Agent mate = g.Sim.Agents.First(a => a.Team == Team.Blue && a != g.Me);
            mate.Position = g.Me.Position + Vector3.right * 10f;
            g.ShootAt(mate.Position + Vector3.up * 1.8f);
            Assert.AreEqual(mate.MaxHealth, mate.Health);
        }

        [Test]
        public void WallsStopShots()
        {
            var wall = new ArenaBox { Center = new Vector3(30f, 2f, 0f), Size = new Vector3(1f, 4f, 20f) };
            var f = new Field(Duel(), walls: new List<ArenaBox> { wall });
            f.ShootAt(f.Foe.Position + Vector3.up * 1.8f);
            Assert.AreEqual(f.Foe.MaxHealth, f.Foe.Health);
            Assert.AreEqual(29.5f, f.Last.Value.To.x, 0.1f, "the shot ends on the wall");
            Assert.IsTrue(f.Last.Value.Stopped);
        }

        [Test]
        public void Moving_SpreadsShots_AndStandingStillBringsThemBack()
        {
            var f = new Field(new MatchConfig { seed = 5, teamSize = 1, raptorCount = 0 });
            float still = f.Sim.Spread;
            f.Hold(new PlayerCommand(0, 100, 9000, 0, PlayerKeys.Quiet), 30);
            float quiet = f.Sim.Spread;
            f.Hold(new PlayerCommand(0, 100, 9000, 0, PlayerKeys.None), 30);
            float running = f.Sim.Spread;
            Assert.Less(still, quiet);
            Assert.Less(quiet, running);
            f.Hold(Idle, 15);
            Assert.AreEqual(still, f.Sim.Spread, 1e-4f);
        }

        [Test]
        public void HoldingTheTrigger_ClimbsAndSpreads_ThenSettles()
        {
            var f = new Field(Duel());
            f.Foe.Health = 1e6f;
            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Fire), 60);
            Assert.Greater(f.Sim.Recoil.y, 2f);
            Assert.Greater(f.Sim.Spread, 0.5f);
            Assert.That(f.Me.Weapon.RifleMag, Is.InRange(20, 22), "about nine shots a second");
            f.Hold(Idle, 60);
            Assert.Less(f.Sim.Recoil.magnitude, 0.05f);
        }

        [Test]
        public void ReloadByHand_KeepsTheRoundsLeftInTheMagazine()
        {
            var f = new Field(Duel());
            f.Foe.Health = 1e6f;
            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Fire), 30);
            f.Hold(Idle, 10);
            int left = f.Me.Weapon.RifleAmmoTotal;
            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Reload), 2);
            Assert.IsTrue(f.Me.Weapon.IsReloading);
            f.Hold(Idle, 140);
            Assert.AreEqual(30, f.Me.Weapon.RifleMag);
            Assert.AreEqual(left, f.Me.Weapon.RifleAmmoTotal);
            Assert.IsFalse(f.Me.Weapon.Reload(), "already full");
        }

        [Test]
        public void AnEgg_IsTakenAndDroppedByHand_AndLeavesOnlyThePistol()
        {
            var f = new Field(Duel());
            Egg egg = f.Sim.Eggs[0];
            egg.Position = f.Me.Position + Vector3.right * 3f;
            f.Hold(Idle, 5);
            Assert.IsNull(f.Me.CarriedEgg, "an AI soldier would have it by now; a person has to ask");
            Assert.AreSame(egg, f.Sim.EggInReach(f.Me));

            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Use), 1);
            Assert.AreSame(egg, f.Me.CarriedEgg);
            Assert.AreSame(f.Sim.Config.player.pistol, f.Me.Weapon.Active);

            f.Hold(Idle, 40);
            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Fire), 60);
            Assert.AreEqual(f.Sim.Config.player.pistol.magazineSize - 1, f.Me.Weapon.SidearmMag, "one shot for each press");
            Assert.AreEqual(30, f.Me.Weapon.RifleMag);

            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Drop), 1);
            Assert.AreEqual(EggState.Dropped, egg.State);
            Assert.AreSame(f.Sim.Config.player.rifle, f.Me.Weapon.Active);
        }

        [Test]
        public void StandingAtBaseWithAnEgg_DeliversIt_AndHeals()
        {
            var f = new Field(Duel(eggs: 2));
            f.Sim.Eggs[0].Position = f.Me.Position;
            f.Me.Health = 20f;
            f.Hold(new PlayerCommand(0, 0, 9000, 0, PlayerKeys.Use), 1);
            f.Hold(Idle, 130);
            Assert.AreEqual(EggState.Delivered, f.Sim.Eggs[0].State);
            Assert.AreEqual(f.Me.MaxHealth, f.Me.Health);
        }

        [Test]
        public void ARaptorBesideThePlayer_IsShotWhereItIsDrawn()
        {
            Vector3 me = Vector3.zero, near = new Vector3(2f, 0f, 0f);
            Assert.AreEqual(HitZones.RaptorStandoff, HitZones.RaptorPlace(near, me).magnitude, 1e-3f);
            Assert.AreEqual(new Vector3(9f, 0f, 0f), HitZones.RaptorPlace(new Vector3(9f, 0f, 0f), me));

            float reach = 100f;
            Vector3 eye = Vector3.up * 3.3f, mouth = new Vector3(HitZones.RaptorStandoff - 4.5f, 4.8f, 0.2f);
            Assert.AreEqual(HitZone.Head, HitZones.Raptor(eye, (mouth - eye).normalized, HitZones.RaptorPlace(near, me), Vector3.left, ref reach));
        }

        /// <summary>A stand-in for a person: runs for the nest, shoots at what comes near and carries an egg home.</summary>
        private static PlayerCommand Improvise(Simulation sim, Agent me, ArenaPoints p, IPathfinder path, List<Vector3> corners, int tick)
        {
            Vector3 goal = me.CarriedEgg != null ? p.BlueBase : p.Nest + new Vector3(7f, 0f, 0f);
            path.TryFindPath(me.Position, goal, corners);
            Vector3 way = goal - me.Position;
            foreach (Vector3 c in corners) if ((c - me.Position).sqrMagnitude > 1f) { way = c - me.Position; break; }
            float yaw = Quaternion.LookRotation(new Vector3(way.x, 0f, way.z)).eulerAngles.y;
            var keys = tick % 40 < 12 ? PlayerKeys.Fire : PlayerKeys.None;
            if (tick % 30 == 0) keys |= PlayerKeys.Use;
            if (tick % 700 == 0) keys |= PlayerKeys.Reload;
            return PlayerCommand.From(new Vector2(Mathf.Sin(tick * 0.05f) * 0.3f, way.sqrMagnitude > 1f ? 1f : 0f), yaw + Mathf.Sin(tick * 0.11f) * 8f, Mathf.Sin(tick * 0.07f) * 3f, keys);
        }

        [Test]
        public void AWholeMatch_StaysOutOfTheWalls_AndPlaysBackFromItsLog([Values(1ul, 2ul, 3ul, 4ul)] ulong seed)
        {
            var layout = new ArenaLayout { map = ArenaMap.FallenBase };
            List<ArenaBox> boxes = ArenaGeometry.Build(layout, 1, 1);
            List<ArenaBox> solid = boxes.Where(b => !b.IsOverhead).ToList();

            List<string> Play(Func<Simulation, Agent, ArenaPoints, IPathfinder, int, PlayerCommand?> person)
            {
                ArenaPoints points = ArenaGeometry.MakePoints(layout);
                var path = new GridPathfinder(boxes, layout);
                var sink = new InMemoryEventSink();
                var config = new MatchConfig { seed = seed };
                var brain = new PlayerBrain(PlayerBrain.IdFor(Team.Blue, config.teamSize));
                var sim = new Simulation(config, points, path, new AnalyticLineOfSight(boxes), sink, brain: brain);
                Agent me = sim.Agents[brain.AgentId];
                sim.Start();
                for (int t = 1; sim.IsRunning && t < 60 * 900; t++)
                {
                    PlayerCommand? c = person(sim, me, points, path, t);
                    if (c.HasValue) brain.Command = c.Value;
                    sim.Step();
                    if (me.IsAlive)
                        foreach (ArenaBox b in solid)
                        {
                            Vector3 l = b.ToLocal(me.Position);
                            Assert.IsFalse(Mathf.Abs(l.x) < b.Size.x * 0.5f && Mathf.Abs(l.z) < b.Size.z * 0.5f, $"inside {b.Tag} at tick {t}");
                        }
                }
                Assert.IsFalse(sim.IsRunning, "the match ends");
                return sink.Lines.ToList();
            }

            var corners = new List<Vector3>();
            List<string> played = Play((sim, me, p, path, t) => me.IsAlive ? Improvise(sim, me, p, path, corners, t) : (PlayerCommand?)null);
            Assert.AreEqual(1, played.Count(l => JsonRead.Type(l) == "player_joined"));

            Dictionary<int, PlayerCommand> log = PlayerInputLog.Read(played);
            List<string> again = Play((sim, me, p, path, t) => log.TryGetValue(t, out PlayerCommand c) ? c : (PlayerCommand?)null);
            CollectionAssert.AreEqual(played, again);
            TestContext.WriteLine(played.Last() + "\n" + string.Join("\n", played.Where(l => l.Contains("\"blue_4\"") && !l.Contains("player_input") && !l.Contains("shot_fired")).Take(25)));
        }
    }
}
