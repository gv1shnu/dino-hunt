using System;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// A person who has fallen looks on for a moment and can then go on as a mate that is still alive. Nobody
    /// comes back to life: the side has one body fewer, and the AI hands one over. Reached only with a person
    /// in the match, and by commands in the log like everything else they do.
    /// </summary>
    public sealed partial class Simulation
    {
        /// <summary>The mate the fallen person looks at, or null. One of the two at most.</summary>
        public Agent WatchedSoldier { get; private set; }
        public Raptor WatchedRaptor { get; private set; }

        /// <summary>The person goes on as another one: Player or PlayedRaptor has just changed. For the view only.</summary>
        public event Action TookOver;

        private PlayerBrain _person;
        private Team? _personsTeam;
        private double _fellAt;

        private void Welcome(PlayerBrain person)
        {
            _person = person;
            if (person == null) return;
            if (person.PlaysRaptor)
            {
                GiveRaptorTo(person);
                if (PlayedRaptor == null) _person = null; // no raptors in this match
            }
            else _personsTeam = _agents[person.AgentId].Team;
        }

        private bool PersonHasFallen => _person != null &&
            (_person.PlaysRaptor ? !PlayedRaptor.IsAlive : !_agents[_person.AgentId].IsAlive);

        /// <summary>The person has fallen and nobody of their side is left to go on as.</summary>
        public bool PersonIsOut
        {
            get
            {
                if (!PersonHasFallen) return false;
                if (_person.PlaysRaptor) return !AnyRaptorAlive();
                return AliveCount(_personsTeam.Value) == 0;
            }
        }

        /// <summary>The fallen person can go on as the one they look at.</summary>
        public bool CanTakeOver => PersonHasFallen && Clock.Time - _fellAt >= Config.takeOverAfter && (WatchedSoldier != null || WatchedRaptor != null);

        private void StepFallen(PlayerCommand command)
        {
            string fallen = _person.PlaysRaptor ? PlayedRaptor.LogId : AgentId(_agents[_person.AgentId]);
            PlayerCommand before = _command;
            if (!command.Equals(before)) Log.PlayerInput(fallen, command);
            _command = command;
            bool Pressed(PlayerKeys key) => command.Has(key) && !before.Has(key);

            if (_fellAt <= 0.0) _fellAt = Clock.Time;
            bool gone = _person.PlaysRaptor ? WatchedRaptor == null || !WatchedRaptor.IsAlive : WatchedSoldier == null || !WatchedSoldier.IsAlive;
            if (gone) LookAtNearestToNest();
            else if (Pressed(PlayerKeys.Next)) LookAtNext();
            else if (Pressed(PlayerKeys.TakeOver) && CanTakeOver) TakeOver();
        }

        private bool IsMate(Agent a) => a.IsAlive && a.Team == _personsTeam;

        /// <summary>That is where the round is decided, so there is something to see and to do at once.</summary>
        private void LookAtNearestToNest()
        {
            WatchedSoldier = null;
            WatchedRaptor = null;
            float best = float.PositiveInfinity;
            if (_person.PlaysRaptor)
                foreach (Raptor r in _raptors)
                {
                    float far = (r.Position - _points.Nest).sqrMagnitude;
                    if (r.IsAlive && far < best) { best = far; WatchedRaptor = r; }
                }
            else
                foreach (Agent a in _agents)
                {
                    float far = (a.Position - _points.Nest).sqrMagnitude;
                    if (IsMate(a) && far < best) { best = far; WatchedSoldier = a; }
                }
        }

        private void LookAtNext()
        {
            if (_person.PlaysRaptor)
                do WatchedRaptor = _raptors[(WatchedRaptor.Id + 1) % _raptors.Count]; while (!WatchedRaptor.IsAlive);
            else
                do WatchedSoldier = _agents[(WatchedSoldier.Id + 1) % _agents.Count]; while (!IsMate(WatchedSoldier));
        }

        private void TakeOver()
        {
            Recoil = Vector2.zero;
            _burst = _pace = 0f;
            _shotsInRow = 0;
            _fellAt = 0.0;
            if (_person.PlaysRaptor)
            {
                PlayedRaptor = WatchedRaptor;
                PlayedRaptor.Target = null;
                PlayedRaptor.Committed = false;
            }
            else
            {
                Player = WatchedSoldier;
                Player.Weapon = new WeaponState(Config.player.rifle, Config.player.pistol);
                Log.PlayerJoined(AgentId(Player), TeamName(Player));
                _person.GoOnAs(Player.Id);
            }
            WatchedSoldier = null;
            WatchedRaptor = null;
            TookOver?.Invoke();
        }
    }
}
