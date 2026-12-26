using System;
using System.Collections.Generic;
using DinoHunt.Logging;
using UnityEngine;

namespace DinoHunt.Sim
{
    [Flags]
    public enum PlayerKeys { None = 0, Fire = 1, Reload = 2, Use = 4, Drop = 8, Quiet = 16, Charge = 32, Leap = 64, Roar = 128, Next = 256, TakeOver = 512, Follow = 1024, HoldHere = 2048, GetEgg = 4096 }

    /// <summary>
    /// What a person does during one tick. Whole numbers only, so the line written to the log is exactly what
    /// the simulation used and playing the log back gives the same match again.
    /// </summary>
    public readonly struct PlayerCommand : IEquatable<PlayerCommand>
    {
        public readonly int Strafe, Ahead; // -100..100, relative to where the soldier looks
        public readonly int Yaw, Pitch;    // hundredths of a degree; pitch is positive downwards, like Unity's
        public readonly PlayerKeys Keys;

        public PlayerCommand(int strafe, int ahead, int yaw, int pitch, PlayerKeys keys)
        {
            Strafe = Mathf.Clamp(strafe, -100, 100);
            Ahead = Mathf.Clamp(ahead, -100, 100);
            Yaw = (yaw % 36000 + 36000) % 36000;
            Pitch = Mathf.Clamp(pitch, -8900, 8900);
            Keys = keys;
        }

        public static PlayerCommand From(Vector2 move, float yaw, float pitch, PlayerKeys keys) =>
            new PlayerCommand(Mathf.RoundToInt(move.x * 100f), Mathf.RoundToInt(move.y * 100f), Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) * 100f), Mathf.RoundToInt(pitch * 100f), keys);

        public bool Has(PlayerKeys key) => (Keys & key) != 0;

        public bool Equals(PlayerCommand o) => Strafe == o.Strafe && Ahead == o.Ahead && Yaw == o.Yaw && Pitch == o.Pitch && Keys == o.Keys;
        public override bool Equals(object obj) => obj is PlayerCommand o && Equals(o);
        public override int GetHashCode() => ((Strafe * 397 ^ Ahead) * 397 ^ Yaw) * 397 ^ Pitch ^ (int)Keys << 20;
    }

    /// <summary>
    /// Hands one soldier or one raptor to a person and leaves everyone else to the AI. The host sets the command
    /// before each step; the simulation carries it out like any other decision.
    /// </summary>
    public sealed class PlayerBrain : IAgentBrain
    {
        private readonly IAgentBrain _others;
        public int AgentId { get; private set; } // -1 = the person plays a raptor
        public PlayerCommand Command;

        /// <summary>Commands by tick, to play a logged match again without anyone at the controls. Null = a person decides.</summary>
        public Dictionary<int, PlayerCommand> Script;

        /// <summary>How many ticks the person has been asked about.</summary>
        public int Asked { get; private set; }

        public PlayerBrain(int agentId, IAgentBrain others = null)
        {
            AgentId = agentId;
            _others = others ?? new UtilityBrain();
        }

        /// <summary>For a person who plays one of the raptors. The simulation picks which: see Simulation.PlayedRaptor.</summary>
        public static PlayerBrain ForRaptor(IAgentBrain others = null) => new PlayerBrain(-1, others);
        public bool PlaysRaptor => AgentId < 0;

        /// <summary>The person goes on as another soldier. Only the simulation decides that.</summary>
        public void GoOnAs(int agentId) => AgentId = agentId;

        /// <summary>The soldier in the middle of a team's line, by the order the simulation creates them in.</summary>
        public static int IdFor(Team team, int teamSize) => teamSize / 2 * 2 + (team == Team.Red ? 1 : 0);

        public Decision Decide(Agent agent, WorldView world)
        {
            if (agent.Id != AgentId) return _others.Decide(agent, world);
            return new Decision { Type = ActionType.Manual, Command = NextCommand(), Destination = agent.Position, Intent = agent.CarriedEgg != null ? "carrying (player)" : "fighting (player)" };
        }

        /// <summary>What the person does this tick. Asked exactly once a tick, also while they have fallen and only look on.</summary>
        public PlayerCommand NextCommand()
        {
            Asked++;
            if (Script != null && Script.TryGetValue(Asked, out PlayerCommand next)) Command = next;
            return Command;
        }
    }

    /// <summary>Reads a match log back into the commands of the person who played it, by tick.</summary>
    public static class PlayerInputLog
    {
        public static Dictionary<int, PlayerCommand> Read(IEnumerable<string> lines)
        {
            var commands = new Dictionary<int, PlayerCommand>();
            foreach (string line in lines)
            {
                if (JsonRead.Type(line) != "player_input") continue;
                int N(string key) => int.Parse(JsonRead.Field(line, key), System.Globalization.CultureInfo.InvariantCulture);
                commands[N("tick")] = new PlayerCommand(N("strafe"), N("ahead"), N("yaw"), N("pitch"), (PlayerKeys)N("keys"));
            }
            return commands;
        }
    }
}
