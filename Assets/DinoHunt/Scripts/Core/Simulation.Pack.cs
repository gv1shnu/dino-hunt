using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// The AI raptors as a pack. One lets itself be seen while others creep round and one waits on the prey's way
    /// home; they charge one after another, turn away when they are shot, and hold back for a while after a kill.
    /// See PackConfig. A raptor a person plays is a packmate like any other, but nobody waits for it.
    /// </summary>
    public sealed partial class Simulation
    {
        private const int KnowledgeTicks = 6; // the pack looks and listens ten times a second
        private const float HurtMemory = 2.5f, AlmostThere = 9f;

        private bool[] _noticed; // [raptor * agents + agent]: this raptor senses that soldier itself
        private double _lastCharge, _calmUntil;

        private bool Pack => Config.pack.enabled;

        private void StartPack()
        {
            _noticed = new bool[_raptors.Count * _agents.Count];
            _lastCharge = _calmUntil = double.NegativeInfinity;
        }

        /// <summary>What every raptor senses, taken once for the whole pack.</summary>
        private void PackLooks()
        {
            if (!Pack || Clock.Tick % KnowledgeTicks != 0) return;
            for (int r = 0; r < _raptors.Count; r++)
                for (int a = 0; a < _agents.Count; a++)
                    _noticed[r * _agents.Count + a] = _raptors[r].IsAlive && _agents[a].IsAlive && CanRaptorSense(_raptors[r], _agents[a]);
        }

        /// <summary>Sensed by the raptor itself, or by a packmate close enough to call it over.</summary>
        private bool PackKnows(int raptor, int agent)
        {
            if (_noticed[raptor * _agents.Count + agent]) return true;
            float earshot = Config.pack.callRange * Config.pack.callRange;
            for (int o = 0; o < _raptors.Count; o++)
                if (_noticed[o * _agents.Count + agent] && _raptors[o].IsAlive
                    && (_raptors[o].Position - _raptors[raptor].Position).sqrMagnitude <= earshot) return true;
            return false;
        }

        // ---- whom to hunt ----

        /// <summary>The soldier most worth hunting: one with an egg, one alone, one near; better still with a mate already after it.</summary>
        private Agent PackPrey(Raptor r)
        {
            int me = _raptors.IndexOf(r);
            bool calm = Clock.Time < _calmUntil;
            Agent best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < _agents.Count; i++)
            {
                Agent a = _agents[i];
                if (!a.IsAlive || !WithinReach(r, a) || !PackKnows(me, i)) continue;
                float far = Vector3.Distance(a.Position, r.Position);
                if (calm && a.CarriedEgg == null && far > Config.raptorPounceRange) continue;

                int hunters = HuntersOf(a, r);
                float score = Loneliness(me, a) + (a.CarriedEgg != null ? Config.pack.eggWeight : 0f) - far * Config.pack.farWeight;
                if (a.Health < a.MaxHealth * 0.5f) score += 10f;
                if (hunters >= Config.pack.huntersPerPrey) score -= 50f;
                else if (hunters > 0) score += 12f;
                if (r.LastAttacker == a && Clock.Time - r.LastAttackerTime < Config.raptorRetaliationSeconds) score += Config.raptorRetaliationWeight;
                if (a == r.Target) score += 15f; // not back and forth
                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }

        /// <summary>How far the prey is from the nearest of its mates, as far as the pack can tell.</summary>
        private float Loneliness(int raptor, Agent prey)
        {
            float nearest = Config.pack.aloneAt;
            for (int i = 0; i < _agents.Count; i++)
            {
                Agent o = _agents[i];
                if (o == prey || !o.IsAlive || o.Team != prey.Team || !PackKnows(raptor, i)) continue;
                nearest = Mathf.Min(nearest, Vector3.Distance(o.Position, prey.Position));
            }
            return nearest;
        }

        private int HuntersOf(Agent prey, Raptor except)
        {
            int n = 0;
            foreach (Raptor o in _raptors) if (o != except && o.IsAlive && o.Target == prey) n++;
            return n;
        }

        private bool AnyoneDoes(PackRole role, Agent prey, Raptor except)
        {
            foreach (Raptor o in _raptors) if (o != except && o.IsAlive && o.Target == prey && o.Role == role) return true;
            return false;
        }

        // ---- the hunt ----

        private void BeginPackHunt(Raptor r, Agent prey)
        {
            r.Target = prey;
            r.LostSightTimer = 0f;
            r.State = RaptorState.Hunting;
            ClaimApproachArc(r, prey);
            r.NextChoice = Clock.Time + 1.0;
            if (prey.CarriedEgg != null)
                r.CommitTime = System.Math.Min(r.CommitTime, Clock.Time + Config.pack.carrierStalkSeconds);

            // The first to find it creeps in or shows itself, whichever the others make possible.
            bool others = false;
            foreach (Raptor o in _raptors)
                if (o != r && o.IsAlive && o != PlayedRaptor && Vector3.Distance(o.Position, r.Position) <= Config.pack.callRange) others = true;
            if (prey.CarriedEgg != null && !AnyoneDoes(PackRole.CutOff, prey, r)) r.Role = PackRole.CutOff;
            else if (others && !AnyoneDoes(PackRole.Show, prey, r)) r.Role = PackRole.Show;
            else if (!AnyoneDoes(PackRole.CutOff, prey, r)) r.Role = PackRole.CutOff;
            else r.Role = PackRole.Circle;

            Log.RaptorAggro(r, prey);
            if (r.Role == PackRole.Show) Screech(r); // the others come in silence, until they charge
        }

        /// <summary>One step of an AI raptor that belongs to a pack, before its usual step. True: that was all of it.</summary>
        private bool StepPackmate(Raptor r)
        {
            if (Clock.Time < r.BackOffUntil)
            {
                r.State = RaptorState.Returning;
                MoveRaptor(r, r.BackOffTo);
                return true;
            }

            if (BringsEggBack(r)) return true;

            if (r.Target != null && !r.Committed && Clock.Time >= r.NextChoice)
            {
                r.NextChoice = Clock.Time + 1.0;
                Agent better = PackPrey(r);
                if (better != null && better != r.Target) BeginPackHunt(r, better);
            }
            else if (r.Target == null)
            {
                Agent prey = PackPrey(r);
                if (prey != null) BeginPackHunt(r, prey);
                else MoveToAnotherLair(r);
            }
            return false;
        }

        private Vector3 PackPoint(Raptor r)
        {
            Agent prey = r.Target;
            if (r.Committed) return prey.Position;
            float far = Vector3.Distance(prey.Position, r.Position);
            bool now = Clock.Time >= r.CommitTime || far <= Config.raptorPounceRange;
            if (now && MayCharge(r, far))
            {
                r.Committed = true;
                _lastCharge = Clock.Time;
                Screech(r);
                return prey.Position;
            }
            if (Clock.Time >= r.NextStalkCheck || r.StalkIndex < 0 && _points.StalkPoints.Length > 0)
            {
                r.NextStalkCheck = Clock.Time + Config.stalkCheckInterval;
                ChooseStalk(r, prey.Position);
            }
            return r.StalkTo;
        }

        /// <summary>Whose turn it is. Prey that walks right into a raptor is not waited for.</summary>
        private bool MayCharge(Raptor r, float far)
        {
            if (far <= AlmostThere) return true;
            if (Clock.Time - _lastCharge < Config.pack.betweenCharges) return false;
            if (Clock.Time < _calmUntil && r.Target.CarriedEgg == null) return false;
            int charging = 0;
            foreach (Raptor o in _raptors)
                if (o != r && o != PlayedRaptor && o.IsAlive && o.Target != null && o.Committed) charging++;
            return charging < Config.pack.chargersAtOnce;
        }

        private void ChooseStalk(Raptor r, Vector3 prey)
        {
            Vector3 home = (r.Target.Team == Team.Blue ? _points.BlueBase : _points.RedBase) - prey; home.y = 0f;
            home = home.sqrMagnitude > 1f ? home.normalized : Vector3.right;
            Vector3 aim = r.Role == PackRole.CutOff ? prey + home * Config.pack.cutOffAhead
                : r.Role == PackRole.Show ? prey - home * Config.pack.showDistance
                : prey + new Vector3(Mathf.Cos(r.ApproachAngle), 0f, Mathf.Sin(r.ApproachAngle)) * Config.packEncircleRadius;

            r.StalkIndex = -1;
            r.StalkTo = aim;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < _points.StalkPoints.Length; i++)
            {
                Vector3 spot = _points.StalkPoints[i].Position;
                if (Vector3.Distance(spot, Territory(r)) > Config.raptorLeashDistance) continue;
                float score = -Vector3.Distance(spot, aim) - Vector3.Distance(spot, r.Position) * 0.4f;
                bool seen = _los.CanSee(_points.Eye(prey), _points.Eye(spot));
                if (seen != (r.Role == PackRole.Show)) score -= 60f;
                if (r.Role == PackRole.Show && Vector3.Distance(spot, prey) < Config.pack.showDistance * 0.6f) score -= 60f;
                if (ClaimedByPackmate(r, i)) score -= 200f;
                if (score > bestScore) { bestScore = score; r.StalkIndex = i; r.StalkTo = spot; }
            }
        }

        // ---- bringing eggs back ----

        /// <summary>An egg on the ground is worth more than a chase, unless there is prey right in front of it.</summary>
        private bool BringsEggBack(Raptor r)
        {
            if (!Config.pack.bringsEggsBack || r.Committed && r.Target != null) { r.Drags = null; return false; }
            Egg egg = r.Drags;
            if (egg != null && egg.State != EggState.Dropped) egg = null; // somebody snatched it
            if (egg == null) egg = EggItFinds(r);
            float prey = r.Target != null ? Vector3.Distance(r.Target.Position, r.Position) : float.PositiveInfinity;
            if (egg == null || prey < Config.raptorPounceRange || r.Target?.CarriedEgg != null) { r.Drags = null; return false; }

            r.State = RaptorState.Returning;
            Vector3 before = r.Position;
            if (r.Drags == null)
            {
                MoveRaptor(r, egg.Position);
                if (Vector3.Distance(r.Position, egg.Position) < 2.5f) r.Drags = egg;
            }
            else
            {
                MoveRaptor(r, _points.Nest);
                r.Position = Vector3.Lerp(before, r.Position, Config.pack.dragSpeed);
                egg.Position = r.Position;
                if (Vector3.Distance(r.Position, _points.Nest) < _points.NestRadius * 0.5f)
                {
                    egg.State = EggState.InNest;
                    egg.Position = _points.Nest;
                    egg.Stolen = false;
                    egg.DroppedByTeam = null;
                    r.Drags = null;
                    Log.EggBroughtBack(r, egg);
                }
            }
            Vector3 moved = r.Position - before; moved.y = 0f;
            if (moved.sqrMagnitude > 1e-6f) r.Facing = moved.normalized;
            return true;
        }

        private Egg EggItFinds(Raptor r)
        {
            Egg best = null;
            float bestFar = Config.raptorSightRange;
            foreach (Egg egg in _eggs)
            {
                if (egg.State != EggState.Dropped || Vector3.Distance(egg.Position, Territory(r)) > Config.raptorLeashDistance) continue;
                float far = Vector3.Distance(egg.Position, r.Position);
                if (far >= bestFar || far > Config.raptorScentRadius && !_los.CanSee(_points.Eye(r.Position), _points.Eye(egg.Position))) continue;
                bool taken = false;
                foreach (Raptor o in _raptors) if (o != r && o.IsAlive && o.Drags == egg) taken = true;
                if (!taken) { bestFar = far; best = egg; }
            }
            return best;
        }

        // ---- turning away ----

        /// <summary>Shot at: a raptor that is not yet on its prey thinks better of it, and slips out of that soldier's sight.</summary>
        private void PackmateHurt(Raptor r, float amount, Agent by)
        {
            if (!Pack || r == PlayedRaptor || !r.IsAlive) return;
            if (Clock.Time - r.HurtSince > HurtMemory) { r.HurtSince = Clock.Time; r.HurtLately = 0f; }
            r.HurtLately += amount;
            if (r.HurtLately < Config.pack.backOffHurt || Clock.Time < r.NextBackOff) return;
            if (r.Target != null && r.Committed && Vector3.Distance(r.Target.Position, r.Position) <= AlmostThere) return;

            r.BackOffUntil = Clock.Time + Config.pack.backOffSeconds;
            r.NextBackOff = Clock.Time + Config.pack.backOffEvery;
            r.HurtLately = 0f;
            r.Target = null;
            r.Committed = false;
            r.StalkIndex = -1;

            Vector3 from = by.Position, away = r.Position - from; away.y = 0f;
            r.BackOffTo = r.Position + (away.sqrMagnitude > 1f ? away.normalized : -r.Facing) * 20f;
            float bestScore = float.NegativeInfinity;
            foreach (RaptorHide spot in _points.StalkPoints)
            {
                if (Vector3.Distance(spot.Position, Territory(r)) > Config.raptorLeashDistance) continue;
                float score = -Vector3.Distance(spot.Position, r.Position);
                if (_los.CanSee(_points.Eye(from), _points.Eye(spot.Position))) score -= 100f;
                if (Vector3.Distance(spot.Position, from) < 15f) score -= 100f;
                if (score > bestScore) { bestScore = score; r.BackOffTo = spot.Position; }
            }
        }

        /// <summary>Prey is down: a breath of quiet before the next.</summary>
        private void PackFeeds(Raptor r) =>
            _calmUntil = Clock.Time + Config.pack.calmSeconds * r.Rng.NextFloat(0.5f, 1.5f);

        // ---- waiting ----

        /// <summary>Nobody knows for long where a raptor lies. Only between lairs round the nest: the far ones keep their own ground.</summary>
        private void MoveToAnotherLair(Raptor r)
        {
            if (r.HideIndex < 0 || Territory(r) != _points.Nest) return;
            if (r.NextLair <= 0.0) r.NextLair = Clock.Time + Config.pack.lairSeconds * r.Rng.NextFloat(0.5f, 1.5f);
            if (Clock.Time < r.NextLair) return;
            r.NextLair = Clock.Time + Config.pack.lairSeconds * r.Rng.NextFloat(0.5f, 1.5f);

            int start = Mathf.FloorToInt(r.Rng.NextFloat(0f, _points.RaptorHides.Length - 0.01f));
            for (int k = 0; k < _points.RaptorHides.Length; k++)
            {
                int i = (start + k) % _points.RaptorHides.Length;
                if (i == r.HideIndex || Vector3.Distance(_points.RaptorHides[i].Position, _points.Nest) > Config.raptorLeashDistance * 0.75f) continue;
                bool taken = false;
                foreach (Raptor o in _raptors) if (o != r && o.IsAlive && o.HideIndex == i) taken = true;
                if (taken) continue;
                r.HideIndex = i;
                return;
            }
        }
    }
}
